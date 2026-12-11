using System.Diagnostics;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.Infraestrutura.Git;

namespace AuxiliarDesenvolvimento.Infraestrutura.Tests.Git;

public sealed class GitCliClonagemTests : IDisposable
{
    private readonly PastaTemporaria pasta = new();
    private readonly GitCli git = new();

    public void Dispose() => pasta.Dispose();

    [Fact]
    public async Task ClonaRepositorioLocalComEspacosEAcentos()
    {
        var origem = pasta.Combinar("origem com acentuação");
        Directory.CreateDirectory(origem);
        ExecutarGit(origem, "init", "-q");
        await File.WriteAllTextAsync(Path.Combine(origem, "arquivo.txt"), "conteúdo");
        ExecutarGit(origem, "add", ".");
        ExecutarGit(origem, "-c", "user.name=Teste", "-c", "user.email=teste@localhost", "commit", "-qm", "inicial");
        var destino = pasta.Combinar("nova cópia");

        await git.ClonarAsync(new(origem, destino));

        Assert.Equal("conteúdo", await File.ReadAllTextAsync(Path.Combine(destino, "arquivo.txt")));
        var informacoes = await git.ObterAsync(destino);
        Assert.Equal(destino, informacoes!.Raiz, ignoreCase: true);
        Assert.Equal(origem.Replace('\\', '/'), informacoes.UrlDoOrigin!.Replace('\\', '/'));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RecusaPastaExistenteSemAlterarConteudo(bool vazia)
    {
        var destino = pasta.Combinar("existente");
        Directory.CreateDirectory(destino);
        var arquivo = Path.Combine(destino, "preservar.txt");
        if (!vazia) await File.WriteAllTextAsync(arquivo, "preservar");

        var falha = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => git.ClonarAsync(new("https://servidor/projeto.git", destino)));

        Assert.Contains("já existe", falha.Message);
        Assert.True(Directory.Exists(destino));
        if (!vazia) Assert.Equal("preservar", await File.ReadAllTextAsync(arquivo));
    }

    [Fact]
    public async Task FalhaDeGitNaoRetornaSucessoNemAlteraOutroArquivo()
    {
        var arquivo = pasta.Combinar("preservar.txt");
        await File.WriteAllTextAsync(arquivo, "preservar");
        var falha = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => git.ClonarAsync(new(pasta.Combinar("origem-ausente"), pasta.Combinar("destino"))));
        Assert.Contains("clonar", falha.Message);
        Assert.Equal("preservar", await File.ReadAllTextAsync(arquivo));
    }

    [Fact]
    public async Task CancelamentoAntesDoInicioNaoCriaDestino()
    {
        using var cancelamento = new CancellationTokenSource();
        cancelamento.Cancel();
        var destino = pasta.Combinar("destino");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => git.ClonarAsync(new("https://servidor/projeto.git", destino), cancelamento.Token));
        Assert.False(Directory.Exists(destino));
    }

    [Fact]
    public async Task CancelamentoEncerraProcessoDaClonagem()
    {
        var nomeDaEspera = "clone-" + Guid.NewGuid().ToString("N");
        var caminhoDoExecutavelDeEspera = pasta.Combinar(nomeDaEspera + ".exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "PING.EXE"), caminhoDoExecutavelDeEspera);
        var executavel = pasta.Combinar("git-lento.cmd");
        await File.WriteAllTextAsync(executavel, $"@\"%~dp0{nomeDaEspera}.exe\" -n 60 127.0.0.1 >nul");
        using var cancelamento = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        try
        {
            var clonagem = new GitCli(TimeSpan.FromSeconds(60), executavel)
                .ClonarAsync(new("https://servidor/projeto.git", pasta.Combinar("destino")), cancelamento.Token);
            for (var tentativa = 0; tentativa < 100 && !ExisteProcessoAtivo(nomeDaEspera) && !clonagem.IsCompleted; tentativa++)
            {
                await Task.Delay(50);
            }

            cancelamento.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => clonagem);
            Assert.False(ExisteProcessoAtivo(nomeDaEspera));
        }
        finally
        {
            foreach (var processo in Process.GetProcessesByName(nomeDaEspera))
            {
                using (processo)
                {
                    try { processo.Kill(); processo.WaitForExit(); }
                    catch (InvalidOperationException) { }
                }
            }

            for (var tentativa = 0; tentativa < 20 && File.Exists(caminhoDoExecutavelDeEspera); tentativa++)
            {
                try { File.Delete(caminhoDoExecutavelDeEspera); }
                catch (UnauthorizedAccessException) { await Task.Delay(50); }
                catch (IOException) { await Task.Delay(50); }
            }
        }
    }

    private static bool ExisteProcessoAtivo(string nome)
    {
        var ativo = false;
        foreach (var processo in Process.GetProcessesByName(nome))
        {
            using (processo)
            {
                try { ativo |= !processo.HasExited; }
                catch (InvalidOperationException) { }
            }
        }

        return ativo;
    }

    private static void ExecutarGit(string raiz, params string[] argumentos)
    {
        var inicio = new ProcessStartInfo("git") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argumento in new[] { "-C", raiz }.Concat(argumentos)) inicio.ArgumentList.Add(argumento);
        using var processo = Process.Start(inicio)!;
        processo.WaitForExit();
        Assert.True(processo.ExitCode == 0, processo.StandardError.ReadToEnd());
    }
}
