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
        editor = new EditorDeArquivoViewModel(
            new EdicaoDeArquivos(new ArquivoDeTextoNoDisco(), new CaminhosFisicosDoWindows()),
            new ArquivosDeCodigo(new GitSimulado([Caminho]), new LeitorDeCodigoNoDisco()),
            pontosDeParada,
            _ => depuracaoAtiva,
            dialogos,
            anunciador);
        editor.Conectar(superficie, repositorio, ambiente);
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
        Assert.Contains("App.java", editor.Titulo);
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
        Assert.Contains("App.java", editor.UltimoStatus);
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
        Assert.Contains("Nada foi gravado", editor.UltimoStatus);
        Assert.True(editor.Documento!.Modificado);
    }

    [Fact]
    public async Task CancelarAoFecharMantemAsAlteracoes()
    {
        await AbrirAsync();
        Digitar("alterado", 2);
        dialogos.Escolhas.Enqueue(2);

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
        dialogos.Escolhas.Enqueue(2);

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
        dialogos.Escolhas.Enqueue(2);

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
        dialogos.Escolhas.Enqueue(2);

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
        dialogos.Escolhas.Enqueue(2);

        Assert.False(await editor.FecharAsync());
        Assert.Equal(2, dialogos.Perguntas.Count);
        Assert.Equal("class App { int z; }\r\n", File.ReadAllText(CaminhoNoDisco));
    }

    [Fact]
    public async Task FecharPerguntaQuandoOEditorNaoConfirmaOTexto()
    {
        await AbrirAsync();
        superficie.Responde = false;
        dialogos.Escolhas.Enqueue(2);

        Assert.False(await editor.FecharAsync());
        Assert.Single(dialogos.Perguntas);
    }

    [Fact]
    public async Task TrocaDeArquivoLeOProximoAntesDeConferirAsAlteracoes()
    {
        File.WriteAllText(Path.Combine(raiz, "src", "Outro.java"), "class Outro {}\r\n");
        await AbrirAsync();
        dialogos.Escolhas.Enqueue(2);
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
        Assert.Contains("breakpoints", editor.UltimoStatus);

        Digitar("class App { int b; }\r\n", 3);
        await editor.SalvarAsync();
        Assert.DoesNotContain("breakpoints", editor.UltimoStatus);
    }

    [Fact]
    public async Task AvisaSobreDepuracaoAtivaMesmoSemBreakpoints()
    {
        depuracaoAtiva = true;
        await AbrirAsync();
        Digitar("class App { int a; }\r\n", 2);

        await editor.SalvarAsync();

        Assert.Contains("depuração", editor.UltimoStatus);
    }

    [Fact]
    public async Task ArquivoComQuebrasMistasAbreSomenteLeituraESalvarERecusado()
    {
        File.WriteAllText(CaminhoNoDisco, "a\r\nb\nc\r\n");
        await AbrirAsync();

        Assert.True(superficie.SomenteLeitura);
        await editor.SalvarAsync();

        Assert.Contains("somente para leitura", editor.UltimoStatus);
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
        dialogos.Escolhas.Enqueue(2);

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

        await editor.BuscarArquivoAsync();

        Assert.Equal("App.java", editor.Documento?.Nome);
    }

    [Fact]
    public void JanelaEDialogoDeEscolhaSaoCriadosComDescricoesAcessiveis()
    {
        Exception? falha = null;
        var thread = new Thread(() =>
        {
            try
            {
                var janela = new JanelaDoEditorDeArquivos(editor, dialogos);
                var quadro = new System.Windows.Threading.DispatcherFrame();
                System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () => quadro.Continue = false);
                System.Windows.Threading.Dispatcher.PushFrame(quadro);
                Assert.Equal("Editor do FADDA: servico", janela.Title);
                Assert.Null(janela.ObterTextoAsync().Result);
                janela.Carregar("arquivo-1", "x", "java", somenteLeitura: false, "Editor de código: App.java");
                Assert.Equal("Editor de código: App.java", System.Windows.Automation.AutomationProperties.GetName((System.Windows.DependencyObject)((System.Windows.FrameworkElement)janela.FindName("Painel")).FindName("NavegadorEditor")));

                var escolha = new DialogoDeEscolha("Alterações não salvas", "App.java tem alterações.", ["_Salvar", "_Descartar alterações", "_Cancelar"]);
                var botoes = ((System.Windows.Controls.Panel)escolha.FindName("Opcoes")).Children.OfType<System.Windows.Controls.Button>().ToList();
                Assert.Equal(3, botoes.Count);
                Assert.True(botoes[0].IsDefault);
                Assert.True(botoes[2].IsCancel);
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

        public Action<string>? AoCarregar { get; set; }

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

        public Task<TextoDoEditor?> ObterTextoAsync() =>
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
    }

    private sealed class DialogosSimulados : IDialogos
    {
        public Queue<int?> Escolhas { get; } = new();

        public Queue<bool> Confirmacoes { get; } = new();

        public List<string> Perguntas { get; } = [];

        public string? ArquivoEscolhido { get; set; }

        public Func<bool>? EdicaoBloqueadaAoPerguntar { get; set; }

        public List<bool> BloqueiosAoPerguntar { get; } = [];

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

        public string? EscolherArquivo(string nomeDoRepositorio, IReadOnlyList<string> arquivos) => ArquivoEscolhido;

        public string? EscolherPasta(string titulo) => throw new NotSupportedException();

        public string? EscolherScript(string titulo) => throw new NotSupportedException();

        public EscolhaDoCadastro? ConfirmarCadastro(PropostaDeCadastro proposta, Func<string, string?, Resultado<string>> calcularDestino) => throw new NotSupportedException();

        public EscolhaDeContextPath? ConfigurarContextPath(string nomeDoRepositorio, string? caminhoAtual, Func<string?, Resultado<string>> avaliar) => throw new NotSupportedException();

        public ClasseDeTeste? EscolherClasseDeTeste(string nomeDoRepositorio, IReadOnlyList<ClasseDeTeste> classes) => throw new NotSupportedException();

        public int? EscolherLinha(int totalDeLinhas, int linhaAtual) => throw new NotSupportedException();

        public void MostrarLog(Execucao execucao) => throw new NotSupportedException();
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
