using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.Aplicacao.Tests.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Codigo;

public sealed class FormatoDoArquivoTests
{
    [Theory]
    [InlineData("", QuebraDeLinha.Nenhuma)]
    [InlineData("a\r\nb\r\n", QuebraDeLinha.Crlf)]
    [InlineData("a\nb", QuebraDeLinha.Lf)]
    [InlineData("a\rb", QuebraDeLinha.CrIsolado)]
    [InlineData("a\r\nb\n", QuebraDeLinha.Mista)]
    [InlineData("a\rb\n", QuebraDeLinha.Mista)]
    public void DetectaAQuebraDeLinha(string texto, QuebraDeLinha esperada)
    {
        Assert.Equal(esperada, FormatoDoArquivo.DetectarQuebraDeLinha(texto));
    }

    [Theory]
    [InlineData(QuebraDeLinha.Crlf, "a\nb\r\nc\rd", "a\r\nb\r\nc\r\nd")]
    [InlineData(QuebraDeLinha.Lf, "a\r\nb\rc\n", "a\nb\nc\n")]
    [InlineData(QuebraDeLinha.Nenhuma, "a\nb", "a\nb")]
    public void AplicaAQuebraDoFormato(QuebraDeLinha quebra, string texto, string esperado)
    {
        Assert.Equal(esperado, new FormatoDoArquivo(CodificacaoDoArquivo.Utf8, quebra).AplicarQuebraDeLinha(texto));
    }

    [Theory]
    [InlineData(CodificacaoDoArquivo.NaoIdentificada, QuebraDeLinha.Lf)]
    [InlineData(CodificacaoDoArquivo.Utf8, QuebraDeLinha.Mista)]
    [InlineData(CodificacaoDoArquivo.Utf8, QuebraDeLinha.CrIsolado)]
    public void NaoEditaFormatosQueSeriamConvertidos(CodificacaoDoArquivo codificacao, QuebraDeLinha quebra)
    {
        var formato = new FormatoDoArquivo(codificacao, quebra);

        Assert.False(formato.Editavel);
        Assert.NotNull(formato.MotivoSomenteLeitura);
    }
}

public sealed class EdicaoDeArquivosTests : IDisposable
{
    private static readonly FormatoDoArquivo Utf8Crlf = new(CodificacaoDoArquivo.Utf8, QuebraDeLinha.Crlf);
    private static readonly ImpressaoDoConteudo ImpressaoInicial = new(10, "INICIAL");
    private const string LocalInicial = @"D:\fisico\src\App.java";
    private readonly string raiz = Path.Combine(Path.GetTempPath(), "auxiliar-edicao-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly ArquivosSimulados arquivos = new();
    private readonly CaminhosFisicosSimulados caminhosFisicos = new();
    private readonly Repositorio repositorio;
    private readonly EdicaoDeArquivos edicao;

    public EdicaoDeArquivosTests()
    {
        Directory.CreateDirectory(raiz);
        repositorio = new Repositorio(Guid.NewGuid(), "servico", raiz, null, ConfiguracaoDeDebug.Padrao);
        caminhosFisicos.Apelidar(raiz, @"D:\fisico");
        edicao = new EdicaoDeArquivos(arquivos, caminhosFisicos);
    }

    public void Dispose() => Directory.Delete(raiz, recursive: true);

    private async Task<DocumentoEditavel> AbrirAsync(FormatoDoArquivo? formato = null)
    {
        arquivos.Conteudo = new ConteudoEmDisco("class App {}\r\n", formato ?? Utf8Crlf, ImpressaoInicial, LocalInicial);
        var aberto = await edicao.AbrirAsync(repositorio, "src\\App.java");
        var documento = aberto.Valor!.Documento;
        documento.MarcarCarregado(1);
        return documento;
    }

    [Fact]
    public async Task AbreComFormatoImpressaoENomeDoArquivo()
    {
        arquivos.Conteudo = new ConteudoEmDisco("a\r\nb", Utf8Crlf, ImpressaoInicial, LocalInicial);

        var aberto = await edicao.AbrirAsync(repositorio, "src\\App.java");

        Assert.True(aberto.Sucesso);
        Assert.Equal("App.java aberto para edição, 2 linhas.", aberto.Mensagem);
        Assert.Equal("src/App.java", aberto.Valor!.Documento.CaminhoRelativo);
        Assert.Equal(Path.Combine(raiz, "src", "App.java"), arquivos.Lidos.Single());
        Assert.Equal(ImpressaoInicial, aberto.Valor.Documento.ImpressaoSalva);
        Assert.Equal("Sem alterações", aberto.Valor.Documento.DescricaoDoEstado);
    }

    [Fact]
    public async Task AbreSomenteParaLeituraComOMotivo()
    {
        arquivos.Conteudo = new ConteudoEmDisco("a", new FormatoDoArquivo(CodificacaoDoArquivo.NaoIdentificada, QuebraDeLinha.Nenhuma), ImpressaoInicial, LocalInicial);

        var aberto = await edicao.AbrirAsync(repositorio, "dados.properties");

        Assert.True(aberto.Sucesso);
        Assert.False(aberto.Valor!.Documento.Editavel);
        Assert.Contains("somente para leitura", aberto.Mensagem);
        Assert.Contains("codificação", aberto.Mensagem);
    }

    [Theory]
    [InlineData("../fora.java")]
    [InlineData("")]
    public async Task RecusaAbrirForaDoRepositorio(string relativo)
    {
        var aberto = await edicao.AbrirAsync(repositorio, relativo);

        Assert.False(aberto.Sucesso);
        Assert.Empty(arquivos.Lidos);
    }

    [Theory]
    [InlineData(@"D:\Fisico\src\App.java")]
    [InlineData(@"D:\fisico-irmao\App.java")]
    [InlineData(@"E:\externo\App.java")]
    public async Task RecusaAbrirArquivoFisicamenteForaDaRaiz(string local)
    {
        arquivos.Conteudo = new ConteudoEmDisco("a", Utf8Crlf, ImpressaoInicial, local);

        var aberto = await edicao.AbrirAsync(repositorio, "src\\App.java");

        Assert.False(aberto.Sucesso);
        Assert.Contains("fisicamente fora", aberto.Mensagem);
    }

    [Fact]
    public async Task InformaFalhaDeLeitura()
    {
        arquivos.FalhaDeLeitura = "O arquivo parece ser binário.";

        var aberto = await edicao.AbrirAsync(repositorio, "App.class");

        Assert.False(aberto.Sucesso);
        Assert.Equal("Não foi possível abrir App.class. O arquivo parece ser binário.", aberto.Mensagem);
    }

    [Fact]
    public async Task SalvaComAImpressaoAbertaEMarcaAVersaoGravada()
    {
        var documento = await AbrirAsync();
        documento.RegistrarVersao(2);
        var novaImpressao = new ImpressaoDoConteudo(12, "NOVA");
        arquivos.ProximaGravacao = ResultadoDaGravacao.Gravado(novaImpressao);

        var resultado = await edicao.SalvarAsync(repositorio, documento, "class App2 {}\r\n", 2);

        Assert.True(resultado.Sucesso);
        Assert.Equal("App.java salvo.", resultado.Mensagem);
        var gravacao = Assert.Single(arquivos.Gravacoes);
        Assert.Equal(Path.Combine(raiz, "src", "App.java"), gravacao.Caminho);
        Assert.Equal("class App2 {}\r\n", gravacao.Texto);
        Assert.Equal(ImpressaoInicial, gravacao.ImpressaoEsperada);
        Assert.Equal(LocalInicial, gravacao.LocalEsperado);
        Assert.False(documento.Modificado);
        Assert.Equal(novaImpressao, documento.ImpressaoSalva);
    }

    [Fact]
    public async Task EdicoesDuranteOSalvamentoContinuamPendentes()
    {
        var documento = await AbrirAsync();
        documento.RegistrarVersao(2);
        var gravacao = new TaskCompletionSource<ResultadoDaGravacao>();
        arquivos.GravacaoPendente = gravacao.Task;

        var salvamento = edicao.SalvarAsync(repositorio, documento, "v2", 2);
        Assert.True(documento.Salvando);
        Assert.Equal("Salvando", documento.DescricaoDoEstado);
        documento.RegistrarVersao(3);
        var concorrente = await edicao.SalvarAsync(repositorio, documento, "v3", 3);
        gravacao.SetResult(ResultadoDaGravacao.Gravado(new ImpressaoDoConteudo(2, "V2")));
        await salvamento;

        Assert.Equal(SituacaoDoSalvamento.EmAndamento, concorrente.Situacao);
        Assert.Single(arquivos.Gravacoes);
        Assert.Equal(2, documento.VersaoSalva);
        Assert.True(documento.Modificado);
    }

    [Fact]
    public async Task DesfazerAteAVersaoSalvaDeixaODocumentoSemAlteracoes()
    {
        var documento = await AbrirAsync();
        documento.RegistrarVersao(2);
        Assert.True(documento.Modificado);

        documento.RegistrarVersao(1);

        Assert.False(documento.Modificado);
    }

    [Fact]
    public async Task NaoGravaSemAlteracoes()
    {
        var documento = await AbrirAsync();

        var resultado = await edicao.SalvarAsync(repositorio, documento, "class App {}\r\n", 1);

        Assert.Equal(SituacaoDoSalvamento.SemAlteracoes, resultado.Situacao);
        Assert.True(resultado.Sucesso);
        Assert.Empty(arquivos.Gravacoes);
    }

    [Theory]
    [InlineData(SituacaoDoSalvamento.AlteradoExternamente, "alterado fora do FADDA")]
    [InlineData(SituacaoDoSalvamento.Removido, "não existe mais")]
    [InlineData(SituacaoDoSalvamento.SomenteLeitura, "somente leitura")]
    [InlineData(SituacaoDoSalvamento.SemPermissao, "Sem permissão")]
    [InlineData(SituacaoDoSalvamento.CaractereNaoRepresentavel, "UTF-8")]
    [InlineData(SituacaoDoSalvamento.CaractereNulo, "caractere nulo")]
    [InlineData(SituacaoDoSalvamento.GravacaoNaoConfirmada, "não confirmou")]
    [InlineData(SituacaoDoSalvamento.LocalAlterado, "local de App.java no disco mudou")]
    [InlineData(SituacaoDoSalvamento.Falha, "disco cheio")]
    public async Task FalhaPreservaODocumentoModificadoEPermiteNovaTentativa(SituacaoDoSalvamento situacao, string trecho)
    {
        var documento = await AbrirAsync();
        documento.RegistrarVersao(2);
        arquivos.ProximaGravacao = new ResultadoDaGravacao(situacao, Detalhe: "disco cheio");

        var resultado = await edicao.SalvarAsync(repositorio, documento, "v2", 2);

        Assert.False(resultado.Sucesso);
        Assert.Equal(situacao, resultado.Situacao);
        Assert.Contains(trecho, resultado.Mensagem);
        Assert.Contains("As alterações continuam no editor.", resultado.Mensagem);
        Assert.True(documento.Modificado);
        Assert.False(documento.Salvando);
        Assert.Equal(ImpressaoInicial, documento.ImpressaoSalva);
        Assert.Contains("Modificado, não salvo.", documento.DescricaoDoEstado);

        arquivos.ProximaGravacao = ResultadoDaGravacao.Gravado(new ImpressaoDoConteudo(2, "V2"));
        var novaTentativa = await edicao.SalvarAsync(repositorio, documento, "v2", 2);

        Assert.True(novaTentativa.Sucesso);
        Assert.False(documento.Modificado);
        Assert.Equal("Sem alterações", documento.DescricaoDoEstado);
    }

    [Fact]
    public async Task IncluiNaMensagemOAvisoDeArquivosResiduais()
    {
        var documento = await AbrirAsync();
        documento.RegistrarVersao(2);
        arquivos.ProximaGravacao = ResultadoDaGravacao.Gravado(new ImpressaoDoConteudo(2, "V2")) with { Aviso = "A versão anterior do arquivo ficou em X." };

        var resultado = await edicao.SalvarAsync(repositorio, documento, "v2", 2);

        Assert.Equal("App.java salvo. A versão anterior do arquivo ficou em X.", resultado.Mensagem);
    }

    [Fact]
    public async Task SobrescritaConfirmadaNaoExigeAImpressao()
    {
        var documento = await AbrirAsync();
        documento.RegistrarVersao(2);

        await edicao.SalvarAsync(repositorio, documento, "v2", 2, sobrescreverVersaoEmDisco: true);

        Assert.Null(Assert.Single(arquivos.Gravacoes).ImpressaoEsperada);
    }

    [Fact]
    public async Task ExcecaoNaGravacaoLiberaODocumentoMantendoAsAlteracoes()
    {
        var documento = await AbrirAsync();
        documento.RegistrarVersao(2);
        arquivos.GravacaoPendente = Task.FromException<ResultadoDaGravacao>(new OperationCanceledException());

        await Assert.ThrowsAsync<OperationCanceledException>(() => edicao.SalvarAsync(repositorio, documento, "v2", 2));

        Assert.False(documento.Salvando);
        Assert.True(documento.Modificado);
        Assert.Equal("O salvamento foi cancelado.", documento.UltimaFalha);
    }

    [Fact]
    public async Task RecusaSalvarDocumentoDeOutroRepositorio()
    {
        var documento = await AbrirAsync();
        documento.RegistrarVersao(2);
        var outro = repositorio with { Id = Guid.NewGuid() };

        var resultado = await edicao.SalvarAsync(outro, documento, "v2", 2);

        Assert.Equal(SituacaoDoSalvamento.ForaDoRepositorio, resultado.Situacao);
        Assert.Empty(arquivos.Gravacoes);
    }

    [Fact]
    public async Task RecusaSalvarDocumentoSomenteLeitura()
    {
        var documento = await AbrirAsync(new FormatoDoArquivo(CodificacaoDoArquivo.Utf8, QuebraDeLinha.Mista));
        documento.RegistrarVersao(2);

        var resultado = await edicao.SalvarAsync(repositorio, documento, "v2", 2);

        Assert.Equal(SituacaoDoSalvamento.FormatoNaoEditavel, resultado.Situacao);
        Assert.Empty(arquivos.Gravacoes);
    }

    [Fact]
    public async Task RevalidaOCaminhoAoSalvar()
    {
        var externa = raiz + "-externa";
        Directory.CreateDirectory(externa);
        Directory.CreateDirectory(Path.Combine(raiz, "src"));
        var documento = await AbrirAsync();
        documento.RegistrarVersao(2);
        Directory.Delete(Path.Combine(raiz, "src"));
        CriarJuncao(Path.Combine(raiz, "src"), externa);
        try
        {
            var resultado = await edicao.SalvarAsync(repositorio, documento, "v2", 2);

            Assert.Equal(SituacaoDoSalvamento.ForaDoRepositorio, resultado.Situacao);
            Assert.Contains("link que aponta para fora", resultado.Mensagem);
            Assert.Empty(arquivos.Gravacoes);
            Assert.True(documento.Modificado);
        }
        finally
        {
            Directory.Delete(Path.Combine(raiz, "src"));
            Directory.Delete(externa, recursive: true);
        }
    }

    private static void CriarJuncao(string link, string destino)
    {
        using var processo = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe")
        {
            ArgumentList = { "/d", "/c", "mklink", "/J", link, destino },
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        })!;
        processo.StandardOutput.ReadToEnd();
        processo.WaitForExit();
        Assert.Equal(0, processo.ExitCode);
    }

    private sealed record GravacaoRegistrada(string Caminho, string LocalEsperado, string Texto, FormatoDoArquivo Formato, ImpressaoDoConteudo? ImpressaoEsperada);

    private sealed class ArquivosSimulados : IArquivoDeTexto
    {
        public ConteudoEmDisco? Conteudo { get; set; }

        public string? FalhaDeLeitura { get; set; }

        public ResultadoDaGravacao ProximaGravacao { get; set; } = ResultadoDaGravacao.Gravado(new ImpressaoDoConteudo(1, "GRAVADO"));

        public Task<ResultadoDaGravacao>? GravacaoPendente { get; set; }

        public List<string> Lidos { get; } = [];

        public List<GravacaoRegistrada> Gravacoes { get; } = [];

        public Task<ConteudoEmDisco> LerAsync(string caminho, CancellationToken cancelamento = default)
        {
            Lidos.Add(caminho);
            return FalhaDeLeitura is { } falha
                ? Task.FromException<ConteudoEmDisco>(new FalhaDeOperacaoException(falha))
                : Task.FromResult(Conteudo!);
        }

        public Task<ResultadoDaGravacao> GravarAsync(string caminho, string localEsperado, string texto, FormatoDoArquivo formato, ImpressaoDoConteudo? impressaoEsperada, CancellationToken cancelamento = default)
        {
            Gravacoes.Add(new GravacaoRegistrada(caminho, localEsperado, texto, formato, impressaoEsperada));
            return GravacaoPendente ?? Task.FromResult(ProximaGravacao);
        }
    }
}
