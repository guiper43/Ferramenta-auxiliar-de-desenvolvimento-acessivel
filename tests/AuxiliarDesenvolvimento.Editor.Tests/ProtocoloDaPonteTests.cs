using AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

namespace AuxiliarDesenvolvimento.Editor.Tests;

public sealed class ProtocoloDaPonteTests
{
    [Fact]
    public void AceitaNomeLongoDeDeclaracaoELimitaSomenteOAnuncio()
    {
        var nome = new string('a', 300);
        var json = System.Text.Json.JsonSerializer.Serialize(new
        {
            tipo = "navegacaoDeclaracao",
            idDocumento = "arquivo-1",
            versao = 1,
            revisao = 1,
            pedido = 1,
            situacao = "encontrada",
            tipoDeclaracao = "Método",
            nomeDeclaracao = nome,
            linha = 2,
            origemAtalho = false,
        });
        var resultado = ProtocoloDaPonte.ValidarRecebida(ProtocoloDaPonte.OrigemPermitida, json, "arquivo-1");
        Assert.True(resultado.Valida);
        Assert.Equal(nome, resultado.Mensagem!.NomeDeclaracao);
        Assert.Contains("…", AnuncioDeDeclaracao.Descrever("encontrada", "Método", nome, 2));
    }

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
        var payload = "{\"tipo\":\"conteudoAlterado\",\"idDocumento\":\"mc-1\",\"modificado\":true,\"versao\":2,\"comprimentoEmCaracteres\":4}";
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
        Assert.Contains("documento ativo", resultado.MotivoRejeicao, StringComparison.OrdinalIgnoreCase);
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
            versao = 2,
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

    [Fact]
    public void RejeitaCtrlPSubstituidoPorCtrlO()
    {
        var payload = "{\"tipo\":\"atalhoReservado\",\"atalho\":\"Ctrl+P\"}";
        var resultado = ProtocoloDaPonte.ValidarRecebida(
            "https://editor.prototipo.local/index.html",
            payload,
            "mc-1");

        Assert.False(resultado.Valida);
    }

    [Theory]
    [InlineData("Ctrl+O")]
    [InlineData("Ctrl+S")]
    [InlineData("Ctrl+G")]
    [InlineData("Ctrl+L")]
    [InlineData("Ctrl+Tab")]
    [InlineData("Ctrl+Shift+Tab")]
    [InlineData("F9")]
    [InlineData("Ctrl+J")]
    [InlineData("Ctrl+F4")]
    [InlineData("Ctrl+Shift+W")]
    [InlineData("Ctrl+Shift+E")]
    [InlineData("Alt+1")]
    [InlineData("Shift+F9")]
    [InlineData("Shift+F10")]
    [InlineData("Ctrl+F2")]
    [InlineData("F5")]
    [InlineData("Shift+F5")]
    [InlineData("F6")]
    [InlineData("F10")]
    [InlineData("F11")]
    [InlineData("Shift+F11")]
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

    [Fact]
    public void AceitaTextoAtualComPedidoEVersaoDoDocumentoAtivo()
    {
        var payload = "{\"tipo\":\"textoAtual\",\"idDocumento\":\"arquivo-1\",\"pedido\":3,\"versao\":7,\"texto\":\"class App {}\"}";

        var resultado = ProtocoloDaPonte.ValidarRecebida("https://editor.prototipo.local/index.html", payload, "arquivo-1");

        Assert.True(resultado.Valida);
        Assert.Equal(3, resultado.Mensagem?.Pedido);
        Assert.Equal(7, resultado.Mensagem?.Versao);
        Assert.Equal("class App {}", resultado.Mensagem?.Texto);
    }

    [Theory]
    [InlineData("textoAtual")]
    [InlineData("documentoCarregado")]
    public void RejeitaRespostasDeDocumentoQueNaoEstaAtivo(string tipo)
    {
        var payload = $"{{\"tipo\":\"{tipo}\",\"idDocumento\":\"arquivo-1\",\"pedido\":1,\"versao\":2,\"texto\":\"x\"}}";

        var resultado = ProtocoloDaPonte.ValidarRecebida("https://editor.prototipo.local/index.html", payload, "arquivo-2");

        Assert.False(resultado.Valida);
    }

    [Fact]
    public void SerializaCargaSomenteLeituraComRotulo()
    {
        var serializado = ProtocoloDaPonte.SerializarParaEditor(new MensagemParaEditor(
            "carregarDocumento",
            IdDocumento: "arquivo-1",
            Linguagem: "java",
            Texto: "x",
            SomenteLeitura: true,
            Rotulo: "Editor de código: App.java"));

        using var json = System.Text.Json.JsonDocument.Parse(serializado);
        Assert.True(json.RootElement.GetProperty("somenteLeitura").GetBoolean());
        Assert.Equal("Editor de código: App.java", json.RootElement.GetProperty("rotulo").GetString());
    }

    [Theory]
    [InlineData("src/App.java", "java")]
    [InlineData("web/PAGINA.JSP", "html")]
    [InlineData("config/application.properties", "ini")]
    [InlineData("README", "plaintext")]
    [InlineData("dados.bin", "plaintext")]
    public void EscolheALinguagemPelaExtensao(string caminho, string esperada)
    {
        Assert.Equal(esperada, LinguagemDoEditor.DoArquivo(caminho));
    }

    [Theory]
    [InlineData("{\"tipo\":\"conteudoAlterado\",\"idDocumento\":\"arquivo-1\",\"modificado\":true}", "arquivo-1")]
    [InlineData("{\"tipo\":\"documentoCarregado\",\"idDocumento\":\"arquivo-1\",\"versao\":1}", "")]
    [InlineData("{\"tipo\":\"textoAtual\",\"idDocumento\":\"arquivo-1\",\"versao\":1,\"texto\":\"x\"}", "arquivo-1")]
    [InlineData("{\"tipo\":\"textoAtual\",\"idDocumento\":\"arquivo-1\",\"versao\":1,\"pedido\":1}", "arquivo-1")]
    public void RejeitaMensagensDeDocumentoIncompletasOuSemDocumentoAtivo(string payload, string idAtivo)
    {
        var resultado = ProtocoloDaPonte.ValidarRecebida("https://editor.prototipo.local/index.html", payload, idAtivo);

        Assert.False(resultado.Valida);
    }

    [Theory]
    [InlineData("{\"tipo\":\"sugestaoFocada\",\"idDocumento\":\"arquivo-1\",\"texto\":\"println\",\"posicao\":1,\"total\":3}")]
    [InlineData("{\"tipo\":\"sugestaoAceita\",\"idDocumento\":\"arquivo-1\",\"texto\":\"println\"}")]
    public void AceitaSugestoesDoDocumentoAtivo(string payload)
    {
        var resultado = ProtocoloDaPonte.ValidarRecebida("https://editor.prototipo.local/index.html", payload, "arquivo-1");

        Assert.True(resultado.Valida);
    }

    [Theory]
    [InlineData("{\"tipo\":\"sugestaoFocada\",\"idDocumento\":\"arquivo-2\",\"texto\":\"println\",\"posicao\":1,\"total\":3}")]
    [InlineData("{\"tipo\":\"sugestaoFocada\",\"idDocumento\":\"arquivo-1\",\"texto\":\"\",\"posicao\":1,\"total\":3}")]
    [InlineData("{\"tipo\":\"sugestaoFocada\",\"idDocumento\":\"arquivo-1\",\"texto\":\"println\",\"posicao\":0,\"total\":3}")]
    [InlineData("{\"tipo\":\"sugestaoFocada\",\"idDocumento\":\"arquivo-1\",\"texto\":\"println\",\"posicao\":4,\"total\":3}")]
    [InlineData("{\"tipo\":\"sugestaoFocada\",\"idDocumento\":\"arquivo-1\",\"texto\":\"println\"}")]
    [InlineData("{\"tipo\":\"sugestaoAceita\",\"idDocumento\":\"arquivo-1\"}")]
    public void RejeitaSugestoesIncompletasOuDeOutroDocumento(string payload)
    {
        var resultado = ProtocoloDaPonte.ValidarRecebida("https://editor.prototipo.local/index.html", payload, "arquivo-1");

        Assert.False(resultado.Valida);
    }

    [Theory]
    [InlineData("{\"tipo\":\"focoAlterado\",\"focado\":true}", true, true)]
    [InlineData("{\"tipo\":\"focoAlterado\",\"focado\":false}", true, false)]
    [InlineData("{\"tipo\":\"focoAlterado\"}", false, null)]
    public void ValidaMudancaDeFocoDoEditor(string payload, bool valida, bool? focado)
    {
        var resultado = ProtocoloDaPonte.ValidarRecebida("https://editor.prototipo.local/index.html", payload, null);

        Assert.Equal(valida, resultado.Valida);
        Assert.Equal(focado, resultado.Mensagem?.Focado);
    }

    [Fact]
    public void SerializaAnuncioParaAPagina()
    {
        var json = ProtocoloDaPonte.SerializarParaEditor(new MensagemParaEditor("anunciar", Texto: "Linha 3 de 10"));

        Assert.Equal("{\"tipo\":\"anunciar\",\"texto\":\"Linha 3 de 10\"}", json);
    }

    [Fact]
    public void SerializaPedidoDeNavegacaoEntreDeclaracoes()
    {
        var serializado = ProtocoloDaPonte.SerializarParaEditor(new MensagemParaEditor(
            "navegarDeclaracao",
            IdDocumento: "arquivo-1",
            Direcao: "proxima",
            Pedido: 4,
            Focar: true));

        using var json = System.Text.Json.JsonDocument.Parse(serializado);
        Assert.Equal("navegarDeclaracao", json.RootElement.GetProperty("tipo").GetString());
        Assert.Equal("arquivo-1", json.RootElement.GetProperty("idDocumento").GetString());
        Assert.Equal("proxima", json.RootElement.GetProperty("direcao").GetString());
        Assert.Equal(4, json.RootElement.GetProperty("pedido").GetInt32());
        Assert.True(json.RootElement.GetProperty("focar").GetBoolean());
    }

    [Theory]
    [InlineData("{\"tipo\":\"navegacaoDeclaracao\",\"idDocumento\":\"arquivo-1\",\"versao\":1,\"revisao\":2,\"pedido\":1,\"situacao\":\"encontrada\",\"tipoDeclaracao\":\"Método\",\"nomeDeclaracao\":\"calcularTotal\",\"linha\":48}")]
    [InlineData("{\"tipo\":\"navegacaoDeclaracao\",\"idDocumento\":\"arquivo-1\",\"versao\":1,\"revisao\":1,\"pedido\":2,\"situacao\":\"encontrada\",\"tipoDeclaracao\":\"Classe\",\"nomeDeclaracao\":\"PedidoService\",\"linha\":3}")]
    [InlineData("{\"tipo\":\"navegacaoDeclaracao\",\"idDocumento\":\"arquivo-1\",\"versao\":1,\"revisao\":1,\"pedido\":3,\"situacao\":\"semAnterior\"}")]
    [InlineData("{\"tipo\":\"navegacaoDeclaracao\",\"idDocumento\":\"arquivo-1\",\"versao\":1,\"revisao\":1,\"pedido\":4,\"situacao\":\"semProxima\"}")]
    [InlineData("{\"tipo\":\"navegacaoDeclaracao\",\"idDocumento\":\"arquivo-1\",\"versao\":1,\"revisao\":1,\"pedido\":5,\"situacao\":\"semDeclaracoes\"}")]
    [InlineData("{\"tipo\":\"navegacaoDeclaracao\",\"idDocumento\":\"arquivo-1\",\"versao\":1,\"revisao\":1,\"pedido\":6,\"situacao\":\"semDeclaracoesComErro\"}")]
    [InlineData("{\"tipo\":\"navegacaoDeclaracao\",\"idDocumento\":\"arquivo-1\",\"versao\":1,\"revisao\":1,\"pedido\":7,\"situacao\":\"analisando\"}")]
    [InlineData("{\"tipo\":\"navegacaoDeclaracao\",\"idDocumento\":\"arquivo-1\",\"versao\":1,\"revisao\":1,\"pedido\":8,\"situacao\":\"linguagemNaoSuportada\"}")]
    public void AceitaMensagensValidasDeNavegacaoEntreDeclaracoes(string payload)
    {
        var resultado = ProtocoloDaPonte.ValidarRecebida("https://editor.prototipo.local/index.html", payload, "arquivo-1");

        Assert.True(resultado.Valida);
    }

    [Theory]
    [InlineData("{\"tipo\":\"navegacaoDeclaracao\",\"idDocumento\":\"arquivo-2\",\"versao\":1,\"revisao\":1,\"pedido\":1,\"situacao\":\"semProxima\"}")]
    [InlineData("{\"tipo\":\"navegacaoDeclaracao\",\"idDocumento\":\"arquivo-1\",\"revisao\":1,\"pedido\":1,\"situacao\":\"semProxima\"}")]
    [InlineData("{\"tipo\":\"navegacaoDeclaracao\",\"idDocumento\":\"arquivo-1\",\"versao\":1,\"pedido\":1,\"situacao\":\"semProxima\"}")]
    [InlineData("{\"tipo\":\"navegacaoDeclaracao\",\"idDocumento\":\"arquivo-1\",\"versao\":1,\"revisao\":1,\"situacao\":\"semProxima\"}")]
    [InlineData("{\"tipo\":\"navegacaoDeclaracao\",\"idDocumento\":\"arquivo-1\",\"versao\":1,\"revisao\":1,\"pedido\":0,\"situacao\":\"semProxima\"}")]
    [InlineData("{\"tipo\":\"navegacaoDeclaracao\",\"idDocumento\":\"arquivo-1\",\"versao\":1,\"revisao\":1,\"pedido\":1,\"situacao\":\"desconhecida\"}")]
    [InlineData("{\"tipo\":\"navegacaoDeclaracao\",\"idDocumento\":\"arquivo-1\",\"versao\":1,\"revisao\":1,\"pedido\":1,\"situacao\":\"encontrada\",\"tipoDeclaracao\":\"Script\",\"nomeDeclaracao\":\"x\",\"linha\":1}")]
    [InlineData("{\"tipo\":\"navegacaoDeclaracao\",\"idDocumento\":\"arquivo-1\",\"versao\":1,\"revisao\":1,\"pedido\":1,\"situacao\":\"encontrada\",\"tipoDeclaracao\":\"Método\",\"nomeDeclaracao\":\"\",\"linha\":1}")]
    [InlineData("{\"tipo\":\"navegacaoDeclaracao\",\"idDocumento\":\"arquivo-1\",\"versao\":1,\"revisao\":1,\"pedido\":1,\"situacao\":\"encontrada\",\"tipoDeclaracao\":\"Método\",\"nomeDeclaracao\":\"calcular\",\"linha\":0}")]
    public void RejeitaMensagensInvalidasDeNavegacaoEntreDeclaracoes(string payload)
    {
        var resultado = ProtocoloDaPonte.ValidarRecebida("https://editor.prototipo.local/index.html", payload, "arquivo-1");

        Assert.False(resultado.Valida);
    }
}
