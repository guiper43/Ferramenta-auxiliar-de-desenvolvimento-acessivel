using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Infraestrutura.Git;

public sealed partial class GitCli(TimeSpan prazoDeResposta, string executavel) : IGitRepositoryInfo
{
    private const int TamanhoDoHashSha256 = 64;
    private static readonly TimeSpan PrazoDeEncerramento = TimeSpan.FromSeconds(10);

    public GitCli()
        : this(TimeSpan.FromSeconds(60), "git")
    {
    }

    public async Task<InformacoesDoGit?> ObterAsync(string pasta, CancellationToken cancelamento = default)
    {
        if (!Directory.Exists(pasta))
        {
            return null;
        }

        var raiz = await ProcurarAsync(pasta, cancelamento, "rev-parse", "--show-toplevel");
        if (raiz.Codigo != 0 || string.IsNullOrWhiteSpace(raiz.Saida))
        {
            return null;
        }

        var origin = await ProcurarAsync(pasta, cancelamento, "remote", "get-url", "origin");
        var formato = await ProcurarAsync(pasta, cancelamento, "rev-parse", "--show-object-format");
        return new InformacoesDoGit(
            Path.GetFullPath(raiz.Saida.Trim()),
            origin.Codigo == 0 ? origin.Saida.Trim() : null,
            formato.Codigo == 0 && formato.Saida.Trim() == "sha256" ? TamanhoDoHashSha256 : LimitesDeCaminho.TamanhoDoHashSha1);
    }

    public async Task<IReadOnlyList<string>> ListarArquivosAsync(string raiz, CancellationToken cancelamento = default)
    {
        var listagem = await ExecutarAsync(raiz, cancelamento, "ls-files", "-c", "-o", "--exclude-standard", "-z");
        if (listagem.Codigo != 0)
        {
            throw new FalhaDeOperacaoException($"Não foi possível listar os arquivos do repositório {raiz}.");
        }

        return listagem.Saida.Split('\0', StringSplitOptions.RemoveEmptyEntries);
    }

    private Task<(int Codigo, string Saida, string Erro)> ProcurarAsync(string pasta, CancellationToken cancelamento, params string[] argumentos) =>
        ExecutarAsync(pasta, null, prazoDeResposta, subirAoRepositorioAcima: true, cancelamento, argumentos);

    private Task<(int Codigo, string Saida, string Erro)> ExecutarAsync(string pasta, CancellationToken cancelamento, params string[] argumentos) =>
        ExecutarAsync(pasta, null, prazoDeResposta, cancelamento, argumentos);

    private Task<(int Codigo, string Saida, string Erro)> ExecutarAsync(string pasta, string? entrada, TimeSpan prazoDaOperacao, CancellationToken cancelamento, params string[] argumentos) =>
        ExecutarAsync(pasta, entrada, prazoDaOperacao, subirAoRepositorioAcima: false, cancelamento, argumentos);

    private async Task<(int Codigo, string Saida, string Erro)> ExecutarAsync(
        string pasta,
        string? entrada,
        TimeSpan prazoDaOperacao,
        bool subirAoRepositorioAcima,
        CancellationToken cancelamento,
        params string[] argumentos)
    {
        var inicio = new ProcessStartInfo(executavel)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        inicio.Environment["GIT_TERMINAL_PROMPT"] = "0";
        foreach (var variavel in VariaveisQueEscolhemORepositorio)
        {
            inicio.Environment.Remove(variavel);
        }

        if (!subirAoRepositorioAcima && Path.GetDirectoryName(Path.GetFullPath(pasta)) is { } pastaAcima)
        {
            if (pastaAcima.Contains(Path.PathSeparator))
            {
                await GarantirRaizAsync(pasta, cancelamento);
            }
            else
            {
                inicio.Environment["GIT_CEILING_DIRECTORIES"] = pastaAcima;
            }
        }

        foreach (var argumento in (string[])["-c", "core.quotepath=false", "-C", pasta, .. argumentos])
        {
            inicio.ArgumentList.Add(argumento);
        }

        Process processo;
        try
        {
            processo = Process.Start(inicio)
                ?? throw new FalhaDeOperacaoException("Não foi possível iniciar o Git.");
        }
        catch (Win32Exception excecao)
        {
            throw new FalhaDeOperacaoException("O Git não foi encontrado. Instale o Git ou inclua-o no PATH.", excecao);
        }

        using (processo)
        using (var prazo = CancellationTokenSource.CreateLinkedTokenSource(cancelamento))
        {
            prazo.CancelAfter(prazoDaOperacao);
            try
            {
                var saida = processo.StandardOutput.ReadToEndAsync(prazo.Token);
                var erro = processo.StandardError.ReadToEndAsync(prazo.Token);
                await EnviarEntradaAsync(processo, entrada, prazo.Token);
                await processo.WaitForExitAsync(prazo.Token);
                return (processo.ExitCode, await saida, await erro);
            }
            catch (OperationCanceledException)
            {
                await EncerrarAsync(processo);
                if (cancelamento.IsCancellationRequested)
                {
                    throw;
                }

                throw new FalhaDeOperacaoException($"O Git não respondeu em {prazoDaOperacao.TotalSeconds} segundos em {pasta} e foi encerrado.");
            }
        }
    }

    private static readonly string[] VariaveisQueEscolhemORepositorio =
    [
        "GIT_DIR", "GIT_WORK_TREE", "GIT_INDEX_FILE", "GIT_COMMON_DIR", "GIT_OBJECT_DIRECTORY",
        "GIT_ALTERNATE_OBJECT_DIRECTORIES", "GIT_NAMESPACE", "GIT_DISCOVERY_ACROSS_FILESYSTEM",
    ];

    private async Task GarantirRaizAsync(string pasta, CancellationToken cancelamento)
    {
        var raiz = await ProcurarAsync(pasta, cancelamento, "rev-parse", "--show-toplevel");
        if (raiz.Codigo != 0 || string.IsNullOrWhiteSpace(raiz.Saida) || !Aplicacao.Repositorios.Caminhos.SaoIguais(raiz.Saida.Trim(), pasta))
        {
            throw new FalhaDeOperacaoException($"A pasta {pasta} não é mais a raiz de um repositório Git.");
        }
    }

    private static async Task EnviarEntradaAsync(Process processo, string? entrada, CancellationToken cancelamento)
    {
        try
        {
            if (entrada is not null)
            {
                await processo.StandardInput.WriteAsync(entrada.AsMemory(), cancelamento);
            }

            processo.StandardInput.Close();
        }
        catch (IOException)
        {
        }
    }

    private static async Task EncerrarAsync(Process processo)
    {
        var principal = ArvoreDeProcessos.Identificar(processo);
        var descendentes = ArvoreDeProcessos.Descendentes(processo);
        var cronometro = Stopwatch.StartNew();
        try
        {
            processo.Kill(entireProcessTree: true);
        }
        catch (Exception falha) when (falha is InvalidOperationException or Win32Exception or AggregateException)
        {
        }

        try
        {
            await processo.WaitForExitAsync().WaitAsync(ArvoreDeProcessos.Restante(PrazoDeEncerramento, cronometro));
        }
        catch (TimeoutException)
        {
            throw new GitAindaEmExecucaoException($"O processo do Git (PID {processo.Id}) não terminou depois de {PrazoDeEncerramento.TotalSeconds} segundos. Encerre-o pelo Gerenciador de Tarefas.", principal is null ? descendentes : [principal, .. descendentes]);
        }

        IReadOnlyList<ProcessoDoGit> arvore = principal is null
            ? descendentes
            : [.. descendentes, .. ArvoreDeProcessos.Descendentes(principal).Except(descendentes)];
        ArvoreDeProcessos.Encerrar(arvore);
        var ativos = await ArvoreDeProcessos.AguardarEncerramentoAsync(arvore, ArvoreDeProcessos.Restante(PrazoDeEncerramento, cronometro));
        if (ativos.Count > 0)
        {
            throw new GitAindaEmExecucaoException($"O Git foi interrompido, mas um processo iniciado por ele continua em execução (PID {string.Join(", ", ativos.Select(ativo => ativo.Id))}). Encerre-o pelo Gerenciador de Tarefas.", ativos);
        }
    }
}
