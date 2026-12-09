using AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

namespace AuxiliarDesenvolvimento.Editor.Tests;

public sealed class AnuncioDeSugestaoTests
{
    [Fact]
    public void PrimeiraSugestaoIncluiInstrucaoDeUso()
    {
        var anuncio = AnuncioDeSugestao.DescreverFocada("println", null, 1, 3, comInstrucao: true);

        Assert.Equal("Sugestão: println, 1 de 3. Tab aceita, setas percorrem, Escape fecha.", anuncio);
    }

    [Fact]
    public void SugestoesSeguintesLeemTextoDetalheEPosicao()
    {
        var anuncio = AnuncioDeSugestao.DescreverFocada("toString", "String", 2, 5, comInstrucao: false);

        Assert.Equal("toString, String, 2 de 5.", anuncio);
    }

    [Fact]
    public void SugestaoAceitaInformaOTextoInserido()
    {
        Assert.Equal("Sugestão aceita: println.", AnuncioDeSugestao.DescreverAceita("println"));
    }

    [Fact]
    public void TextoLongoOuComQuebrasEhResumido()
    {
        var anuncio = AnuncioDeSugestao.DescreverAceita("linha1\nlinha2" + new string('a', 300));

        Assert.StartsWith("Sugestão aceita: linha1 linha2", anuncio);
        Assert.Equal("Sugestão aceita: ".Length + AnuncioDeSugestao.LimiteDaDescricao + ".".Length, anuncio.Length);
        Assert.EndsWith("….", anuncio);
    }

    [Fact]
    public void TextoEDetalheLongosRespeitamOLimiteJuntos()
    {
        var anuncio = AnuncioDeSugestao.DescreverFocada(new string('a', 300), new string('b', 300), 1, 2, comInstrucao: false);

        Assert.Equal(AnuncioDeSugestao.LimiteDaDescricao + ", 1 de 2.".Length, anuncio.Length);
        Assert.EndsWith("…, 1 de 2.", anuncio);
    }
}
