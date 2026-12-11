using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Depuracao;

namespace AuxiliarDesenvolvimento.Infraestrutura.Depuracao;

public sealed class DepuradorJavaPorProcesso : IJavaDebugger
{
    private static readonly TimeSpan PrazoDeResposta = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan PrazoParaEncerrar = TimeSpan.FromSeconds(3);
    private const int LinhasDeErroGuardadas = 20;

    private readonly Process processo;
    private readonly SynchronizationContext? contexto;
    private readonly ConcurrentDictionary<string, TaskCompletionSource<JsonElement>> pendentes = new();
    private readonly SemaphoreSlim escrita = new(1, 1);
    private readonly Queue<string> ultimasLinhasDeErro = new();
    private readonly Task leitura;
    private int proximoId;
    private int encerrado;
    private int finalizado;
    private string motivoDoEncerramento = "O auxiliar de depuração foi encerrado.";

    private DepuradorJavaPorProcesso(Process processo)
    {
        this.processo = processo;
        contexto = SynchronizationContext.Current;
        processo.ErrorDataReceived += (_, linha) => GuardarErro(linha.Data);
        processo.BeginErrorReadLine();
        leitura = Task.Run(LerAsync);
    }

    public event EventHandler<EventoDeDepuracao>? EventoRecebido;

    public bool Ativo => Volatile.Read(ref encerrado) == 0 && Volatile.Read(ref finalizado) == 0;

    public static DepuradorJavaPorProcesso Iniciar(string java, string jar)
    {
        var inicio = new ProcessStartInfo(java)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        inicio.ArgumentList.Add("-jar");
        inicio.ArgumentList.Add(jar);
        try
        {
            var processo = Process.Start(inicio) ?? throw new FalhaDeOperacaoException("Não foi possível iniciar o auxiliar de depuração.");
            return new DepuradorJavaPorProcesso(processo);
        }
        catch (Win32Exception)
        {
            throw new FalhaDeOperacaoException($"O Java não foi encontrado em {java}. Configure JAVA_HOME ou o PATH para um JDK 11 ou superior com o módulo jdk.jdi.");
        }
    }

    public async Task<string> ConectarAsync(int porta, CancellationToken cancelamento = default)
    {
        var resposta = await EnviarAsync("conectar", cancelamento, ("host", "127.0.0.1"), ("porta", porta));
        return Texto(resposta, "jvm") ?? "JVM sem identificação";
    }

    public Task DefinirBreakpointAsync(string arquivo, int linha, CancellationToken cancelamento = default) =>
        EnviarAsync("definirBreakpoint", cancelamento, ("arquivo", arquivo), ("linha", linha));

    public Task RemoverBreakpointAsync(string arquivo, int linha, CancellationToken cancelamento = default) =>
        EnviarAsync("removerBreakpoint", cancelamento, ("arquivo", arquivo), ("linha", linha));

    public Task LiberarInicioAsync(CancellationToken cancelamento = default) => EnviarAsync("liberarInicio", cancelamento);

    public Task ContinuarAsync(CancellationToken cancelamento = default) => EnviarAsync("continuar", cancelamento);

    public Task PausarAsync(CancellationToken cancelamento = default) => EnviarAsync("pausar", cancelamento);

    public Task AvancarAsync(TipoDePasso passo, CancellationToken cancelamento = default) =>
        EnviarAsync(passo switch
        {
            TipoDePasso.Entrar => "entrar",
            TipoDePasso.Sair => "sair",
            _ => "passarPor",
        }, cancelamento);

    public async Task<IReadOnlyList<QuadroDaPilha>> ObterPilhaAsync(CancellationToken cancelamento = default)
    {
        var resposta = await EnviarAsync("obterPilha", cancelamento);
        return [.. resposta.GetProperty("quadros").EnumerateArray()
            .Select(quadro => new QuadroDaPilha(quadro.GetProperty("indice").GetInt32(), Local(quadro)))];
    }

    public async Task<VariaveisDoQuadro> ObterVariaveisAsync(int quadro, CancellationToken cancelamento = default)
    {
        var resposta = await EnviarAsync("obterVariaveis", cancelamento, ("quadro", quadro));
        var ausente = resposta.TryGetProperty("informacaoLocalAusente", out var valor) && valor.GetBoolean();
        return new VariaveisDoQuadro(Variaveis(resposta.GetProperty("variaveis")), ausente);
    }

    public async Task<IReadOnlyList<VariavelInspecionada>> ExpandirAsync(long objetoId, CancellationToken cancelamento = default)
    {
        var resposta = await EnviarAsync("expandirObjeto", cancelamento, ("objetoId", objetoId));
        var campos = Variaveis(resposta.GetProperty("campos"));
        if (resposta.TryGetProperty("tamanho", out var tamanho) && tamanho.GetInt32() > campos.Count)
        {
            var restantes = tamanho.GetInt32() - campos.Count;
            return [.. campos, new VariavelInspecionada("…", string.Empty, $"mais {restantes} elementos não exibidos", null)];
        }

        return campos;
    }

    public Task DesconectarAsync(CancellationToken cancelamento = default) => EnviarAsync("desconectar", cancelamento);

    public async ValueTask DisposeAsync()
    {
        if (!processo.HasExited)
        {
            try
            {
                processo.StandardInput.Close();
                await processo.WaitForExitAsync().WaitAsync(PrazoParaEncerrar);
            }
            catch (Exception excecao) when (excecao is IOException or TimeoutException or InvalidOperationException)
            {
                Finalizar();
            }
        }

        await leitura;
        processo.Dispose();
    }

    private async Task<JsonElement> EnviarAsync(string comando, CancellationToken cancelamento, params (string Campo, object Valor)[] campos)
    {
        var id = Interlocked.Increment(ref proximoId).ToString(CultureInfo.InvariantCulture);
        var resposta = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        pendentes[id] = resposta;
        if (Volatile.Read(ref encerrado) == 1)
        {
            pendentes.TryRemove(id, out _);
            throw new FalhaDeOperacaoException(motivoDoEncerramento);
        }

        var mensagem = new Dictionary<string, object> { ["comando"] = comando, ["id"] = id };
        foreach (var (campo, valor) in campos)
        {
            mensagem[campo] = valor;
        }

        await escrita.WaitAsync(cancelamento);
        try
        {
            await processo.StandardInput.WriteLineAsync(JsonSerializer.Serialize(mensagem));
            await processo.StandardInput.FlushAsync(cancelamento);
        }
        catch (Exception excecao) when (excecao is IOException or ObjectDisposedException or InvalidOperationException)
        {
            pendentes.TryRemove(id, out _);
            throw new FalhaDeOperacaoException(motivoDoEncerramento);
        }
        finally
        {
            escrita.Release();
        }

        try
        {
            return await resposta.Task.WaitAsync(PrazoDeResposta, cancelamento);
        }
        catch (TimeoutException)
        {
            pendentes.TryRemove(id, out _);
            motivoDoEncerramento = $"O auxiliar de depuração não respondeu ao comando {comando} e foi encerrado.";
            Finalizar();
            throw new FalhaDeOperacaoException(motivoDoEncerramento);
        }
    }

    private void Finalizar()
    {
        Volatile.Write(ref finalizado, 1);
        try
        {
            processo.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
        }
    }

    private async Task LerAsync()
    {
        try
        {
            while (await processo.StandardOutput.ReadLineAsync() is { } linha)
            {
                Tratar(linha);
            }
        }
        catch (IOException)
        {
        }
        finally
        {
            Encerrar();
        }
    }

    private void Tratar(string linha)
    {
        JsonElement mensagem;
        try
        {
            using var documento = JsonDocument.Parse(linha);
            mensagem = documento.RootElement.Clone();
        }
        catch (JsonException)
        {
            GuardarErro(linha);
            return;
        }

        var evento = Texto(mensagem, "evento");
        if (Evento(evento, mensagem) is { } recebido)
        {
            Publicar(recebido);
        }

        if (Texto(mensagem, "id") is not { } id || !pendentes.TryRemove(id, out var resposta))
        {
            return;
        }

        if (evento == "erro")
        {
            resposta.TrySetException(new FalhaDeOperacaoException(Texto(mensagem, "mensagem") ?? "O auxiliar de depuração recusou o comando."));
        }
        else
        {
            resposta.TrySetResult(mensagem);
        }
    }

    private void Encerrar()
    {
        if (Interlocked.Exchange(ref encerrado, 1) == 1)
        {
            return;
        }

        string detalhe;
        lock (ultimasLinhasDeErro)
        {
            detalhe = string.Join(" ", ultimasLinhasDeErro);
        }

        if (!string.IsNullOrWhiteSpace(detalhe))
        {
            motivoDoEncerramento = $"{motivoDoEncerramento} Detalhe: {detalhe}";
        }
        foreach (var id in pendentes.Keys)
        {
            if (pendentes.TryRemove(id, out var resposta))
            {
                resposta.TrySetException(new FalhaDeOperacaoException(motivoDoEncerramento));
            }
        }

        Publicar(new SessaoEncerrada(motivoDoEncerramento));
    }

    private void Publicar(EventoDeDepuracao evento)
    {
        if (contexto is null)
        {
            EventoRecebido?.Invoke(this, evento);
        }
        else
        {
            contexto.Post(_ => EventoRecebido?.Invoke(this, evento), null);
        }
    }

    private void GuardarErro(string? linha)
    {
        if (string.IsNullOrWhiteSpace(linha))
        {
            return;
        }

        lock (ultimasLinhasDeErro)
        {
            ultimasLinhasDeErro.Enqueue(linha.Trim());
            while (ultimasLinhasDeErro.Count > LinhasDeErroGuardadas)
            {
                ultimasLinhasDeErro.Dequeue();
            }
        }
    }

    private static EventoDeDepuracao? Evento(string? evento, JsonElement mensagem) => evento switch
    {
        "parado" => new ExecucaoParada(
            Texto(mensagem, "motivo") ?? "pausa",
            Texto(mensagem, "thread") ?? "desconhecida",
            Texto(mensagem, "passoInterrompido"),
            Local(mensagem.GetProperty("local"))),
        "breakpointAtivo" => Breakpoint(mensagem, EstadoDoBreakpoint.Ativo, "metodo"),
        "breakpointPendente" => Breakpoint(mensagem, EstadoDoBreakpoint.Pendente, "motivo"),
        "breakpointIndisponivel" => Breakpoint(mensagem, EstadoDoBreakpoint.Indisponivel, "motivo"),
        "desconectado" => new SessaoEncerrada(Texto(mensagem, "motivo") ?? "A aplicação encerrou a conexão de depuração."),
        _ => null,
    };

    private static BreakpointAtualizado Breakpoint(JsonElement mensagem, EstadoDoBreakpoint estado, string campoDoDetalhe) =>
        new(Texto(mensagem, "arquivo") ?? string.Empty,
            mensagem.GetProperty("linha").GetInt32(),
            estado,
            Texto(mensagem, "classe"),
            Texto(mensagem, campoDoDetalhe));

    private static LocalDeExecucao Local(JsonElement local) =>
        new(Texto(local, "classe") ?? string.Empty,
            Texto(local, "metodo") ?? string.Empty,
            Texto(local, "arquivo"),
            local.GetProperty("linha").GetInt32());

    private static IReadOnlyList<VariavelInspecionada> Variaveis(JsonElement lista) =>
        [.. lista.EnumerateArray().Select(variavel => new VariavelInspecionada(
            Texto(variavel, "nome") ?? string.Empty,
            Texto(variavel, "tipo") ?? string.Empty,
            Texto(variavel, "valor") ?? string.Empty,
            variavel.TryGetProperty("objetoId", out var objetoId) ? objetoId.GetInt64() : null))];

    private static string? Texto(JsonElement objeto, string campo) =>
        objeto.TryGetProperty(campo, out var valor) && valor.ValueKind == JsonValueKind.String ? valor.GetString() : null;
}
