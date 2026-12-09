using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using AuxiliarDesenvolvimento.Aplicacao.Builds;
using AuxiliarDesenvolvimento.App.Editor;
using AuxiliarDesenvolvimento.App.Servicos;
using AuxiliarDesenvolvimento.App.ViewModels;

namespace AuxiliarDesenvolvimento.App.Views;

public partial class PainelDeCodigo : UserControl, ISuperficieDoEditor, IDestinoDeAnuncio
{
    private const string AjudaDoEditor = "Alt+1 vai à árvore de arquivos. Ctrl+O pesquisa e abre arquivo. Alt+Seta para cima vai à declaração anterior e Alt+Seta para baixo vai à próxima declaração em arquivos Java, incluindo classes, interfaces, enums, records, construtores e métodos. Ctrl+F12 abre a estrutura pesquisável do arquivo Java. Ctrl+S salva. Ctrl+F4 fecha o arquivo. Ctrl+Espaço mostra sugestões; Tab aceita a sugestão. Ctrl+M alterna Tab entre mover o foco e indentar. Ctrl+F busca. Ctrl+H substitui. Ctrl+G vai para linha. Ctrl+L informa linha, coluna, breakpoint, estado e contexto Java. F9 marca ou remove breakpoint. Ctrl+Shift+W fecha o repositório.";
    private const string NomeSemArquivo = "Código, nenhum arquivo aberto";
    private static readonly TimeSpan PrazoDoTexto = TimeSpan.FromSeconds(10);
    private CodigoViewModel? viewModel;
    private PedidoDeFoco? pedidoDaArvore;
    private bool editorJaPronto;
    private bool focoAposAbertura;
    private bool focoDaPosicaoVigente;
    private DialogoDeEstruturaJava? dialogoEstrutura;
    private bool escolhendoLinha;
    private bool pesquisandoLocalmente;
    private readonly HashSet<string> anunciosDeSugestaoPendentes = new(StringComparer.Ordinal);

    public PainelDeCodigo()
    {
        InitializeComponent();
        ArvoreDeArquivos.ItemContainerGenerator.StatusChanged += AoGerarItensDaArvore;
        Painel.DefinirDescricaoAcessivel(NomeSemArquivo, AjudaDoEditor);
        ConectarPainel();
        Loaded += async (_, _) => await Painel.InicializarAsync();
    }

    public event EventHandler<string>? AtalhoGlobalAcionado;

    public event EventHandler? FocoNoEditorSolicitado;

    public event EventHandler? PesquisaDeArquivoSolicitada;

    public bool EditorComFoco => Painel.EditorComFoco || Painel.IsKeyboardFocusWithin;

    public ClasseDeTeste? ClasseDeTesteNoEditor() =>
        viewModel?.Editor.Documento is { } documento && viewModel.CaminhoNoRepositorioAtivo(documento.CaminhoRelativo) is { } caminho
            ? ClasseDeTeste.DoArquivo(caminho)
            : null;

    public async Task<ClasseDeTeste?> MetodoDeTesteNoCursorAsync(CancellationToken cancelamento)
    {
        if (viewModel?.Editor.Documento is not { } documento || ClasseDeTesteNoEditor() is not { } classe)
        {
            return null;
        }

        var estrutura = await Painel.ConsultarEstruturaAsync(string.Empty, cancelamento);
        if (!ReferenceEquals(documento, viewModel?.Editor.Documento))
        {
            return null;
        }

        return classe.NoMetodo(estrutura?.Itens?.FirstOrDefault(item => item.Id == estrutura.IdAtual));
    }

    private CodigoViewModel ViewModel => viewModel ?? throw new InvalidOperationException("O painel de código não foi conectado.");

    public void Conectar(CodigoViewModel codigo)
    {
        viewModel = codigo;
        codigo.ArvoreCarregadaSemItens += AoCarregarSemItens;
        codigo.PropertyChanged += AoAlterarCodigo;
        codigo.Editor.AberturaIniciada += (_, _) => focoAposAbertura = true;
        codigo.Editor.FocoNoEditorSolicitado += (_, _) => AoSolicitarFocoNoEditor();
        codigo.Editor.DefinirSuperficie(this);
        Painel.DefinirMarcas(codigo.LinhasComBreakpoint, codigo.LinhaPausada);
    }

    public void Carregar(string idDocumento, string texto, string linguagem, bool somenteLeitura, string rotulo)
    {
        dialogoEstrutura?.Close();
        Painel.DefinirDescricaoAcessivel(rotulo, AjudaDoEditor);
        Painel.CarregarArquivo(idDocumento, texto, linguagem, somenteLeitura, rotulo);
    }

    public void Esvaziar(string mensagem)
    {
        dialogoEstrutura?.Close();
        Painel.DefinirDescricaoAcessivel(NomeSemArquivo, AjudaDoEditor);
        Painel.CarregarArquivo("sem-arquivo", mensagem, "plaintext", somenteLeitura: true, NomeSemArquivo);
    }

    public Task<TextoDoEditor?> ObterTextoAsync() => Painel.ObterTextoAsync(PrazoDoTexto);

    public void MarcarSalvo(string idDocumento, int versao) => Painel.MarcarSalvo(idDocumento, versao);

    public void BloquearEdicao(bool bloqueada) => Painel.BloquearEdicao(bloqueada);

    public void NavegarDeclaracao(string direcao, bool focar) => Painel.NavegarDeclaracao(direcao, focar);

    public void FocarEditor() => Painel.FocarEditor();

    public bool TentarAnunciar(string mensagem) =>
        !anunciosDeSugestaoPendentes.Remove(mensagem) && Painel.TentarAnunciar(mensagem);

    public void CancelarFocoAposAbertura()
    {
        focoAposAbertura = false;
        focoDaPosicaoVigente = false;
        Painel.CancelarFocoPendente();
    }

    public void Posicionar(PosicaoNoCodigo posicao)
    {
        focoDaPosicaoVigente = true;
        if (posicao.AindaValida())
        {
            Painel.IrParaLinha(posicao.Linha, posicao.AindaValida, () => focoDaPosicaoVigente && posicao.DeveMoverFoco(), posicao.VersaoDoTexto);
        }
    }

    public void AbrirEstrutura()
    {
        if (dialogoEstrutura is not null || viewModel is null)
        {
            return;
        }
        if (viewModel.Editor.Documento is not { } documento)
        {
            viewModel.Editor.Informar(EditorDeArquivoViewModel.SemArquivo);
            return;
        }

        CancelarFocoAposAbertura();
        var ambiente = viewModel.AmbienteAtual;
        var vinculo = Painel.CargaVigente;
        var dialogo = new DialogoDeEstruturaJava(Painel.ConsultarEstruturaAsync) { Owner = Window.GetWindow(this) };
        dialogoEstrutura = dialogo;
        try
        {
            var confirmou = dialogo.ShowDialog() == true;
            if (!viewModel.AmbienteAtivo(ambiente) || !ReferenceEquals(documento, viewModel.Editor.Documento))
            {
                return;
            }
            if (confirmou && dialogo.Escolhida is { } alvo && dialogo.Resultado is { } resultado)
            {
                Painel.IrParaDeclaracao(resultado, alvo, vinculo);
            }
            else
            {
                Painel.FocarEditor(vinculo);
            }
        }
        finally
        {
            dialogoEstrutura = null;
        }
    }

    public void IrParaLinha() => _ = IrParaLinhaAsync();

    private async Task IrParaLinhaAsync()
    {
        if (escolhendoLinha)
        {
            return;
        }

        escolhendoLinha = true;
        try
        {
            await EscolherEIrParaLinhaAsync();
        }
        finally
        {
            escolhendoLinha = false;
        }
    }

    private async Task EscolherEIrParaLinhaAsync()
    {
        var documento = ViewModel.Editor.Documento;
        var totalDeLinhas = await ViewModel.Editor.TotalDeLinhasAsync();
        if (documento is not null && (totalDeLinhas is null || !ReferenceEquals(ViewModel.Editor.Documento, documento)))
        {
            ViewModel.Editor.Informar($"Não foi possível conferir o total de linhas de {documento.Nome}. Tente Ctrl+G de novo.");
            return;
        }

        if (ViewModel.EscolherLinha(totalDeLinhas ?? 1, Math.Min(Painel.LinhaAtual, totalDeLinhas ?? 1)) is { } linha)
        {
            Painel.IrParaLinha(linha);
            ViewModel.Editor.Informar($"Cursor na linha {linha}.");
        }
        else
        {
            Painel.FocarEditor();
        }
    }

    public async Task FocarArvoreAsync()
    {
        pedidoDaArvore?.Encerrar();
        pedidoDaArvore = null;
        if (!ArvoreDeArquivos.IsKeyboardFocusWithin)
        {
            var pedido = new PedidoDeFoco();
            pedidoDaArvore = pedido;
            var carregada = await ViewModel.CarregarArvoreAsync(() => !ArvoreDeArquivos.IsKeyboardFocusWithin);
            var vigente = pedido.Vigente;
            pedido.Encerrar();
            if (!carregada || !vigente || !IsVisible)
            {
                return;
            }
        }

        if (ViewModel.RevelarNaArvore() is { } alvo)
        {
            FocarNo(alvo);
        }
    }

    private void ConectarPainel()
    {
        Painel.DocumentoCarregado += (_, dados) => ViewModel.Editor.RegistrarCarga(dados.IdDocumento, dados.Versao);
        Painel.ConteudoAlterado += (_, dados) => ViewModel.Editor.RegistrarAlteracao(dados.IdDocumento, dados.Versao);
        Painel.ModoTabAlterado += (_, tabMoveFoco) => ViewModel.Editor.Informar(tabMoveFoco
            ? "Tab agora move o foco entre os controles."
            : "Tab agora insere indentação no editor. Ctrl+M volta a mover o foco.");
        Painel.SugestaoAnunciada += (_, anuncio) =>
        {
            anunciosDeSugestaoPendentes.Add(anuncio);
            ViewModel.Editor.Informar(anuncio);
        };
        Painel.NavegacaoDeDeclaracaoConcluida += (_, resultado) => ViewModel.Editor.RegistrarNavegacaoDeDeclaracao(resultado);
        Painel.AtalhoReservadoAcionado += (_, atalho) =>
        {
            var posicao = Painel.PosicaoDoUltimoAtalho;
            Dispatcher.BeginInvoke(() => TratarAtalhoDoEditor(atalho, posicao));
        };
        Painel.SaidaDeFocoSolicitada += (_, reverso) =>
        {
            CancelarFocoAposAbertura();
            if (reverso)
            {
                _ = FocarArvoreAsync();
            }
            else
            {
                Painel.MoverFocoParaFora(reverso: false);
            }
        };
        Painel.MensagemDeStatus += (_, mensagem) => AoReceberStatusDoPainel(mensagem);
    }

    private void AoReceberStatusDoPainel(string mensagem)
    {
        if (Painel.EditorPronto && !editorJaPronto)
        {
            editorJaPronto = true;
            return;
        }

        viewModel?.Editor.Informar(mensagem);
    }

    private void AoSolicitarFocoNoEditor()
    {
        if (focoAposAbertura)
        {
            focoAposAbertura = false;
            FocoNoEditorSolicitado?.Invoke(this, EventArgs.Empty);
        }
    }

    private void AoAlterarCodigo(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(CodigoViewModel.LinhasComBreakpoint) or nameof(CodigoViewModel.LinhaPausada))
        {
            Painel.DefinirMarcas(ViewModel.LinhasComBreakpoint, ViewModel.LinhaPausada);
        }
    }

    private void TratarAtalhoDoEditor(string atalho, PosicaoNoAtalho? posicao)
    {
        CancelarFocoAposAbertura();
        switch (atalho)
        {
            case "Ctrl+S":
                ExecutarSemRepetir(ViewModel.SalvarCommand);
                break;
            case "Ctrl+F12":
                AbrirEstrutura();
                break;
            case "Ctrl+G":
                IrParaLinha();
                break;
            case "Ctrl+L":
                ViewModel.AnunciarLocalizacao(posicao, Painel.TamanhoSelecao, Painel.TabMoveFoco);
                break;
            case "F9":
                _ = ViewModel.AlternarBreakpointAsync(posicao);
                break;
            case "Ctrl+F4":
                ExecutarSemRepetir(ViewModel.FecharArquivoCommand);
                break;
            default:
                AtalhoGlobalAcionado?.Invoke(this, atalho);
                break;
        }
    }

    private static void ExecutarSemRepetir(CommunityToolkit.Mvvm.Input.IAsyncRelayCommand comando)
    {
        if (!comando.IsRunning)
        {
            comando.Execute(null);
        }
    }

    private void AoClicarEmPesquisarArquivos(object sender, RoutedEventArgs e) => SolicitarPesquisaDeArquivo();

    private void AoClicarEmDeclaracaoAnterior(object sender, RoutedEventArgs e) => viewModel?.DeclaracaoAnteriorCommand.Execute(null);

    private void AoClicarEmEstrutura(object sender, RoutedEventArgs e) => AbrirEstrutura();

    private void AoClicarEmProximaDeclaracao(object sender, RoutedEventArgs e) => viewModel?.ProximaDeclaracaoCommand.Execute(null);

    private void SolicitarPesquisaDeArquivo()
    {
        CancelarFocoAposAbertura();
        if (PesquisaDeArquivoSolicitada is { } assinantes)
        {
            assinantes(this, EventArgs.Empty);
            return;
        }

        if (viewModel is not null)
        {
            _ = PesquisarArquivoLocalAsync();
        }
    }

    private async Task PesquisarArquivoLocalAsync()
    {
        if (pesquisandoLocalmente || viewModel is null)
        {
            return;
        }

        pesquisandoLocalmente = true;
        var ambienteDeOrigem = viewModel.AmbienteAtual;
        var eraFocoNoEditor = EditorComFoco;
        var focoAnterior = Keyboard.FocusedElement as UIElement;
        try
        {
            var abriu = await viewModel.PesquisarArquivoAsync();
            if (!abriu && viewModel.AmbienteAtivo(ambienteDeOrigem))
            {
                if (eraFocoNoEditor)
                {
                    FocarEditor();
                }
                else if (focoAnterior is { IsVisible: true, IsEnabled: true })
                {
                    focoAnterior.Focus();
                }
            }
        }
        finally
        {
            pesquisandoLocalmente = false;
        }
    }

    private void AoCarregarSemItens(object? sender, EventArgs e)
    {
        if (ReferenceEquals(Keyboard.FocusedElement, ArvoreDeArquivos))
        {
            ViewModel.RevelarNaArvore();
        }
    }

    private void AoGerarItensDaArvore(object? sender, EventArgs e)
    {
        if (ArvoreDeArquivos.ItemContainerGenerator.Status != GeneratorStatus.ContainersGenerated
            || !ReferenceEquals(Keyboard.FocusedElement, ArvoreDeArquivos))
        {
            return;
        }

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (ReferenceEquals(Keyboard.FocusedElement, ArvoreDeArquivos) && ViewModel.RevelarNaArvore() is { } alvo)
            {
                FocarNo(alvo);
            }
        });
    }

    private void FocarNo(NoDaArvoreViewModel alvo)
    {
        ItemsControl pai = ArvoreDeArquivos;
        TreeViewItem? item = null;
        foreach (var no in alvo.Ancestrais().Reverse().Append(alvo))
        {
            pai.UpdateLayout();
            item = pai.ItemContainerGenerator.ContainerFromItem(no) as TreeViewItem;
            if (item is null)
            {
                ArvoreDeArquivos.Focus();
                return;
            }

            pai = item;
        }

        item?.BringIntoView();
        item?.Focus();
    }

    private void AoReceberFocoNaArvore(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, ArvoreDeArquivos) && ViewModel.RevelarNaArvore() is { } alvo)
        {
            FocarNo(alvo);
        }
    }

    private void AoPressionarTeclaNoPainel(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control || e.Key is not (Key.F4 or Key.S or Key.O or Key.F12))
        {
            return;
        }

        if (!e.IsRepeat)
        {
            if (e.Key == Key.F12)
            {
                AbrirEstrutura();
            }
            else if (e.Key == Key.O)
            {
                SolicitarPesquisaDeArquivo();
            }
            else
            {
                ExecutarSemRepetir(e.Key == Key.F4 ? ViewModel.FecharArquivoCommand : ViewModel.SalvarCommand);
            }
        }

        e.Handled = true;
    }

    private void AoPressionarTeclaNaArvore(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.None)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Escape:
                FocarEditor();
                break;
            case Key.Enter:
                if (!e.IsRepeat && ArvoreDeArquivos.SelectedItem is NoDaArvoreViewModel no)
                {
                    AbrirDaArvore(no);
                }

                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void AoClicarDuasVezesNaArvore(object sender, MouseButtonEventArgs e)
    {
        if (!e.Handled && sender is TreeViewItem { DataContext: NoDaArvoreViewModel { EhPasta: false } no })
        {
            e.Handled = true;
            AbrirDaArvore(no);
        }
    }

    private void AbrirDaArvore(NoDaArvoreViewModel no)
    {
        if (no.EhPasta)
        {
            no.EstaExpandida = !no.EstaExpandida;
            return;
        }

        _ = ViewModel.AbrirDaArvoreAsync(no);
    }
}
