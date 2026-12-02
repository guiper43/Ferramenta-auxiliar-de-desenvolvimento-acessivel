using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Infraestrutura.Git;

public sealed class GitCli : IGitRepositoryInfo
{
    private const int TamanhoDoHashSha256 = 64;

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

    private static async Task<(int Codigo, string Saida)> ExecutarAsync(string pasta, CancellationToken cancelamento, params string[] argumentos)
    {
        var inicio = new ProcessStartInfo("git")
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

        try
        {
            using var processo = Process.Start(inicio)
                ?? throw new FalhaDeOperacaoException("Não foi possível iniciar o Git.");
            var saida = processo.StandardOutput.ReadToEndAsync(cancelamento);
            var erro = processo.StandardError.ReadToEndAsync(cancelamento);
            await processo.WaitForExitAsync(cancelamento);
            await erro;
            return (processo.ExitCode, await saida);
        }
        catch (Win32Exception excecao)
        {
            throw new FalhaDeOperacaoException("O Git não foi encontrado. Instale o Git ou inclua-o no PATH.", excecao);
        }
    }
}
