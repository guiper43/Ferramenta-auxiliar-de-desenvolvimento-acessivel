using AuxiliarDesenvolvimento.App.Servicos;

namespace AuxiliarDesenvolvimento.Editor.Tests;

public class ProtecaoDeSegredosDpapiTests
{
    private readonly ProtecaoDeSegredosDpapi protecao = new();

    [Fact]
    public void CifraEDecifraParaOMesmoUsuario()
    {
        var protegido = protecao.Proteger("segredo ção 123");

        Assert.DoesNotContain("segredo", protegido);
        Assert.Equal("segredo ção 123", protecao.Revelar(protegido));
    }

    [Fact]
    public void CifraEDecifraValorVazio() => Assert.Equal(string.Empty, protecao.Revelar(protecao.Proteger(string.Empty)));

    [Theory]
    [InlineData("não é base64")]
    [InlineData("AAAA")]
    public void DevolveNuloQuandoNaoConsegueDecifrar(string protegido) => Assert.Null(protecao.Revelar(protegido));
}
