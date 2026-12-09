using AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

namespace AuxiliarDesenvolvimento.Editor.Tests;

public sealed class AnuncioDeDeclaracaoTests
{
    [Fact]
    public void FormataDeclaracaoEncontradaComTipoNomeELinha()
    {
        var texto = AnuncioDeDeclaracao.Descrever("encontrada", "Método", "calcularTotal", 48);

        Assert.Equal("Método calcularTotal, linha 48.", texto);
    }

    [Theory]
    [InlineData("semAnterior", "Não há declaração anterior.")]
    [InlineData("semProxima", "Não há próxima declaração.")]
    [InlineData("semDeclaracoes", "Nenhuma declaração encontrada neste arquivo.")]
    [InlineData("semDeclaracoesComErro", "Nenhuma declaração Java reconhecida; o arquivo contém trechos incompletos.")]
    [InlineData("analisando", "Analisando a estrutura Java do arquivo. Aguarde.")]
    [InlineData("linguagemNaoSuportada", "Navegação entre declarações disponível apenas para arquivos Java.")]
    [InlineData("indisponivel", "A análise estrutural Java está indisponível no momento.")]
    public void FormataMensagensDeLimiteEIndisponibilidade(string situacao, string esperado)
    {
        Assert.Equal(esperado, AnuncioDeDeclaracao.Descrever(situacao));
    }

    [Fact]
    public void RemoveQuebrasDeLinhaELimitaNomeMuitoLongo()
    {
        var nomeLongo = "metodo\r\n" + new string('a', 250);
        var texto = AnuncioDeDeclaracao.Descrever("encontrada", "Construtor", nomeLongo, 12);

        Assert.DoesNotContain("\r", texto);
        Assert.DoesNotContain("\n", texto);
        Assert.Contains("…", texto);
        Assert.EndsWith(", linha 12.", texto);
    }
}
