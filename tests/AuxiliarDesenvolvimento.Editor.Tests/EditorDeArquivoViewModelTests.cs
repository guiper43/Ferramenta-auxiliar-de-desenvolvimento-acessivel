using System.IO;
using System.Text;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Builds;
using AuxiliarDesenvolvimento.Aplicacao.Codigo;
using AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;
using AuxiliarDesenvolvimento.Aplicacao.Execucoes;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.App.Editor;
using AuxiliarDesenvolvimento.App.Servicos;
using AuxiliarDesenvolvimento.App.ViewModels;
using AuxiliarDesenvolvimento.App.Views;
using AuxiliarDesenvolvimento.Infraestrutura.Arquivos;

namespace AuxiliarDesenvolvimento.Editor.Tests;

public sealed class EditorDeArquivoViewModelTests : IDisposable
{
    private const string Caminho = "src/App.java";
    private readonly string raiz = Path.Combine(Path.GetTempPath(), "auxiliar-editor-vm-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly SuperficieSimulada superficie = new();
    private readonly DialogosSimulados dialogos = new();
    private readonly AnunciadorSimulado anunciador = new();
    private readonly Notificador notificador;
    private readonly PontosDeParada pontosDeParada = new();
    private readonly AmbienteDoRepositorio ambiente;
    private readonly Repositorio repositorio;
    private readonly EditorDeArquivoViewModel editor;
    private bool depuracaoAtiva;

    public EditorDeArquivoViewModelTests()
    {
        Directory.CreateDirectory(Path.Combine(raiz, "src"));
        File.WriteAllText(CaminhoNoDisco, "class App {}\r\n", new UTF8Encoding(false));
        repositorio = new Repositorio(Guid.NewGuid(), "servico", raiz, null, ConfiguracaoDeDebug.Padrao);
        ambiente = new AmbienteDoRepositorio(repositorio.Id);
        notificador = new Notificador(anunciador);
        editor = new EditorDeArquivoViewModel(
            new EdicaoDeArquivos(new ArquivoDeTextoNoDisco(), new CaminhosFisicosDoWindows()),
            new ArquivosDeCodigo(new GitSimulado([Caminho]), new LeitorDeCodigoNoDisco()),
            pontosDeParada,
            _ => depuracaoAtiva,
            dialogos,
            notificador);
        editor.DefinirSuperficie(superficie);
        editor.Conectar(repositorio, ambiente);
        superficie.AoCarregar = id => editor.RegistrarCarga(id, 1);
    }

    private string CaminhoNoDisco => Path.Combine(raiz, "src", "App.java");

    public void Dispose() => Directory.Delete(raiz, recursive: true);

    private async Task AbrirAsync()
    {
        Assert.True(await editor.AbrirAsync(Caminho));
        editor.RegistrarCarga(superficie.IdCarregado!, 1);
    }

    private void Digitar(string texto, int versao)
    {
        superficie.Texto = texto;
        superficie.Versao = versao;
        editor.RegistrarAlteracao(superficie.IdCarregado!, versao);
    }

    [Fact]
    public async Task AbreOArquivoNaSuperficieComLinguagemERotulo()
    {
        await AbrirAsync();

        Assert.Equal("class App {}\r\n", superficie.Texto);
        Assert.Equal("java", superficie.Linguagem);
        Assert.False(superficie.SomenteLeitura);
        Assert.Equal("Editor de código: App.java", superficie.Rotulo);
        Assert.False(editor.Documento!.Modificado);
        Assert.StartsWith("src/App.java.", editor.Estado);
    }

    [Fact]
    public async Task SalvaOTextoDoEditorEMarcaAVersaoComoSalva()
    {
        await AbrirAsync();
        Digitar("class App { int x; }\r\n", 2);

        await editor.SalvarAsync();

        Assert.Equal("class App { int x; }\r\n", File.ReadAllText(CaminhoNoDisco));
        Assert.Equal((superficie.IdCarregado, 2), superficie.UltimoSalvo);
        Assert.False(editor.Documento!.Modificado);
        Assert.Contains("App.java", notificador.UltimoStatus);
    }

    [Fact]
    public async Task UsaAVersaoMaisRecenteDoEditorAoSalvarMesmoSemEventoDeAlteracao()
    {
        await AbrirAsync();
        superficie.Texto = "class App { int y; }\r\n";
        superficie.Versao = 5;

        await editor.SalvarAsync();

        Assert.Equal("class App { int y; }\r\n", File.ReadAllText(CaminhoNoDisco));
        Assert.Equal((superficie.IdCarregado, 5), superficie.UltimoSalvo);
    }

    [Fact]
    public async Task NaoGravaQuandoOEditorNaoEntregaOTexto()
    {
        await AbrirAsync();
        Digitar("alterado", 2);
        superficie.Responde = false;

        await editor.SalvarAsync();

        Assert.Equal("class App {}\r\n", File.ReadAllText(CaminhoNoDisco));
        Assert.Contains("Nada foi gravado", notificador.UltimoStatus);
        Assert.True(editor.Documento!.Modificado);
    }

    [Fact]
    public async Task CancelarAoFecharMantemAsAlteracoes()
    {
        await AbrirAsync();
        Digitar("alterado", 2);
        dialogos.Escolhas.Enqueue(null);

        Assert.False(await editor.FecharAsync());
        Assert.True(editor.Documento!.Modificado);
        Assert.Equal("class App {}\r\n", File.ReadAllText(CaminhoNoDisco));
    }

    [Fact]
    public async Task EdicaoFicaBloqueadaDuranteADecisaoELiberadaAoCancelar()
    {
        await AbrirAsync();
        Digitar("alterado", 2);
        dialogos.EdicaoBloqueadaAoPerguntar = () => superficie.EdicaoBloqueada;
        dialogos.Escolhas.Enqueue(null);

        Assert.False(await editor.FecharAsync());
        Assert.Equal([true], dialogos.BloqueiosAoPerguntar);
        Assert.False(superficie.EdicaoBloqueada);
    }

    [Fact]
    public async Task EdicaoContinuaBloqueadaAteFecharDepoisDeDescartar()
    {
        await AbrirAsync();
        Digitar("alterado", 2);
        dialogos.Escolhas.Enqueue(1);

        Assert.True(await editor.FecharAsync());
        Assert.True(superficie.EdicaoBloqueada);
    }

    [Fact]
    public async Task RecarregarDoDiscoFuncionaDuranteOFechamentoDoRepositorio()
    {
        await AbrirAsync();
        File.WriteAllText(CaminhoNoDisco, "externo\r\n");
        Digitar("do editor\r\n", 2);
        ambiente.Fechando = true;
        dialogos.Escolhas.Enqueue(0);
        dialogos.Escolhas.Enqueue(1);
        dialogos.Confirmacoes.Enqueue(true);

        Assert.True(await editor.FecharAsync());
        Assert.Equal("externo\r\n", superficie.Texto);
        Assert.Equal("externo\r\n", File.ReadAllText(CaminhoNoDisco));
    }

    [Fact]
    public async Task FecharConfereOTextoMesmoAntesDaConfirmacaoDeCarga()
    {
        superficie.AoCarregar = null;
        Assert.True(await editor.AbrirAsync(Caminho));
        superficie.Versao = 2;
        dialogos.Escolhas.Enqueue(null);

        Assert.False(await editor.FecharAsync());
        Assert.Single(dialogos.Perguntas);
    }

    [Fact]
    public async Task RecarregarDepoisDeConflitoBloqueiaAEdicaoAteACarga()
    {
        await AbrirAsync();
        File.WriteAllText(CaminhoNoDisco, "externo\r\n");
        Digitar("do editor\r\n", 2);
        dialogos.Escolhas.Enqueue(1);
        dialogos.Confirmacoes.Enqueue(true);

        await editor.SalvarAsync();

        Assert.Equal("externo\r\n", superficie.Texto);
        Assert.True(superficie.BloqueadaAoCarregar);
        Assert.False(superficie.EdicaoBloqueada);
    }

    [Fact]
    public async Task DescartarAoFecharNaoGrava()
    {
        await AbrirAsync();
        Digitar("alterado", 2);
        dialogos.Escolhas.Enqueue(1);

        Assert.True(await editor.FecharAsync());
        Assert.Equal("class App {}\r\n", File.ReadAllText(CaminhoNoDisco));
    }

    [Fact]
    public async Task SalvarAoFecharGravaAntesDeFechar()
    {
        await AbrirAsync();
        Digitar("class App { int z; }\r\n", 2);
        dialogos.Escolhas.Enqueue(0);

        Assert.True(await editor.FecharAsync());
        Assert.Equal("class App { int z; }\r\n", File.ReadAllText(CaminhoNoDisco));
    }

    [Fact]
    public async Task FecharPerguntaQuandoOTextoMudouAntesDoEventoDeAlteracao()
    {
        await AbrirAsync();
        superficie.Texto = "digitado agora";
        superficie.Versao = 3;
        dialogos.Escolhas.Enqueue(null);

        Assert.False(await editor.FecharAsync());
        Assert.Single(dialogos.Perguntas);
    }

    [Fact]
    public async Task FecharSemAlteracoesNaoPergunta()
    {
        await AbrirAsync();

        Assert.True(await editor.FecharAsync());
        Assert.Empty(dialogos.Perguntas);
    }

    [Fact]
    public async Task AlteracaoExternaPodeSerSobrescritaComConfirmacao()
    {
        await AbrirAsync();
        File.WriteAllText(CaminhoNoDisco, "externo\r\n");
        Digitar("do editor\r\n", 2);
        dialogos.Escolhas.Enqueue(0);
        dialogos.Confirmacoes.Enqueue(true);

        await editor.SalvarAsync();

        Assert.Equal("do editor\r\n", File.ReadAllText(CaminhoNoDisco));
        Assert.False(editor.Documento!.Modificado);
    }

    [Fact]
    public async Task AlteracaoExternaSemConfirmacaoDeSobrescritaNaoGrava()
    {
        await AbrirAsync();
        File.WriteAllText(CaminhoNoDisco, "externo\r\n");
        Digitar("do editor\r\n", 2);
        dialogos.Escolhas.Enqueue(0);
        dialogos.Confirmacoes.Enqueue(false);

        await editor.SalvarAsync();

        Assert.Equal("externo\r\n", File.ReadAllText(CaminhoNoDisco));
        Assert.True(editor.Documento!.Modificado);
    }

    [Fact]
    public async Task AlteracaoExternaPodeSerRecarregadaDoDisco()
    {
        await AbrirAsync();
        var primeiroId = superficie.IdCarregado;
        File.WriteAllText(CaminhoNoDisco, "externo\r\n");
        Digitar("do editor\r\n", 2);
        dialogos.Escolhas.Enqueue(1);
        dialogos.Confirmacoes.Enqueue(true);

        await editor.SalvarAsync();

        Assert.Equal("externo\r\n", File.ReadAllText(CaminhoNoDisco));
        Assert.Equal("externo\r\n", superficie.Texto);
        Assert.NotEqual(primeiroId, superficie.IdCarregado);
    }

    [Fact]
    public async Task ArquivoRemovidoSoERecriadoComConfirmacao()
    {
        await AbrirAsync();
        File.Delete(CaminhoNoDisco);
        Digitar("recriado\r\n", 2);
        dialogos.Confirmacoes.Enqueue(false);

        await editor.SalvarAsync();
        Assert.False(File.Exists(CaminhoNoDisco));

        dialogos.Confirmacoes.Enqueue(true);
        await editor.SalvarAsync();
        Assert.Equal("recriado\r\n", File.ReadAllText(CaminhoNoDisco));
    }

    [Fact]
    public async Task ArquivoQueReapareceDuranteAConfirmacaoDeRecriarNaoESobrescrito()
    {
        await AbrirAsync();
        File.Delete(CaminhoNoDisco);
        Digitar("recriado\r\n", 2);
        dialogos.AoConfirmar = () => File.WriteAllText(CaminhoNoDisco, "de outro processo\r\n");
        dialogos.Confirmacoes.Enqueue(true);

        await editor.SalvarAsync();

        Assert.Equal("de outro processo\r\n", File.ReadAllText(CaminhoNoDisco));
        Assert.True(editor.Documento!.Modificado);
    }

    [Fact]
    public async Task SalvarAoFecharPerguntaDeNovoSeOTextoMudouDuranteOSalvamento()
    {
        await AbrirAsync();
        Digitar("class App { int z; }\r\n", 2);
        superficie.AoMarcarSalvo = () =>
        {
            superficie.AoMarcarSalvo = null;
            superficie.Texto = "digitado durante o salvamento";
            superficie.Versao = 3;
        };
        dialogos.Escolhas.Enqueue(0);
        dialogos.Escolhas.Enqueue(null);

        Assert.False(await editor.FecharAsync());
        Assert.Equal(2, dialogos.Perguntas.Count);
        Assert.Equal("class App { int z; }\r\n", File.ReadAllText(CaminhoNoDisco));
    }

    [Fact]
    public async Task FecharPerguntaQuandoOEditorNaoConfirmaOTexto()
    {
        await AbrirAsync();
        superficie.Responde = false;
        dialogos.Escolhas.Enqueue(null);

        Assert.False(await editor.FecharAsync());
        Assert.Single(dialogos.Perguntas);
    }

    [Fact]
    public async Task TrocaDeArquivoLeOProximoAntesDeConferirAsAlteracoes()
    {
        File.WriteAllText(Path.Combine(raiz, "src", "Outro.java"), "class Outro {}\r\n");
        await AbrirAsync();
        dialogos.Escolhas.Enqueue(null);
        superficie.Texto = "digitado enquanto o outro era lido";
        superficie.Versao = 4;

        Assert.False(await editor.AbrirAsync("src/Outro.java"));
        Assert.Equal("App.java", editor.Documento!.Nome);
        Assert.Single(dialogos.Perguntas);
    }

    [Fact]
    public async Task EditorDesconectadoIgnoraBuscaTardia()
    {
        dialogos.ArquivoEscolhido = Caminho;
        editor.Desconectar();

        await editor.BuscarArquivoAsync();

        Assert.Null(editor.Documento);
        Assert.Null(superficie.IdCarregado);
    }

    [Fact]
    public async Task AvisaUmaVezSobreBreakpointsDoArquivoSalvo()
    {
        pontosDeParada.Alternar(repositorio.Id, Caminho, 1);
        await AbrirAsync();
        Digitar("class App { int a; }\r\n", 2);

        await editor.SalvarAsync();
        Assert.Contains("breakpoints", notificador.UltimoStatus);

        Digitar("class App { int b; }\r\n", 3);
        await editor.SalvarAsync();
        Assert.DoesNotContain("breakpoints", notificador.UltimoStatus);
    }

    [Fact]
    public async Task AvisaSobreDepuracaoAtivaMesmoSemBreakpoints()
    {
        depuracaoAtiva = true;
        await AbrirAsync();
        Digitar("class App { int a; }\r\n", 2);

        await editor.SalvarAsync();

        Assert.Contains("depuração", notificador.UltimoStatus);
    }

    [Fact]
    public async Task ArquivoComQuebrasMistasAbreSomenteLeituraESalvarERecusado()
    {
        File.WriteAllText(CaminhoNoDisco, "a\r\nb\nc\r\n");
        await AbrirAsync();

        Assert.True(superficie.SomenteLeitura);
        await editor.SalvarAsync();

        Assert.Contains("somente para leitura", notificador.UltimoStatus);
        Assert.Equal("a\r\nb\nc\r\n", File.ReadAllText(CaminhoNoDisco));
    }

    [Fact]
    public async Task AberturaDescartadaQuandoORepositorioEstaFechando()
    {
        ambiente.Fechando = true;

        Assert.False(await editor.AbrirAsync(Caminho));
        Assert.Null(superficie.IdCarregado);
        Assert.Null(editor.Documento);
    }

    [Fact]
    public async Task TrocarDeArquivoComAlteracoesPergunta()
    {
        File.WriteAllText(Path.Combine(raiz, "src", "Outro.java"), "class Outro {}\r\n");
        await AbrirAsync();
        Digitar("alterado", 2);
        dialogos.Escolhas.Enqueue(null);

        Assert.False(await editor.AbrirAsync("src/Outro.java"));
        Assert.Equal("App.java", editor.Documento!.Nome);

        dialogos.Escolhas.Enqueue(1);
        Assert.True(await editor.AbrirAsync("src/Outro.java"));
        Assert.Equal("Outro.java", editor.Documento!.Nome);
    }

    [Fact]
    public async Task EscolherOMesmoArquivoNaoORecarrega()
    {
        await AbrirAsync();
        var carregado = superficie.IdCarregado;
        Digitar("alterado", 2);

        Assert.True(await editor.AbrirAsync(Caminho));

        Assert.Equal(carregado, superficie.IdCarregado);
        Assert.Empty(dialogos.Perguntas);
        Assert.True(editor.Documento!.Modificado);
    }

    [Fact]
    public async Task IgnoraEventosDeDocumentoAnterior()
    {
        File.WriteAllText(Path.Combine(raiz, "src", "Outro.java"), "class Outro {}");
        await AbrirAsync();
        var anterior = superficie.IdCarregado!;
        await editor.AbrirAsync("src/Outro.java");
        editor.RegistrarCarga(superficie.IdCarregado!, 1);

        editor.RegistrarAlteracao(anterior, 9);

        Assert.False(editor.Documento!.Modificado);
    }

    [Fact]
    public async Task BuscarArquivoAbreOEscolhido()
    {
        dialogos.ArquivoEscolhido = Caminho;

        var abriu = await editor.BuscarArquivoAsync();

        Assert.True(abriu);
        Assert.Equal("App.java", editor.Documento?.Nome);
    }

    [Fact]
    public async Task BuscarArquivoCanceladoRetornaFalsoEMantemDocumentoAtual()
    {
        await AbrirAsync();
        dialogos.ArquivoEscolhido = null;

        var abriu = await editor.BuscarArquivoAsync();

        Assert.False(abriu);
        Assert.Equal("App.java", editor.Documento?.Nome);
        Assert.Contains("cancelada", notificador.UltimoStatus);
    }

    [Fact]
    public async Task NavegarDeclaracaoExigeArquivoJavaENaoMarcaComoModificado()
    {
        editor.NavegarDeclaracao("proxima", focar: true);
        Assert.Equal(EditorDeArquivoViewModel.SemArquivo, notificador.UltimoStatus);
        Assert.Empty(superficie.NavegacoesSolicitadas);

        File.WriteAllText(Path.Combine(raiz, "src", "config.yml"), "server:\r\n  port: 8080\r\n");
        var editorComYml = new EditorDeArquivoViewModel(
            new EdicaoDeArquivos(new ArquivoDeTextoNoDisco(), new CaminhosFisicosDoWindows()),
            new ArquivosDeCodigo(new GitSimulado([Caminho, "src/config.yml"]), new LeitorDeCodigoNoDisco()),
            pontosDeParada,
            _ => false,
            dialogos,
            notificador);
        superficie.AoCarregar = id => editorComYml.RegistrarCarga(id, 1);
        editorComYml.DefinirSuperficie(superficie);
        editorComYml.Conectar(repositorio, ambiente);
        Assert.True(await editorComYml.AbrirAsync("src/config.yml"));

        editorComYml.NavegarDeclaracao("proxima", focar: true);
        Assert.Contains("apenas para arquivos Java", notificador.UltimoStatus);
        Assert.Empty(superficie.NavegacoesSolicitadas);

        Assert.True(await editorComYml.AbrirAsync(Caminho));
        var idJava = superficie.IdCarregado!;
        editorComYml.NavegarDeclaracao("proxima", focar: true);
        Assert.Equal([("proxima", true)], superficie.NavegacoesSolicitadas);

        editorComYml.RegistrarNavegacaoDeDeclaracao(new ResultadoDeNavegacaoDeDeclaracao(
            "documento-antigo",
            1,
            1,
            1,
            "encontrada",
            "Método",
            "obsoleto",
            99));
        Assert.DoesNotContain("obsoleto", notificador.UltimoStatus);

        editorComYml.RegistrarNavegacaoDeDeclaracao(new ResultadoDeNavegacaoDeDeclaracao(
            idJava,
            1,
            1,
            2,
            "encontrada",
            "Método",
            "calcularTotal",
            48));
        Assert.Equal("Método calcularTotal, linha 48.", notificador.UltimoStatus);
        Assert.False(editorComYml.Documento!.Modificado);
    }

    [Fact]
    public void RegistrarNavegacaoSemArquivoAbertoAnunciaSemArquivo()
    {
        editor.RegistrarNavegacaoDeDeclaracao(new ResultadoDeNavegacaoDeDeclaracao(
            "sem-arquivo",
            1,
            1,
            1,
            "indisponivel",
            null,
            null,
            null));

        Assert.Equal(EditorDeArquivoViewModel.SemArquivo, notificador.UltimoStatus);
    }

    [Fact]
    public async Task FecharArquivoSemAlteracoesEsvaziaOEditor()
    {
        await AbrirAsync();

        await editor.FecharArquivoAsync();

        Assert.Null(editor.Documento);
        Assert.Equal(EditorDeArquivoViewModel.SemArquivo, superficie.MensagemSemArquivo);
        Assert.StartsWith("App.java fechado.", notificador.UltimoStatus);
        Assert.Empty(dialogos.Perguntas);
    }

    [Fact]
    public async Task FecharArquivoComAlteracoesCanceladoMantemOTexto()
    {
        await AbrirAsync();
        Digitar("class App { int x; }\r\n", 2);
        dialogos.Escolhas.Enqueue(null);

        await editor.FecharArquivoAsync();

        Assert.Equal("App.java", editor.Documento?.Nome);
        Assert.False(superficie.EdicaoBloqueada);
        Assert.Equal("class App {}\r\n", File.ReadAllText(CaminhoNoDisco));
    }

    [Fact]
    public async Task FecharArquivoComAlteracoesDescartadasEsvaziaSemGravar()
    {
        await AbrirAsync();
        Digitar("class App { int x; }\r\n", 2);
        dialogos.Escolhas.Enqueue(1);

        await editor.FecharArquivoAsync();

        Assert.Null(editor.Documento);
        Assert.Equal("class App {}\r\n", File.ReadAllText(CaminhoNoDisco));
    }

    [Fact]
    public async Task AberturaPelaDepuracaoNaoAnunciaNemPedeFoco()
    {
        var focos = 0;
        editor.FocoNoEditorSolicitado += (_, _) => focos++;

        var resultado = await editor.AbrirParaDepuracaoAsync(Caminho, () => true);

        Assert.True(resultado.Sucesso);
        Assert.Equal("App.java", editor.Documento?.Nome);
        Assert.Empty(anunciador.Anuncios);
        Assert.Equal(0, focos);
    }

    [Fact]
    public async Task AberturaPelaDepuracaoDeArquivoInexistenteDevolveAFalha()
    {
        var resultado = await editor.AbrirParaDepuracaoAsync("src/Nao.java", () => true);

        Assert.False(resultado.Sucesso);
        Assert.Null(editor.Documento);
        Assert.Empty(anunciador.Anuncios);
    }

    [Fact]
    public async Task PausaVencidaNaoSubstituiODocumento()
    {
        File.WriteAllText(Path.Combine(raiz, "src", "Outro.java"), "class Outro {}\r\n");
        await AbrirAsync();

        var resultado = await editor.AbrirParaDepuracaoAsync("src/Outro.java", () => false);

        Assert.False(resultado.Sucesso);
        Assert.Equal("App.java", editor.Documento?.Nome);
    }

    [Fact]
    public async Task PausaComDocumentoAlteradoNaoPerguntaNemSubstitui()
    {
        File.WriteAllText(Path.Combine(raiz, "src", "Outro.java"), "class Outro {}\r\n");
        await AbrirAsync();
        superficie.Texto = "alterado depois do teste inicial";
        superficie.Versao = 5;

        var resultado = await editor.AbrirParaDepuracaoAsync("src/Outro.java", () => true);

        Assert.False(resultado.Sucesso);
        Assert.Contains("alterações não salvas", resultado.Mensagem);
        Assert.Equal("App.java", editor.Documento?.Nome);
        Assert.Empty(dialogos.Perguntas);
        Assert.False(superficie.EdicaoBloqueada);
    }

    [Fact]
    public async Task PausaNoMesmoArquivoSemMudancaNaoRecarrega()
    {
        await AbrirAsync();
        var idAnterior = superficie.IdCarregado;

        var resultado = await editor.AbrirParaDepuracaoAsync(Caminho, () => true);

        Assert.True(resultado.Sucesso);
        Assert.Equal(idAnterior, superficie.IdCarregado);
    }

    [Fact]
    public async Task PausaNoMesmoArquivoAlteradoForaRecarregaDoDisco()
    {
        await AbrirAsync();
        var idAnterior = superficie.IdCarregado;
        File.WriteAllText(CaminhoNoDisco, "class App { int externo; }\r\n");

        var resultado = await editor.AbrirParaDepuracaoAsync(Caminho, () => true);

        Assert.True(resultado.Sucesso);
        Assert.NotEqual(idAnterior, superficie.IdCarregado);
        Assert.Equal("class App { int externo; }\r\n", superficie.Texto);
    }

    [Fact]
    public async Task BuscaDescartadaQuandoORepositorioMudaDuranteAEscolha()
    {
        dialogos.ArquivoEscolhido = Caminho;
        dialogos.AoEscolherArquivo = () => editor.Conectar(repositorio, new AmbienteDoRepositorio(repositorio.Id));

        await editor.BuscarArquivoAsync();

        Assert.Null(editor.Documento);
        Assert.Contains("descartada", notificador.UltimoStatus);
    }

    [Fact]
    public async Task TextoSalvoSoNaVersaoSalvaDoDocumentoAtivo()
    {
        await AbrirAsync();
        var id = superficie.IdCarregado;

        Assert.True(editor.TextoSalvoNaVersao(id, 1));
        Assert.False(editor.TextoSalvoNaVersao(id, 2));
        Assert.False(editor.TextoSalvoNaVersao("outro", 1));
        Assert.False(editor.TextoSalvoNaVersao(id, null));
    }

    [Fact]
    public async Task TotalDeLinhasRegistraAVersaoRecebida()
    {
        await AbrirAsync();
        superficie.Versao = 3;

        await editor.TotalDeLinhasAsync();

        Assert.True(editor.Documento!.Modificado);
    }

    [Fact]
    public async Task FecharArquivoDuranteOFechamentoDoRepositorioNaoPerguntaNemLibera()
    {
        await AbrirAsync();
        Digitar("alterado", 2);
        superficie.BloquearEdicao(true);
        ambiente.Fechando = true;

        await editor.FecharArquivoAsync();

        Assert.Empty(dialogos.Perguntas);
        Assert.True(superficie.EdicaoBloqueada);
        Assert.Equal("App.java", editor.Documento?.Nome);
    }

    [Fact]
    public async Task CtrlF4DescartaAAberturaEmAndamento()
    {
        File.WriteAllText(Path.Combine(raiz, "src", "Outro.java"), "class Outro {}");
        var abertura = editor.AbrirAsync("src/Outro.java");
        await editor.FecharArquivoAsync();

        Assert.False(await abertura);
        Assert.Null(editor.Documento);
        Assert.Contains("descartada", string.Join(" ", anunciador.Anuncios));
    }

    [Fact]
    public async Task VersaoSalvaAtualSemAlteracoesTemVersaoSoComCargaConfirmada()
    {
        superficie.AoCarregar = null;
        Assert.True(await editor.AbrirAsync(Caminho));
        Assert.Equal((superficie.IdCarregado!, (int?)null), editor.VersaoSalvaAtual());
        editor.RegistrarCarga(superficie.IdCarregado!, 1);
        Assert.Equal((superficie.IdCarregado!, (int?)1), editor.VersaoSalvaAtual());

        Digitar("alterado", 2);

        Assert.Null(editor.VersaoSalvaAtual());
    }

    [Fact]
    public async Task CtrlF4DuranteAConferenciaDoArquivoAtualDescartaAAbertura()
    {
        File.WriteAllText(Path.Combine(raiz, "src", "Outro.java"), "class Outro {}");
        await AbrirAsync();
        var conferencia = new TaskCompletionSource<TextoDoEditor?>();
        superficie.RespostaPendente = conferencia;

        var abertura = editor.AbrirAsync("src/Outro.java");
        for (var tentativa = 0; tentativa < 500 && !superficie.EdicaoBloqueada; tentativa++)
        {
            await Task.Delay(10);
        }

        Assert.True(superficie.EdicaoBloqueada);
        await editor.FecharArquivoAsync();
        conferencia.SetResult(new TextoDoEditor(superficie.IdCarregado!, "alterado", 2));

        Assert.False(await abertura);
        Assert.Equal("App.java", editor.Documento?.Nome);
        Assert.Empty(dialogos.Perguntas);
        Assert.False(superficie.EdicaoBloqueada);
    }

    [Fact]
    public async Task TotalDeLinhasVemDoTextoAtualDoEditor()
    {
        await AbrirAsync();
        Digitar("a\r\nb\r\nc", 2);

        Assert.Equal(3, await editor.TotalDeLinhasAsync());
    }

    [Fact]
    public async Task ReconectarDepoisDeDesconectarPermiteAbrirDeNovo()
    {
        await AbrirAsync();
        editor.Desconectar();
        Assert.Null(editor.Documento);

        editor.Conectar(repositorio, ambiente);

        Assert.True(await editor.AbrirAsync(Caminho));
    }

    [Fact]
    public void PainelDeCodigoEDialogoDeEscolhaSaoCriadosComDescricoesAcessiveis()
    {
        Exception? falha = null;
        var thread = new Thread(() =>
        {
            try
            {
                var painel = new AuxiliarDesenvolvimento.App.Views.PainelDeCodigo();
                var navegador = (System.Windows.DependencyObject)((System.Windows.FrameworkElement)painel.FindName("Painel")).FindName("NavegadorEditor");
                Assert.Equal("Código, nenhum arquivo aberto", System.Windows.Automation.AutomationProperties.GetName(navegador));
                Assert.Null(painel.ObterTextoAsync().Result);
                painel.Carregar("arquivo-1", "x", "java", somenteLeitura: false, "Editor de código: App.java");
                Assert.Equal("Editor de código: App.java", System.Windows.Automation.AutomationProperties.GetName(navegador));
                var ajuda = System.Windows.Automation.AutomationProperties.GetHelpText(navegador);
                Assert.Contains("F9", ajuda);
                Assert.Contains("Ctrl+O", ajuda);
                Assert.Contains("Alt+Seta para cima", ajuda);
                Assert.Contains("Alt+Seta para baixo", ajuda);
                Assert.DoesNotContain("Ctrl+P", ajuda);

                var botaoPesquisar = Assert.IsType<System.Windows.Controls.Button>(painel.FindName("BotaoPesquisarArquivos"));
                Assert.Equal("Pesquisar arquivos", System.Windows.Automation.AutomationProperties.GetName(botaoPesquisar));
                Assert.Contains("Ctrl+O", System.Windows.Automation.AutomationProperties.GetHelpText(botaoPesquisar));

                var botaoAnterior = Assert.IsType<System.Windows.Controls.Button>(painel.FindName("BotaoDeclaracaoAnterior"));
                Assert.Equal("Declaração anterior", System.Windows.Automation.AutomationProperties.GetName(botaoAnterior));
                Assert.Contains("Alt+Seta para cima", System.Windows.Automation.AutomationProperties.GetHelpText(botaoAnterior));

                var botaoProxima = Assert.IsType<System.Windows.Controls.Button>(painel.FindName("BotaoProximaDeclaracao"));
                Assert.Equal("Próxima declaração", System.Windows.Automation.AutomationProperties.GetName(botaoProxima));
                Assert.Contains("Alt+Seta para baixo", System.Windows.Automation.AutomationProperties.GetHelpText(botaoProxima));

                var escolha = new DialogoDeEscolha("Alterações não salvas", "App.java tem alterações.", ["_Salvar", "_Descartar alterações"]);
                var botoes = ((System.Windows.Controls.Panel)escolha.FindName("Opcoes")).Children.OfType<System.Windows.Controls.Button>().ToList();
                Assert.Equal(3, botoes.Count);
                Assert.True(botoes[0].IsDefault);
                Assert.Equal([false, false, true], botoes.Select(botao => botao.IsCancel));
                Assert.Equal("_Cancelar", botoes[2].Content);
                Assert.Equal("Alterações não salvas", System.Windows.Automation.AutomationProperties.GetName((System.Windows.DependencyObject)escolha.FindName("CampoMensagem")));
            }
            catch (Exception excecao)
            {
                falha = excecao;
            }
            finally
            {
                System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        })
        {
            IsBackground = true,
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        Assert.True(thread.Join(TimeSpan.FromSeconds(30)));
        Assert.Null(falha);
    }

    private sealed class SuperficieSimulada : ISuperficieDoEditor
    {
        public string? IdCarregado { get; private set; }

        public string Texto { get; set; } = string.Empty;

        public int Versao { get; set; } = 1;

        public string? Linguagem { get; private set; }

        public bool SomenteLeitura { get; private set; }

        public string? Rotulo { get; private set; }

        public bool Responde { get; set; } = true;

        public (string?, int)? UltimoSalvo { get; private set; }

        public List<(string Direcao, bool Focar)> NavegacoesSolicitadas { get; } = [];

        public Action<string>? AoCarregar { get; set; }

        public string? MensagemSemArquivo { get; private set; }

        public void Esvaziar(string mensagem) => MensagemSemArquivo = mensagem;

        public void Carregar(string idDocumento, string texto, string linguagem, bool somenteLeitura, string rotulo)
        {
            IdCarregado = idDocumento;
            Texto = texto;
            Versao = 1;
            Linguagem = linguagem;
            SomenteLeitura = somenteLeitura;
            Rotulo = rotulo;
            BloqueadaAoCarregar = EdicaoBloqueada;
            EdicaoBloqueada = false;
            AoCarregar?.Invoke(idDocumento);
        }

        public TaskCompletionSource<TextoDoEditor?>? RespostaPendente { get; set; }

        public Task<TextoDoEditor?> ObterTextoAsync() => RespostaPendente?.Task ??
            Task.FromResult(Responde && IdCarregado is { } id ? new TextoDoEditor(id, Texto, Versao) : null);

        public Action? AoMarcarSalvo { get; set; }

        public bool EdicaoBloqueada { get; private set; }

        public bool BloqueadaAoCarregar { get; private set; }

        public void BloquearEdicao(bool bloqueada) => EdicaoBloqueada = bloqueada;

        public void MarcarSalvo(string idDocumento, int versao)
        {
            UltimoSalvo = (idDocumento, versao);
            AoMarcarSalvo?.Invoke();
        }

        public void NavegarDeclaracao(string direcao, bool focar) =>
            NavegacoesSolicitadas.Add((direcao, focar));
    }

    private sealed class DialogosSimulados : IDialogos
    {
        public Queue<int?> Escolhas { get; } = new();

        public Queue<bool> Confirmacoes { get; } = new();

        public List<string> Perguntas { get; } = [];

        public string? ArquivoEscolhido { get; set; }

        public Func<bool>? EdicaoBloqueadaAoPerguntar { get; set; }

        public List<bool> BloqueiosAoPerguntar { get; } = [];

        public string? PedirTexto(string titulo, string explicacao, string rotulo, string inicial, Func<string, string?> validar) => throw new NotSupportedException();

        public int? Escolher(string titulo, string mensagem, IReadOnlyList<string> opcoes)
        {
            Perguntas.Add(titulo);
            if (EdicaoBloqueadaAoPerguntar is { } bloqueada)
            {
                BloqueiosAoPerguntar.Add(bloqueada());
            }

            return Escolhas.Dequeue();
        }

        public Action? AoConfirmar { get; set; }

        public bool Confirmar(string titulo, string mensagem)
        {
            AoConfirmar?.Invoke();
            return Confirmacoes.Dequeue();
        }

        public Action? AoEscolherArquivo { get; set; }

        public string? EscolherArquivo(string nomeDoRepositorio, IReadOnlyList<string> arquivos)
        {
            AoEscolherArquivo?.Invoke();
            return ArquivoEscolhido;
        }

        public string? ClonarRepositorio() => throw new NotSupportedException();

        public string? EscolherPasta(string titulo) => throw new NotSupportedException();

        public string? EscolherScript(string titulo) => throw new NotSupportedException();

        public EscolhaDoCadastro? ConfirmarCadastro(PropostaDeCadastro proposta, Func<string, string?, Resultado<string>> calcularDestino) => throw new NotSupportedException();

        public EscolhaDeContextPath? ConfigurarContextPath(string nomeDoRepositorio, string? caminhoAtual, Func<string?, Resultado<string>> avaliar) => throw new NotSupportedException();

        public ClasseDeTeste? EscolherClasseDeTeste(string nomeDoRepositorio, IReadOnlyList<ClasseDeTeste> classes) => throw new NotSupportedException();

        public int? EscolherLinha(int totalDeLinhas, int linhaAtual) => throw new NotSupportedException();

        public IReadOnlyList<AuxiliarDesenvolvimento.Aplicacao.Aplicacoes.VariavelDeAmbiente>? EditarVariaveisDeAmbiente(
            string nomeDoRepositorio, IReadOnlyList<AuxiliarDesenvolvimento.Aplicacao.Aplicacoes.VariavelDeAmbiente> atuais) =>
            throw new NotSupportedException();

        public void MostrarLog(Execucao execucao) => throw new NotSupportedException();

        public void MostrarDiferencas(string titulo, AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao.DiferencaLegivel diferenca) => throw new NotSupportedException();
    }

    private sealed class AnunciadorSimulado : IAnunciador
    {
        public List<string> Anuncios { get; } = [];

        public void Anunciar(string mensagem) => Anuncios.Add(mensagem);
    }

    private sealed class GitSimulado(IReadOnlyList<string> arquivos) : IGitRepositoryInfo
    {
        public Task<InformacoesDoGit?> ObterAsync(string pasta, CancellationToken cancelamento = default) => Task.FromResult<InformacoesDoGit?>(null);

        public Task<IReadOnlyList<string>> ListarArquivosAsync(string raiz, CancellationToken cancelamento = default) => Task.FromResult(arquivos);
    }
}
