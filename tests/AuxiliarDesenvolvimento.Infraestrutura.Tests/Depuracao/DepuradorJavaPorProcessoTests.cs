using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading.Channels;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Depuracao;
using AuxiliarDesenvolvimento.Infraestrutura.Depuracao;

namespace AuxiliarDesenvolvimento.Infraestrutura.Tests.Depuracao;

public sealed partial class DepuradorJavaPorProcessoTests : IAsyncLifetime
{
    private const string ArquivoDoContador = "src/main/java/br/teste/Contador.java";
    private const int LinhaDaSoma = 14;
    private static readonly TimeSpan PrazoDosEventos = TimeSpan.FromSeconds(20);

    private const string Contador = """
        package br.teste;

        public class Contador {
            public static void main(String[] args) throws Exception {
                String nome = "caixa";
                int total = 0; int[] historico = {1, 2, 3};
                while (true) {
                    total = somar(total, 2);
                    Thread.sleep(100);
                }
            }

            static int somar(int atual, int incremento) {
                return atual + incremento;
            }
        }
        """;

    private readonly PastaTemporaria pasta = new();
    private readonly Channel<EventoDeDepuracao> eventos = Channel.CreateUnbounded<EventoDeDepuracao>();
    private Process? aplicacao;
    private DepuradorJavaPorProcesso? depurador;

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        if (depurador is not null)
        {
            await depurador.DisposeAsync();
        }

        if (aplicacao is { HasExited: false })
        {
            aplicacao.Kill(entireProcessTree: true);
            await aplicacao.WaitForExitAsync();
        }

        aplicacao?.Dispose();
        pasta.Dispose();
    }

    [Fact]
    public async Task ParaNoBreakpointInspecionaContinuaPausaEDesconecta()
    {
        var porta = await IniciarAplicacaoAsync();
        depurador = Iniciar(Jar());

        await depurador.DefinirBreakpointAsync(ArquivoDoContador, LinhaDaSoma);
        var pendente = await EsperarAsync<BreakpointAtualizado>();
        var jvm = await depurador.ConectarAsync(porta);
        var ativo = await EsperarAsync<BreakpointAtualizado>(atualizado => atualizado.Estado == EstadoDoBreakpoint.Ativo);
        var parada = await EsperarAsync<ExecucaoParada>();

        Assert.Equal(EstadoDoBreakpoint.Pendente, pendente.Estado);
        Assert.False(string.IsNullOrWhiteSpace(jvm));
        Assert.Equal("somar", ativo.Detalhe);
        Assert.Equal(new LocalDeExecucao("br.teste.Contador", "somar", "br/teste/Contador.java", LinhaDaSoma), parada.Local);
        Assert.Equal("breakpoint", parada.Motivo);
        Assert.Equal("main", parada.Thread);

        var pilha = await depurador.ObterPilhaAsync();
        var variaveisDaSoma = await depurador.ObterVariaveisAsync(0);
        var variaveisDoMain = await depurador.ObterVariaveisAsync(1);
        var nome = variaveisDoMain.Variaveis.Single(variavel => variavel.Nome == "nome");
        var historico = variaveisDoMain.Variaveis.Single(variavel => variavel.Nome == "historico");
        var elementos = await depurador.ExpandirAsync(historico.ObjetoId!.Value);
        var recusa = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => depurador.ExpandirAsync(987654321));

        Assert.Equal(["somar", "main"], pilha.Select(quadro => quadro.Local.Metodo));
        Assert.Equal(["atual", "incremento"], variaveisDaSoma.Variaveis.Select(variavel => variavel.Nome));
        Assert.Equal("2", variaveisDaSoma.Variaveis[1].Valor);
        Assert.Equal("\"caixa\"", nome.Valor);
        Assert.Null(nome.ObjetoId);
        Assert.Equal(["1", "2", "3"], elementos.Select(elemento => elemento.Valor));
        Assert.Contains("987654321", recusa.Message);

        await depurador.RemoverBreakpointAsync(ArquivoDoContador, LinhaDaSoma);
        await depurador.ContinuarAsync();
        await depurador.PausarAsync();
        var pausa = await EsperarAsync<ExecucaoParada>();
        await depurador.DesconectarAsync();
        var encerrada = await EsperarAsync<SessaoEncerrada>();

        Assert.Equal("pausa", pausa.Motivo);
        Assert.Contains("continua em execução", encerrada.Motivo);
        Assert.False(aplicacao!.HasExited);
    }

    [Fact]
    public async Task RecusaComandoComErroDoAuxiliarSemEncerrarOProcesso()
    {
        depurador = Iniciar(Jar());

        var recusa = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => depurador.ContinuarAsync());
        await depurador.DefinirBreakpointAsync(ArquivoDoContador, 3);

        Assert.Contains("não está conectada", recusa.Message);
        Assert.Equal(EstadoDoBreakpoint.Pendente, (await EsperarAsync<BreakpointAtualizado>()).Estado);
    }

    [Fact]
    public async Task InformaQuandoOAuxiliarTerminaSemResponder()
    {
        depurador = Iniciar(pasta.Combinar("inexistente.jar"));

        await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => depurador.ConectarAsync(5005));
        var encerrada = await EsperarAsync<SessaoEncerrada>();

        Assert.Contains("auxiliar de depuração foi encerrado", encerrada.Motivo);
    }

    private DepuradorJavaPorProcesso Iniciar(string jar)
    {
        var iniciado = DepuradorJavaPorProcesso.Iniciar(FabricaDeDepuradorJava.LocalizarJava(), jar);
        iniciado.EventoRecebido += (_, evento) => eventos.Writer.TryWrite(evento);
        return iniciado;
    }

    private static string Jar() =>
        Path.Combine(AppContext.BaseDirectory, FabricaDeDepuradorJava.PastaDoAuxiliar, FabricaDeDepuradorJava.NomeDoJar);

    private async Task<T> EsperarAsync<T>(Func<T, bool>? condicao = null) where T : EventoDeDepuracao
    {
        using var prazo = new CancellationTokenSource(PrazoDosEventos);
        while (true)
        {
            var evento = await eventos.Reader.ReadAsync(prazo.Token);
            if (evento is T esperado && (condicao is null || condicao(esperado)))
            {
                return esperado;
            }
        }
    }

    private async Task<int> IniciarAplicacaoAsync()
    {
        var fonte = pasta.Combinar("src", "main", "java", "br", "teste", "Contador.java");
        Directory.CreateDirectory(Path.GetDirectoryName(fonte)!);
        await File.WriteAllTextAsync(fonte, Contador);
        var java = FabricaDeDepuradorJava.LocalizarJava();
        var javac = java == "java" ? "javac" : Path.Combine(Path.GetDirectoryName(java)!, "javac.exe");
        await ExecutarAsync(javac, "-g", "-encoding", "UTF-8", "-d", pasta.Combinar("classes"), fonte);

        var inicio = new ProcessStartInfo(java)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        };
        foreach (var argumento in new[] { "-agentlib:jdwp=transport=dt_socket,server=y,suspend=n,address=127.0.0.1:0", "-cp", pasta.Combinar("classes"), "br.teste.Contador" })
        {
            inicio.ArgumentList.Add(argumento);
        }

        aplicacao = Process.Start(inicio)!;
        var linha = await aplicacao.StandardOutput.ReadLineAsync() ?? string.Empty;
        return int.Parse(PortaAnunciada().Match(linha).Groups[1].Value);
    }

    private static async Task ExecutarAsync(string executavel, params string[] argumentos)
    {
        var inicio = new ProcessStartInfo(executavel) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var argumento in argumentos)
        {
            inicio.ArgumentList.Add(argumento);
        }

        using var processo = Process.Start(inicio)!;
        await processo.WaitForExitAsync();
        Assert.Equal(0, processo.ExitCode);
    }

    [GeneratedRegex(@"address: (\d+)")]
    private static partial Regex PortaAnunciada();
}
