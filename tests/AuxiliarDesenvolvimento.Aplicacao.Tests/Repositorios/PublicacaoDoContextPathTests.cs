using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Repositorios;

public sealed class PublicacaoDoContextPathTests
{
    [Theory]
    [InlineData(@"C:\OneDrive")]
    [InlineData(@"C:\OneDrive\servico-context-path")]
    [InlineData(@"C:\OneDrive\servico-context-path\repositorio")]
    public void RecusaOrigemEDestinoSobrepostos(string raiz)
    {
        var resultado = new PublicacaoDoContextPath(@"C:\OneDrive").DestinoDe("servico", raiz);

        Assert.False(resultado.Sucesso);
        Assert.Contains("precisam ficar separadas", resultado.Mensagem);
    }

    [Fact]
    public void AceitaPastasComPrefixoEmComum()
    {
        var resultado = new PublicacaoDoContextPath(@"C:\OneDrive")
            .DestinoDe("servico", @"C:\OneDrive\servico-context-path-extra");

        Assert.True(resultado.Sucesso);
        Assert.Equal(@"C:\OneDrive\servico-context-path", resultado.Valor);
    }
}
