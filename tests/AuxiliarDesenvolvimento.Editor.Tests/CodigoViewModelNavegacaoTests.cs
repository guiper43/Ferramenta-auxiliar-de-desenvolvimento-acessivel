using System.IO;
using System.Text;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Builds;
using AuxiliarDesenvolvimento.Aplicacao.Codigo;
using AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;
using AuxiliarDesenvolvimento.Aplicacao.Depuracao;
using AuxiliarDesenvolvimento.Aplicacao.Execucoes;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.App.Editor;
using AuxiliarDesenvolvimento.App.Servicos;
using AuxiliarDesenvolvimento.App.ViewModels;
using AuxiliarDesenvolvimento.App.Views;
using AuxiliarDesenvolvimento.Infraestrutura.Arquivos;

namespace AuxiliarDesenvolvimento.Editor.Tests;

public sealed class CodigoViewModelNavegacaoTests : IDisposable
{
    private const string ArquivoA = "src/main/java/br/exemplo/App.java";
    private const string ArquivoB = "src/main/java/br/exemplo/PedidoService.java";
    private readonly string raiz = Path.Combine(Path.GetTempPath(), "auxiliar-codigo-vm-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly SuperficieSimulada superficie = new();
    private readonly DialogosSimulados dialogos = new();
    private readonly Notificador notificador = new(new AnunciadorSimulado());
    private readonly Repositorio repositorio;
    private readonly AmbienteDoRepositorio ambiente;
    private readonly CodigoViewModel codigo;

    public CodigoViewModelNavegacaoTests()
    {
        var pastaPacote = Path.Combine(raiz, "src", "main", "java", "br", "exemplo");
        Directory.CreateDirectory(pastaPacote);
        File.WriteAllText(Path.Combine(pastaPacote, "App.java"), "class App {}\r\n", new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(pastaPacote, "PedidoService.java"), "class PedidoService { void calcular() {} }\r\n", new UTF8Encoding(false));

        repositorio = new Repositorio(Guid.NewGuid(), "servico", raiz, null, ConfiguracaoDeDebug.Padrao);
        ambiente = new AmbienteDoRepositorio(repositorio.Id);

        var git = new GitSimulado([ArquivoA, ArquivoB]);
        var caminhosFisicos = new CaminhosFisicosDoWindows();
        var store = new StoreEmMemoria([repositorio]);
        var cadastro = new CadastroDeRepositorios(store, git, new PublicacaoDoContextPath(raiz));
        cadastro.CarregarAsync().GetAwaiter().GetResult();

        var arquivos = new ArquivosDeCodigo(git, new LeitorDeCodigoNoDisco());
        var pontos = new PontosDeParada();
        var sessao = new SessaoDeDepuracao(new FabricaDepuradorNula(), pontos, arquivos);
        var editor = new EditorDeArquivoViewModel(
            new EdicaoDeArquivos(new ArquivoDeTextoNoDisco(), caminhosFisicos),
            arquivos,
            pontos,
            _ => false,
            dialogos,
            notificador);
        editor.DefinirSuperficie(superficie);
        superficie.AoCarregar = id => editor.RegistrarCarga(id, 1);

        codigo = new CodigoViewModel(arquivos, pontos, sessao, cadastro, dialogos, notificador, editor);
        codigo.Exibir(ambiente);
    }

    public void Dispose() => Directory.Delete(raiz, recursive: true);

    [Fact]
    public async Task PesquisarArquivoSincronizaSelecaoDaArvoreEPreservaSelecaoAoFecharComCtrlF4()
    {
        Assert.True(await codigo.CarregarArvoreAsync(() => true));
        var nos = codigo.Arvore.SelectMany(no => no.ComDescendentes()).ToList();
        var noA = nos.Single(no => !no.EhPasta && no.CaminhoRelativo == ArquivoA);
        var noB = nos.Single(no => !no.EhPasta && no.CaminhoRelativo == ArquivoB);

        await codigo.AbrirDaArvoreAsync(noA);
        Assert.True(noA.EstaSelecionado);
        Assert.False(noB.EstaSelecionado);

        dialogos.ArquivoEscolhido = ArquivoB;
        Assert.True(await codigo.PesquisarArquivoAsync());
        Assert.False(noA.EstaSelecionado);
        Assert.True(noB.EstaSelecionado);

        await codigo.FecharArquivoCommand.ExecuteAsync(null);
        Assert.Null(codigo.Editor.Documento);
        Assert.True(noB.EstaSelecionado);
    }

    [Fact]
    public async Task CancelarTrocaPelaArvoreComPendenciasRestauraSelecaoParaArquivoExibido()
    {
        Assert.True(await codigo.CarregarArvoreAsync(() => true));
        var nos = codigo.Arvore.SelectMany(no => no.ComDescendentes()).ToList();
        var noA = nos.Single(no => !no.EhPasta && no.CaminhoRelativo == ArquivoA);
        var noB = nos.Single(no => !no.EhPasta && no.CaminhoRelativo == ArquivoB);

        await codigo.AbrirDaArvoreAsync(noA);
        superficie.Texto = "class App { int x; }\r\n";
        superficie.Versao = 2;
        codigo.Editor.RegistrarAlteracao(superficie.IdCarregado!, 2);

        noA.EstaSelecionado = false;
        noB.EstaSelecionado = true;
        dialogos.Escolhas.Enqueue(null);

        await codigo.AbrirDaArvoreAsync(noB);

        Assert.Equal("App.java", codigo.Editor.Documento?.Nome);
        Assert.True(noA.EstaSelecionado);
        Assert.False(noB.EstaSelecionado);
    }

    [Fact]
    public async Task ComandosDeDeclaracaoEncaminhamDirecaoComFocoQuandoArquivoJavaEstaAberto()
    {
        dialogos.ArquivoEscolhido = ArquivoB;
        Assert.True(await codigo.PesquisarArquivoAsync());

        codigo.ProximaDeclaracaoCommand.Execute(null);
        codigo.DeclaracaoAnteriorCommand.Execute(null);

        Assert.Equal([("proxima", true), ("anterior", true)], superficie.Navegacoes);
    }

    private sealed class StoreEmMemoria(IReadOnlyList<Repositorio> iniciais) : IRepositorioStore
    {
        private IReadOnlyList<Repositorio> dados = iniciais;

        public Task<CadastroCarregado> CarregarAsync(CancellationToken cancelamento = default) =>
            Task.FromResult(new CadastroCarregado(dados, false));

        public Task SalvarAsync(IReadOnlyList<Repositorio> repositorios, CancellationToken cancelamento = default)
        {
            dados = repositorios;
            return Task.CompletedTask;
        }
    }

    private sealed class FabricaDepuradorNula : IFabricaDeDepurador
    {
        public IJavaDebugger Criar() => throw new NotSupportedException();
    }

    private sealed class SuperficieSimulada : ISuperficieDoEditor
    {
        public string? IdCarregado { get; private set; }

        public string Texto { get; set; } = string.Empty;

        public int Versao { get; set; } = 1;

        public List<(string Direcao, bool Focar)> Navegacoes { get; } = [];

        public Action<string>? AoCarregar { get; set; }

        public void Carregar(string idDocumento, string texto, string linguagem, bool somenteLeitura, string rotulo)
        {
            IdCarregado = idDocumento;
            Texto = texto;
            Versao = 1;
            AoCarregar?.Invoke(idDocumento);
        }

        public void Esvaziar(string mensagem)
        {
        }

        public Task<TextoDoEditor?> ObterTextoAsync() =>
            Task.FromResult(IdCarregado is { } id ? new TextoDoEditor(id, Texto, Versao) : null);

        public void MarcarSalvo(string idDocumento, int versao)
        {
        }

        public void BloquearEdicao(bool bloqueada)
        {
        }

        public void NavegarDeclaracao(string direcao, bool focar) => Navegacoes.Add((direcao, focar));
    }

    private sealed class DialogosSimulados : IDialogos
    {
        public Queue<int?> Escolhas { get; } = new();

        public string? ArquivoEscolhido { get; set; }

        public string? EscolherArquivo(string nomeDoRepositorio, IReadOnlyList<string> arquivos) => ArquivoEscolhido;

        public int? Escolher(string titulo, string mensagem, IReadOnlyList<string> opcoes) => Escolhas.Dequeue();

        public string? PedirTexto(string titulo, string explicacao, string rotulo, string inicial, Func<string, string?> validar) => throw new NotSupportedException();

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

        public bool Confirmar(string titulo, string mensagem) => throw new NotSupportedException();

        public void MostrarLog(Execucao execucao) => throw new NotSupportedException();

        public void MostrarDiferencas(string titulo, AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao.DiferencaLegivel diferenca) => throw new NotSupportedException();
    }

    private sealed class AnunciadorSimulado : IAnunciador
    {
        public void Anunciar(string mensagem)
        {
        }
    }

    private sealed class GitSimulado(IReadOnlyList<string> arquivos) : IGitRepositoryInfo
    {
        public Task<InformacoesDoGit?> ObterAsync(string pasta, CancellationToken cancelamento = default) => Task.FromResult<InformacoesDoGit?>(null);

        public Task<IReadOnlyList<string>> ListarArquivosAsync(string raiz, CancellationToken cancelamento = default) => Task.FromResult(arquivos);
    }
}
