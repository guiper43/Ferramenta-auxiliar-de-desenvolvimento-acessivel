using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Repositorios;

public class NomeOriginalTests
{
    [Theory]
    [InlineData("https://github.com/empresa/seguros-auto-simulacao.git", "seguros-auto-simulacao")]
    [InlineData("https://github.com/empresa/seguros-auto-simulacao", "seguros-auto-simulacao")]
    [InlineData("https://github.com/empresa/seguros-auto-simulacao/", "seguros-auto-simulacao")]
    [InlineData("git@github.com:empresa/seguros-auto-simulacao.git", "seguros-auto-simulacao")]
    [InlineData("ssh://git@bitbucket.empresa.com:7999/proj/seguros-auto-simulacao.git", "seguros-auto-simulacao")]
    [InlineData("https://dev.azure.com/empresa/projeto/_git/seguros-auto-simulacao", "seguros-auto-simulacao")]
    [InlineData(@"C:\repositorios\seguros-auto-simulacao", "seguros-auto-simulacao")]
    [InlineData("  https://github.com/empresa/Repositorio.GIT  ", "Repositorio")]
    public void ExtraiNomeDoRemoto(string url, string esperado)
    {
        Assert.Equal(esperado, NomeOriginal.ExtrairDoRemoto(url));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("https://github.com/")]
    [InlineData(".git")]
    public void RetornaNuloQuandoNaoHaNome(string? url)
    {
        Assert.Null(NomeOriginal.ExtrairDoRemoto(url));
    }

    [Theory]
    [InlineData("seguros-auto-simulacao", true)]
    [InlineData("nome com espaço", true)]
    [InlineData(" nome", false)]
    [InlineData("nome?", false)]
    [InlineData("a/b", false)]
    [InlineData("..", false)]
    [InlineData("", false)]
    public void ValidaNomeComoNomeDePasta(string nome, bool valido)
    {
        Assert.Equal(valido, NomeOriginal.EhValido(nome));
    }
}
