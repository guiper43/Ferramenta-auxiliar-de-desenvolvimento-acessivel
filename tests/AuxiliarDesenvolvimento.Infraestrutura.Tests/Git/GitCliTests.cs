using System.Diagnostics;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Infraestrutura.Git;

namespace AuxiliarDesenvolvimento.Infraestrutura.Tests.Git;

public sealed class GitCliTests : IDisposable
{
    private readonly PastaTemporaria pasta = new();
    private readonly GitCli git = new();

    public void Dispose() => pasta.Dispose();

    private string CriarRepositorio(string nome, string? origin = null)
    {
        var raiz = pasta.Combinar(nome);
        Directory.CreateDirectory(raiz);
        ExecutarGit(raiz, "init", "-q");
        if (origin is not null)
        {
            ExecutarGit(raiz, "remote", "add", "origin", origin);
        }

        return raiz;
    }

    private static void ExecutarGit(string pasta, params string[] argumentos)
    {
        var inicio = new ProcessStartInfo("git") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argumento in (string[])["-C", pasta, .. argumentos])
        {
            inicio.ArgumentList.Add(argumento);
        }

        using var processo = Process.Start(inicio)!;
        processo.WaitForExit();
        Assert.Equal(0, processo.ExitCode);
    }

    [Fact]
    public async Task InterrompeAListagemQuandoOPrazoVence()
    {
        var raiz = CriarRepositorio("prazo");
        using var cancelamento = new CancellationTokenSource();
        await cancelamento.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => git.ListarArquivosAsync(raiz, cancelamento.Token));
    }

    [Fact]
    public async Task EncerraOGitQueNaoRespondeNoPrazo()
    {
        var raiz = CriarRepositorio("sem-resposta");
        var nomeDaEspera = $"espera-{Guid.NewGuid():N}";
        File.Copy(Path.Combine(Environment.SystemDirectory, "PING.EXE"), pasta.Combinar($"{nomeDaEspera}.exe"));
        var gitParado = pasta.Combinar("git-parado.cmd");
        await File.WriteAllTextAsync(gitParado, $"@\"%~dp0{nomeDaEspera}.exe\" -n 60 127.0.0.1 >nul");
        var gitLento = new GitCli(TimeSpan.FromSeconds(1), gitParado);

        var falha = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => gitLento.ListarArquivosAsync(raiz));

        Assert.Contains("não respondeu", falha.Message);
        var restantes = Process.GetProcessesByName(nomeDaEspera);
        foreach (var restante in restantes)
        {
            restante.Kill();
            restante.WaitForExit();
        }

        Assert.Empty(restantes);
    }

    [Fact]
    public async Task IdentificaRaizOriginEFormatoAPartirDeUmaSubpasta()
    {
        var raiz = CriarRepositorio("seguros-auto-simulacao", "https://github.com/empresa/seguros-auto-simulacao.git");
        var subpasta = Path.Combine(raiz, "src", "main");
        Directory.CreateDirectory(subpasta);

        var informacoes = await git.ObterAsync(subpasta);

        Assert.NotNull(informacoes);
        Assert.Equal(raiz, informacoes.Raiz, ignoreCase: true);
        Assert.Equal("https://github.com/empresa/seguros-auto-simulacao.git", informacoes.UrlDoOrigin);
        Assert.Equal(40, informacoes.TamanhoDoHash);
    }

    [Fact]
    public async Task InformaOriginAusente()
    {
        var raiz = CriarRepositorio("sem-origin");

        var informacoes = await git.ObterAsync(raiz);

        Assert.Null(informacoes!.UrlDoOrigin);
    }

    [Fact]
    public async Task RetornaNuloParaPastaForaDeRepositorioOuInexistente()
    {
        var comum = pasta.Combinar("comum");
        Directory.CreateDirectory(comum);

        Assert.Null(await git.ObterAsync(comum));
        Assert.Null(await git.ObterAsync(pasta.Combinar("inexistente")));
    }

    [Fact]
    public async Task ListaArquivosRastreadosENaoIgnoradosComAcentos()
    {
        var raiz = CriarRepositorio("listagem");
        Directory.CreateDirectory(Path.Combine(raiz, "src"));
        await File.WriteAllTextAsync(Path.Combine(raiz, "src", "Configuração.java"), "class X {}");
        await File.WriteAllTextAsync(Path.Combine(raiz, "ignorado.log"), "log");
        await File.WriteAllTextAsync(Path.Combine(raiz, ".gitignore"), "*.log");

        var arquivos = await git.ListarArquivosAsync(raiz);

        Assert.Contains("src/Configuração.java", arquivos);
        Assert.Contains(".gitignore", arquivos);
        Assert.DoesNotContain("ignorado.log", arquivos);
    }
}
