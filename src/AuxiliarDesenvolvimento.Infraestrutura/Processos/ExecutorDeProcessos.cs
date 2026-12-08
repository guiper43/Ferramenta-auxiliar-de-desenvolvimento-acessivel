using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Execucoes;

namespace AuxiliarDesenvolvimento.Infraestrutura.Processos;

public sealed class ExecutorDeProcessos
{
    private static readonly Lazy<Encoding> CodificacaoDoConsole = new(ObterCodificacaoDoConsole);
    private static readonly TimeSpan IntervaloEntreTentativasDeEncerrar = TimeSpan.FromSeconds(5);

    public static Encoding CodificacaoOem => CodificacaoDoConsole.Value;

    public Task<ResultadoDoProcesso> ExecutarAsync(
        string executavel,
        IEnumerable<string> argumentos,
        string pastaDeTrabalho,
        IProgress<LinhaDeSaida> saida,
        CancellationToken cancelamento)
    {
        var inicio = CriarInicio(executavel, pastaDeTrabalho);
        foreach (var argumento in argumentos)
        {
            inicio.ArgumentList.Add(argumento);
        }

        return ExecutarAsync(inicio, saida, cancelamento);
    }

    public Task<ResultadoDoProcesso> ExecutarLinhaDeComandoAsync(
        string executavel,
        string linhaDeArgumentos,
        string pastaDeTrabalho,
        IProgress<LinhaDeSaida> saida,
        CancellationToken cancelamento,
        IReadOnlyDictionary<string, string>? ambiente = null)
    {
        var inicio = CriarInicio(executavel, pastaDeTrabalho);
        inicio.Arguments = linhaDeArgumentos;
        foreach (var (nome, valor) in ambiente ?? new Dictionary<string, string>())
        {
            inicio.Environment[nome] = valor;
        }

        return ExecutarAsync(inicio, saida, cancelamento);
    }

    private static ProcessStartInfo CriarInicio(string executavel, string pastaDeTrabalho) => new(executavel)
    {
        WorkingDirectory = pastaDeTrabalho,
        UseShellExecute = false,
        CreateNoWindow = true,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        RedirectStandardInput = true,
        StandardOutputEncoding = CodificacaoOem,
        StandardErrorEncoding = CodificacaoOem,
    };

    private static async Task<ResultadoDoProcesso> ExecutarAsync(ProcessStartInfo inicio, IProgress<LinhaDeSaida> saida, CancellationToken cancelamento)
    {
        if (cancelamento.IsCancellationRequested)
        {
            return ResultadoDoProcesso.Cancelado();
        }

        var executavel = inicio.FileName;
        using var processo = new Process { StartInfo = inicio, EnableRaisingEvents = true };
        processo.OutputDataReceived += (_, dados) => Repassar(saida, dados.Data, daSaidaDeErro: false);
        processo.ErrorDataReceived += (_, dados) => Repassar(saida, dados.Data, daSaidaDeErro: true);

        try
        {
            processo.Start();
        }
        catch (Win32Exception excecao)
        {
            return ResultadoDoProcesso.NaoIniciado($"{executavel}: {excecao.Message}");
        }

        processo.StandardInput.Close();
        processo.BeginOutputReadLine();
        processo.BeginErrorReadLine();
        try
        {
            await processo.WaitForExitAsync(cancelamento);
        }
        catch (OperationCanceledException) when (cancelamento.IsCancellationRequested)
        {
            await EncerrarAsync(processo, executavel, saida);
            return ResultadoDoProcesso.Cancelado();
        }

        processo.WaitForExit();
        return ResultadoDoProcesso.Encerrado(processo.ExitCode);
    }

    private static async Task EncerrarAsync(Process processo, string executavel, IProgress<LinhaDeSaida> saida)
    {
        while (!processo.HasExited)
        {
            try
            {
                processo.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException) when (processo.HasExited)
            {
            }
            catch (AggregateException) when (processo.HasExited)
            {
                saida.Report(new LinhaDeSaida($"{executavel} foi encerrado, mas um processo iniciado por ele pode continuar em execução. Confira no Gerenciador de Tarefas.", true));
            }
            catch (Exception excecao) when (excecao is Win32Exception or AggregateException)
            {
                saida.Report(new LinhaDeSaida($"Não foi possível cancelar {executavel}: {excecao.Message} Nova tentativa em {IntervaloEntreTentativasDeEncerrar.TotalSeconds} segundos.", true));
            }

            await Task.Run(() => processo.WaitForExit(IntervaloEntreTentativasDeEncerrar));
        }

        try
        {
            await processo.WaitForExitAsync().WaitAsync(IntervaloEntreTentativasDeEncerrar);
        }
        catch (TimeoutException)
        {
            saida.Report(new LinhaDeSaida($"{executavel} foi encerrado, mas a saída não terminou de ser lida. Um processo iniciado por ele pode continuar em execução.", true));
        }
    }

    private static void Repassar(IProgress<LinhaDeSaida> saida, string? texto, bool daSaidaDeErro)
    {
        if (texto is not null)
        {
            saida.Report(new LinhaDeSaida(texto, daSaidaDeErro));
        }
    }

    private static Encoding ObterCodificacaoDoConsole()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding((int)GetOEMCP());
    }

    [DllImport("kernel32.dll")]
    private static extern uint GetOEMCP();
}
