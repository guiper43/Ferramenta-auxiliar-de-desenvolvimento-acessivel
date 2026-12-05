using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Infraestrutura.Git;

public sealed class GitCli(TimeSpan prazoDeResposta, string executavel) : IGitRepositoryInfo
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

        var raiz = await ExecutarAsync(pasta, cancelamento, "rev-parse", "--show-toplevel");
        if (raiz.Codigo != 0 || string.IsNullOrWhiteSpace(raiz.Saida))
        {
            return null;
        }

        var origin = await ExecutarAsync(pasta, cancelamento, "remote", "get-url", "origin");
        var formato = await ExecutarAsync(pasta, cancelamento, "rev-parse", "--show-object-format");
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

    private async Task<(int Codigo, string Saida)> ExecutarAsync(string pasta, CancellationToken cancelamento, params string[] argumentos)
    {
        var inicio = new ProcessStartInfo(executavel)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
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
            prazo.CancelAfter(prazoDeResposta);
            try
            {
                var saida = processo.StandardOutput.ReadToEndAsync(prazo.Token);
                var erro = processo.StandardError.ReadToEndAsync(prazo.Token);
                await processo.WaitForExitAsync(prazo.Token);
                await erro;
                return (processo.ExitCode, await saida);
            }
            catch (OperationCanceledException)
            {
                await EncerrarAsync(processo);
                if (cancelamento.IsCancellationRequested)
                {
                    throw;
                }

                throw new FalhaDeOperacaoException($"O Git não respondeu em {prazoDeResposta.TotalSeconds} segundos em {pasta} e foi encerrado.");
            }
        }
    }

    private static async Task EncerrarAsync(Process processo)
    {
        var arvoreIncompleta = false;
        try
        {
            processo.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            return;
        }
        catch (Win32Exception)
        {
        }
        catch (AggregateException)
        {
            arvoreIncompleta = true;
        }

        try
        {
            await processo.WaitForExitAsync().WaitAsync(PrazoDeEncerramento);
        }
        catch (TimeoutException falha)
        {
            throw new FalhaDeOperacaoException($"O processo do Git (PID {processo.Id}) não terminou depois de {PrazoDeEncerramento.TotalSeconds} segundos. Encerre-o pelo Gerenciador de Tarefas.", falha);
        }

        if (arvoreIncompleta)
        {
            throw new FalhaDeOperacaoException($"O Git (PID {processo.Id}) foi interrompido, mas um processo iniciado por ele pode continuar em execução. Confira no Gerenciador de Tarefas.");
        }
    }
}
