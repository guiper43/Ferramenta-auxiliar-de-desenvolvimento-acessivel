using System.IO;
using System.Text;
using AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

namespace AuxiliarDesenvolvimento.Editor.Tests;

public sealed class NucleoEExemplosTests
{
    [Theory]
    [InlineData("https://editor.prototipo.local/index.html", true)]
    [InlineData("https://editor.prototipo.local/monaco/vs/loader.js", true)]
    [InlineData("https://cdnjs.cloudflare.com/ajax/libs/monaco-editor/0.58.0/min/vs/loader.js", false)]
    [InlineData("http://editor.prototipo.local/index.html", false)]
    [InlineData("file:///C:/Windows/System32/cmd.exe", false)]
    [InlineData("data:text/html,<script>alert(1)</script>", false)]
    [InlineData("javascript:void(0)", false)]
    public void ValidadorDeNavegacaoBloqueiaOrigensExternasEEsquemasInseguros(string uri, bool permitido)
    {
        Assert.Equal(permitido, ValidadorDeNavegacaoWebView.NavegacaoPermitida(uri, paginaJaCarregada: false));
    }

    [Theory]
    [InlineData("https://editor.prototipo.local/index.html")]
    [InlineData("https://editor.prototipo.local/")]
    public void ValidadorBloqueiaRecargaDepoisDaPrimeiraCarga(string uri)
    {
        Assert.False(ValidadorDeNavegacaoWebView.NavegacaoPermitida(uri, paginaJaCarregada: true));
    }

    [Fact]
    public void ExemplosCobremTodosOsCenariosDoCriterioDeAceite()
    {
        var classeJava = ExemplosDeCodigo.ObterPorId("classe-java").GerarConteudo();
        var acentos = ExemplosDeCodigo.ObterPorId("acentos-pontuacao").GerarConteudo();
        var longas = ExemplosDeCodigo.ObterPorId("linhas-longas").GerarConteudo();
        var grande = ExemplosDeCodigo.ObterPorId("arquivo-grande").GerarConteudo();

        Assert.Contains("public class PedidoService", classeJava, StringComparison.Ordinal);
        Assert.Contains('\t', acentos);
        Assert.Contains("áàâãéêíóôõúç", acentos, StringComparison.Ordinal);
        Assert.Contains("\r\n\r\n", acentos, StringComparison.Ordinal);

        var maiorLinha = longas.Split("\r\n").Max(linha => linha.Length);
        Assert.True(maiorLinha >= 1000, $"Maior linha esperada >= 1000, obtida {maiorLinha}.");

        var bytesGrande = Encoding.UTF8.GetByteCount(grande);
        Assert.InRange(bytesGrande, 3_800_000, ExemplosDeCodigo.LimiteMaximoEmBytes);
    }

    [Fact]
    public void DocumentoEmMemoriaMarcaAlteracoesERecarregaSemSalvarEmDisco()
    {
        var doc = new DocumentoEmMemoria("doc-1", "classe-java", "Classe Java", "PedidoService.java", "java", "linha 1");
        Assert.True(doc.SomenteEmMemoria);
        Assert.False(doc.Modificado);
        Assert.Equal(1, doc.Revisao);

        Assert.True(doc.AtualizarTexto("linha 1 editada"));
        Assert.True(doc.Modificado);
        Assert.Equal(2, doc.Revisao);
        Assert.Contains("não salvo", doc.DescricaoDeEstado, StringComparison.OrdinalIgnoreCase);

        doc.RecarregarOriginal();
        Assert.False(doc.Modificado);
        Assert.Equal(3, doc.Revisao);
        Assert.Equal("linha 1", doc.TextoAtual);

        doc.RegistrarEstadoExterno(modificado: true, comprimentoEmCaracteres: 128);
        Assert.True(doc.Modificado);
        Assert.Equal(128, doc.ComprimentoEmCaracteres);
        Assert.Equal(4, doc.Revisao);

        doc.RegistrarEstadoExterno(modificado: false, comprimentoEmCaracteres: 7);
        Assert.False(doc.Modificado);
    }

    [Fact]
    public void ComprimentoDoDocumentoContaCaracteresENaoBytesUtf8()
    {
        var doc = new DocumentoEmMemoria("doc-1", "acentos", "Acentos", "Acentos.java", "java", "ação");

        Assert.Equal(4, doc.ComprimentoEmCaracteres);
        Assert.Equal(6, Encoding.UTF8.GetByteCount(doc.TextoAtual));
    }

    [Fact]
    public void ComprimentoDoDocumentoContaUnidadesUtf16ComoOMonaco()
    {
        var doc = new DocumentoEmMemoria("doc-1", "emoji", "Emoji", "Emoji.java", "java", "a😀");

        Assert.Equal(3, doc.ComprimentoEmCaracteres);
    }

    [Fact]
    public void RegistroDeMedicoesFormataOperacoesEMemoria()
    {
        var registro = new RegistroDeMedicoes();
        Assert.Contains("Nenhuma", registro.FormatarResumo(), StringComparison.OrdinalIgnoreCase);

        registro.Adicionar("Monaco + WebView2", "PedidoService.java", "Abertura de exemplo", 12.345, 2048);
        var resumo = registro.FormatarResumo();
        Assert.Contains("Monaco + WebView2", resumo, StringComparison.Ordinal);
        Assert.Contains("PedidoService.java", resumo, StringComparison.Ordinal);
        Assert.Contains("12.35 ms", resumo, StringComparison.Ordinal);
        Assert.Contains("2048 caracteres UTF-16", resumo, StringComparison.Ordinal);
    }

    [Fact]
    public void VerificadorDetectaRuntimeAusenteComMensagemClara()
    {
        var pastaTemporaria = Path.Combine(Path.GetTempPath(), $"prototipo-wv2-{Guid.NewGuid():N}");
        Directory.CreateDirectory(pastaTemporaria);
        try
        {
            var diagnostico = VerificadorDeRuntimeWebView2.Avaliar(() => null, pastaTemporaria);
            Assert.False(diagnostico.Disponivel);
            Assert.Null(diagnostico.VersaoRuntimeWebView2);
            Assert.Contains("WebView2", diagnostico.Mensagem, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(pastaTemporaria, recursive: true);
        }
    }

    [Fact]
    public void VerificadorDetectaAssetsLocaisAusentesMesmoComRuntimeDisponivel()
    {
        var pastaTemporaria = Path.Combine(Path.GetTempPath(), $"prototipo-wv2-{Guid.NewGuid():N}");
        Directory.CreateDirectory(pastaTemporaria);
        try
        {
            var diagnostico = VerificadorDeRuntimeWebView2.Avaliar(() => "158.0.4370.61", pastaTemporaria);
            Assert.False(diagnostico.Disponivel);
            Assert.False(diagnostico.AssetsLocaisPresentes);
            Assert.Equal("158.0.4370.61", diagnostico.VersaoRuntimeWebView2);
            Assert.Contains("preparar-monaco.ps1", diagnostico.Mensagem, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(pastaTemporaria, recursive: true);
        }
    }

    [Fact]
    public void VerificadorConfirmaAmbienteProntoQuandoRuntimeELoaderLocaisExistem()
    {
        var pastaTemporaria = Path.Combine(Path.GetTempPath(), $"prototipo-wv2-{Guid.NewGuid():N}");
        var pastaVs = Path.Combine(pastaTemporaria, "monaco", "vs");
        Directory.CreateDirectory(pastaVs);
        File.WriteAllText(Path.Combine(pastaVs, "loader.js"), string.Empty);
        try
        {
            var diagnostico = VerificadorDeRuntimeWebView2.Avaliar(() => "158.0.4370.61", pastaTemporaria);
            Assert.True(diagnostico.Disponivel);
            Assert.True(diagnostico.AssetsLocaisPresentes);
        }
        finally
        {
            Directory.Delete(pastaTemporaria, recursive: true);
        }
    }

    [Fact]
    public void AnalisadorDePosicaoBuscaEIndentacaoOperaSobreTextoReal()
    {
        var texto = "linha 1\r\n    linha 2\r\nlinha 3";
        var posicao = AnalisadorDePosicaoTextBox.CalcularPosicao(texto, 13);
        Assert.Equal(2, posicao.Linha);
        Assert.Equal(5, posicao.Coluna);
        Assert.Equal(3, posicao.TotalLinhas);

        var busca = AnalisadorDePosicaoTextBox.Buscar(texto, "LINHA 2", 0, reverso: false);
        Assert.True(busca.Encontrou);
        Assert.Equal(13, busca.IndiceInicio);

        var desindentado = AnalisadorDePosicaoTextBox.AjustarIndentacao(texto, 13, 0, desindentar: true);
        Assert.True(desindentado.Alterou);
        Assert.Equal("linha 1\r\nlinha 2\r\nlinha 3", desindentado.TextoResultante);
    }
}
