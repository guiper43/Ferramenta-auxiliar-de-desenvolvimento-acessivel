using AuxiliarDesenvolvimento.Aplicacao.Aplicacoes;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Aplicacoes;

public class VariavelDeAmbienteTests
{
    [Theory]
    [InlineData("CPF_HASH_PEPPER")]
    [InlineData("_INTERNA")]
    [InlineData("server_port2")]
    public void AceitaNomesDeVariavel(string nome) => Assert.True(VariavelDeAmbiente.NomeValido(nome));

    [Theory]
    [InlineData("")]
    [InlineData("2PORTA")]
    [InlineData("NOME COM ESPACO")]
    [InlineData("AÇÃO")]
    [InlineData("A=B")]
    [InlineData("A-B")]
    [InlineData("QUEBRA\nDE_LINHA")]
    public void RecusaNomesInvalidos(string nome) => Assert.False(VariavelDeAmbiente.NomeValido(nome));

    [Fact]
    public void LimitaONomeA255Caracteres()
    {
        Assert.True(VariavelDeAmbiente.NomeValido(new string('A', 255)));
        Assert.False(VariavelDeAmbiente.NomeValido(new string('A', 256)));
    }

    [Fact]
    public void RecusaValorComCaractereNulo() =>
        Assert.Equal("O valor de A tem um caractere nulo, que o Windows não aceita.", VariavelDeAmbiente.Validar([new("A", "x\0y")]));

    [Fact]
    public void AceitaValorVazioEDescreveAQuantidade()
    {
        Assert.Null(VariavelDeAmbiente.Validar([new("A", string.Empty)]));
        Assert.Equal("1 variável de ambiente", VariavelDeAmbiente.Descrever(1));
        Assert.Equal("3 variáveis de ambiente", VariavelDeAmbiente.Descrever(3));
    }

    [Fact]
    public void TextoDaVariavelNaoExpoeOValor()
    {
        Assert.Equal("SEGREDO", new VariavelDeAmbiente("SEGREDO", "valor-secreto").ToString());
        Assert.Equal("SEGREDO (valor indisponível)", new VariavelDeAmbiente("SEGREDO", null).ToString());
    }
}
