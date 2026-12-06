using AuxiliarDesenvolvimento.Infraestrutura.Git;

namespace AuxiliarDesenvolvimento.Infraestrutura.Tests.Git;

[CollectionDefinition(Nome, DisableParallelization = true)]
public sealed class AmbienteDoProcessoSemParalelismo
{
    public const string Nome = "Ambiente do processo sem paralelismo";
}

[Collection(AmbienteDoProcessoSemParalelismo.Nome)]
public sealed class GitForaDeRepositorioTests : IDisposable
{
    private const string LimiteDeBuscaDoGit = "GIT_CEILING_DIRECTORIES";
    private readonly PastaTemporaria pasta = new();
    private readonly GitCli git = new();

    public void Dispose() => pasta.Dispose();

    [Fact]
    public async Task RetornaNuloParaPastaForaDeRepositorioOuInexistente()
    {
        var comum = pasta.Combinar("comum");
        Directory.CreateDirectory(comum);
        var limiteAnterior = Environment.GetEnvironmentVariable(LimiteDeBuscaDoGit);
        Environment.SetEnvironmentVariable(LimiteDeBuscaDoGit, pasta.Caminho);
        try
        {
            Assert.Null(await git.ObterAsync(comum));
            Assert.Null(await git.ObterAsync(pasta.Combinar("inexistente")));
        }
        finally
        {
            Environment.SetEnvironmentVariable(LimiteDeBuscaDoGit, limiteAnterior);
        }
    }
}
