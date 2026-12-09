using AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

namespace AuxiliarDesenvolvimento.Editor.Tests;

public sealed class ProtocoloDaPonteTests
{
    [Theory]
    [InlineData(200, 1, "arquivo", "Método", true)]
    [InlineData(201, 1, "arquivo", "Método", false)]
    [InlineData(1, 0, "arquivo", "Método", false)]
    [InlineData(1, 1, "antigo", "Método", false)]
    [InlineData(1, 1, "arquivo", "desconhecido", false)]
    public void ValidaEstruturaLimitadaComDocumentoEPosicao(int quantidade, int linha, string documento, string tipo, bool valida)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(new
        {
            tipo = "estruturaJava", idDocumento = documento, versao = 1, revisao = 1, pedido = 1,
            situacao = "pronta", total = quantidade,
            itens = Enumerable.Range(1, quantidade).Select(id => new { id, assinatura = "executar()", tipo, caminho = "A", linha, coluna = 1 })
        });
        Assert.Equal(valida, ProtocoloDaPonte.ValidarRecebida(ProtocoloDaPonte.OrigemPermitida, json, "arquivo").Valida);
    }

    [Theory]
    [InlineData("pronta", "1", true)]
    [InlineData("indisponivel", "0", true)]
    [InlineData("pronta", "null", false)]
    [InlineData("desatualizado", "0", false)]
    [InlineData("pronta", "0", false)]
    public void RejeitaEstruturaSemTotalOuComSituacaoDesconhecida(string situacao, string total, bool valida)
    {
        var itens = situacao == "pronta" ? """[{"id":1,"assinatura":"A","tipo":"Classe","caminho":"","linha":1,"coluna":7}]""" : "[]";
        var json = $$"""{"tipo":"estruturaJava","idDocumento":"arquivo","versao":1,"revisao":1,"pedido":1,"situacao":"{{situacao}}","total":{{total}},"itens":{{itens}}}""";

        Assert.Equal(valida, ProtocoloDaPonte.ValidarRecebida(ProtocoloDaPonte.OrigemPermitida, json, "arquivo").Valida);
    }

    [Theory]
    [InlineData(200, 200, true)]
    [InlineData(201, 1, false)]
    [InlineData(1, 201, false)]
    public void RejeitaItemDeEstruturaComRepresentacaoAcimaDoLimite(int tamanhoAssinatura, int tamanhoCaminho, bool valida)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(new
        {
            tipo = "estruturaJava", idDocumento = "arquivo", versao = 1, revisao = 1, pedido = 1, situacao = "pronta", total = 1,
            itens = new[] { new { id = 1, assinatura = new string('a', tamanhoAssinatura), tipo = "Método", caminho = new string('c', tamanhoCaminho), linha = 1, coluna = 1 } }
        });
        Assert.Equal(valida, ProtocoloDaPonte.ValidarRecebida(ProtocoloDaPonte.OrigemPermitida, json, "arquivo").Valida);
    }

    [Theory]
    [InlineData(198)]
    [InlineData(199)]
    public void DescricaoNaoCortaParSubstitutoNaFronteiraDoLimite(int inicioDoEmoji)
    {
        var assinatura = new string('a', inicioDoEmoji) + "😀" + new string('b', 50);
        var descricao = new DeclaracaoJava(1, assinatura, "Método", assinatura, 1, 1).Descricao;

        Assert.DoesNotContain(descricao, char.IsSurrogate);
        Assert.Equal($"Método {new string('a', Math.Min(inicioDoEmoji, 199))}…, linha 1, em {new string('a', Math.Min(inicioDoEmoji, 199))}…", descricao);
        var json = System.Text.Json.JsonSerializer.Serialize(new { tipo = "atalhoReservado", atalho = "Ctrl+L", contexto = descricao });
        Assert.True(ProtocoloDaPonte.ValidarRecebida(ProtocoloDaPonte.OrigemPermitida, json, "arquivo").Valida);
    }

    [Fact]
    public void ContextoComEmojiCompletoPassaENaFronteiraCortadaFicaRejeitado()
    {
        var completo = new string('a', 998) + "😀";
        var valido = $$"""{"tipo":"atalhoReservado","atalho":"Ctrl+L","contexto":"{{completo}}"}""";
        var isolado = $$"""{"tipo":"atalhoReservado","atalho":"Ctrl+L","contexto":"{{new string('a', 999)}}\ud83d"}""";

        var aceita = ProtocoloDaPonte.ValidarRecebida(ProtocoloDaPonte.OrigemPermitida, valido, "arquivo");
        Assert.True(aceita.Valida);
        Assert.Equal(completo, aceita.Mensagem!.Contexto);
        Assert.False(ProtocoloDaPonte.ValidarRecebida(ProtocoloDaPonte.OrigemPermitida, isolado, "arquivo").Valida);
    }

    [Fact]
    public void CargaDoHostEhOpcionalNaMensagemParaOEditor()
    {
        Assert.DoesNotContain("carga", ProtocoloDaPonte.SerializarParaEditor(new MensagemParaEditor("focarEditor")), StringComparison.Ordinal);
        Assert.Equal("""{"tipo":"focarEditor","idDocumento":"arquivo","carga":3}""",
            ProtocoloDaPonte.SerializarParaEditor(new MensagemParaEditor("focarEditor", IdDocumento: "arquivo", Carga: 3)));
    }

    [Fact]
    public void DescricaoDaDeclaracaoLimitaAssinaturaECaminhoSemAlterarOsDados()
    {
        var assinatura = "longo(" + string.Join(", ", Enumerable.Range(0, 40).Select(i => $"int parametro{i}")) + ")";
        var caminho = string.Join(" > ", Enumerable.Range(0, 40).Select(i => $"Classe{i}"));
        var declaracao = new DeclaracaoJava(1, assinatura, "Método", caminho, 3, 5);

        var descricao = declaracao.Descricao;

        Assert.Equal($"Método {assinatura[..199]}…, linha 3, em {caminho[..199]}…", descricao);
        Assert.Equal(assinatura, declaracao.Assinatura);
        Assert.Equal(caminho, declaracao.Caminho);
        Assert.Equal("Classe A, linha 1", new DeclaracaoJava(2, "A", "Classe", "", 1, 7).Descricao);
    }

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
    [InlineData("Ctrl+F12")]
    [InlineData("Ctrl+Tab")]
    [InlineData("Ctrl+Shift+Tab")]
    [InlineData("F9")]
    [InlineData("Ctrl+J")]
    [InlineData("Ctrl+F4")]
    [InlineData("Ctrl+Shift+W")]
    [InlineData("Ctrl+Shift+E")]
    [InlineData("Alt+1")]
    [InlineData("Alt+2")]
    [InlineData("Alt+3")]
    [InlineData("Alt+4")]
    [InlineData("Alt+M")]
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
