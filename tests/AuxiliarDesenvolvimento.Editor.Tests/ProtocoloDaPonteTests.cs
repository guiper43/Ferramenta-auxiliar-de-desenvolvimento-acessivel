using AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

namespace AuxiliarDesenvolvimento.Editor.Tests;

public sealed class ProtocoloDaPonteTests
{
    [Theory]
    [InlineData("https://editor.prototipo.local/index.html", true)]
    [InlineData("https://editor.prototipo.local/", true)]
    [InlineData("http://editor.prototipo.local/index.html", false)]
    [InlineData("https://editor.prototipo.local:8443/index.html", false)]
    [InlineData("https://evil.example/index.html", false)]
    [InlineData("file:///C:/temp/index.html", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void ValidaOrigemPermitidaEstrita(string? origem, bool esperado)
    {
        Assert.Equal(esperado, ProtocoloDaPonte.OrigemEhPermitida(origem));
    }

    [Theory]
    [InlineData("{\"tipo\":\"executarShell\",\"acao\":\"calc.exe\"}")]
    [InlineData("{\"tipo\":\"gravarArquivo\",\"texto\":\"x\"}")]
    [InlineData("{\"tipo\":\"navegar\",\"texto\":\"https://example.com\"}")]
    [InlineData("{\"tipo\":\"eval\",\"texto\":\"1+1\"}")]
    [InlineData("{json-invalido")]
    [InlineData("")]
    public void RejeitaMensagensNaoAutorizadasOuMalformadas(string payload)
    {
        var resultado = ProtocoloDaPonte.ValidarRecebida(
            "https://editor.prototipo.local/index.html",
            payload,
            "mc-1");

        Assert.False(resultado.Valida);
        Assert.Null(resultado.Mensagem);
        Assert.False(string.IsNullOrWhiteSpace(resultado.MotivoRejeicao));
    }

    [Fact]
    public void RejeitaMensagemDeOrigemExternaMesmoComTipoValido()
    {
        var payload = "{\"tipo\":\"conteudoAlterado\",\"idDocumento\":\"mc-1\",\"texto\":\"abc\"}";
        var resultado = ProtocoloDaPonte.ValidarRecebida(
            "https://cdn.jsdelivr.net/index.html",
            payload,
            "mc-1");

        Assert.False(resultado.Valida);
        Assert.Contains("Origem", resultado.MotivoRejeicao, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ConteudoAlteradoInformaComprimentoEmCaracteres()
    {
        var payload = "{\"tipo\":\"conteudoAlterado\",\"idDocumento\":\"mc-1\",\"modificado\":true,\"comprimentoEmCaracteres\":4}";
        var resultado = ProtocoloDaPonte.ValidarRecebida(
            "https://editor.prototipo.local/index.html",
            payload,
            "mc-1");

        Assert.True(resultado.Valida);
        Assert.Equal(4, resultado.Mensagem!.ComprimentoEmCaracteres);
    }

    [Fact]
    public void IgnoraMensagemDeDocumentoAnterior()
    {
        var payload = "{\"tipo\":\"conteudoAlterado\",\"idDocumento\":\"mc-1\",\"texto\":\"antigo\"}";
        var resultado = ProtocoloDaPonte.ValidarRecebida(
            "https://editor.prototipo.local/index.html",
            payload,
            "mc-2");

        Assert.False(resultado.Valida);
        Assert.Contains("anterior", resultado.MotivoRejeicao, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void PreservaConteudoComTagsHtmlEScriptComoTextoPuro()
    {
        var textoComHtml = "<script>alert('xss')</script>\r\n<b>não executar</b>";
        var serializado = ProtocoloDaPonte.SerializarParaEditor(new MensagemParaEditor(
            "carregarDocumento",
            IdDocumento: "mc-1",
            Linguagem: "java",
            Texto: textoComHtml,
            TabMoveFoco: true));

        Assert.Contains("carregarDocumento", serializado, StringComparison.Ordinal);

        var recebidoJson = System.Text.Json.JsonSerializer.Serialize(new
        {
            tipo = "conteudoAlterado",
            idDocumento = "mc-1",
            texto = textoComHtml,
            modificado = true,
            linha = 1,
            coluna = 1
        });

        var resultado = ProtocoloDaPonte.ValidarRecebida(
            "https://editor.prototipo.local/index.html",
            recebidoJson,
            "mc-1");

        Assert.True(resultado.Valida);
        Assert.Equal(textoComHtml, resultado.Mensagem?.Texto);
    }

    [Fact]
    public void RejeitaAtalhoNaoListadaNaAllowlist()
    {
        var payload = "{\"tipo\":\"atalhoReservado\",\"atalho\":\"Ctrl+Alt+Delete\"}";
        var resultado = ProtocoloDaPonte.ValidarRecebida(
            "https://editor.prototipo.local/index.html",
            payload,
            "mc-1");

        Assert.False(resultado.Valida);
    }

    [Theory]
    [InlineData("Ctrl+P")]
    [InlineData("Ctrl+S")]
    [InlineData("Ctrl+G")]
    [InlineData("Ctrl+L")]
    [InlineData("Ctrl+Tab")]
    [InlineData("Ctrl+Shift+Tab")]
    [InlineData("F9")]
    public void AceitaAtalhosReservadosConhecidos(string atalho)
    {
        var payload = $"{{\"tipo\":\"atalhoReservado\",\"atalho\":\"{atalho}\"}}";
        var resultado = ProtocoloDaPonte.ValidarRecebida(
            "https://editor.prototipo.local/index.html",
            payload,
            "mc-1");

        Assert.True(resultado.Valida);
        Assert.Equal(atalho, resultado.Mensagem?.Atalho);
    }

    [Fact]
    public void RejeitaMensagemAcimaDoLimiteDeTamanho()
    {
        var grande = new string('a', ProtocoloDaPonte.LimiteMensagemEmBytes + 100);
        var payload = $"{{\"tipo\":\"conteudoAlterado\",\"idDocumento\":\"mc-1\",\"texto\":\"{grande}\"}}";

        var resultado = ProtocoloDaPonte.ValidarRecebida(
            "https://editor.prototipo.local/index.html",
            payload,
            "mc-1");

        Assert.False(resultado.Valida);
        Assert.Contains("limite", resultado.MotivoRejeicao, StringComparison.OrdinalIgnoreCase);
    }
}
