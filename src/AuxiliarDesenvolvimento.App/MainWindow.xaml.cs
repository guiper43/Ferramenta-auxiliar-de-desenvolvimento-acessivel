using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using AuxiliarDesenvolvimento.Aplicacao.Builds;
using AuxiliarDesenvolvimento.App.Servicos;
using AuxiliarDesenvolvimento.App.ViewModels;
using CommunityToolkit.Mvvm.Input;

namespace AuxiliarDesenvolvimento.App;

public partial class MainWindow : Window
{
    private bool fechandoJanela;
    private bool podeFechar;
    private bool pesquisandoArquivo;

    public MainWindow(MainWindowViewModel viewModel, AnunciadorUia anunciador)
    {
        InitializeComponent();
        PreviewMouseDown += (_, _) => PainelDeCodigo.CancelarFocoAposAbertura();
        anunciador.DefinirDestinoComFoco(PainelDeCodigo);
        DataContext = viewModel;
        viewModel.FocoNaListaSolicitado += (_, item) => FocarNaLista(item);
        viewModel.AmbienteAberto += (_, _) =>
        {
            EsquecerRetornoDoMenu();
            DescartarTestesDoMenu();
            AbrirNaArvore();
        };
        MenuDoRepositorio.PreviewGotKeyboardFocus += (_, e) => CapturarRetornoDoMenu(e.OldFocus as UIElement);
        MenuDoRepositorio.IsKeyboardFocusWithinChanged += (_, _) => EsquecerRetornoAoSairDoMenu();
        viewModel.Codigo.PosicaoSolicitada += (_, posicao) => PosicionarNoCodigo(posicao);
        PainelDeCodigo.Conectar(viewModel.Codigo);
        PainelDeCodigo.AtalhoGlobalAcionado += (_, atalho) => TratarAtalhoDoEditor(atalho);
        PainelDeCodigo.FocoNoEditorSolicitado += (_, _) => ExibirCodigo(PainelDeCodigo.FocarEditor);
        PainelDeCodigo.PesquisaDeArquivoSolicitada += (_, _) => _ = PesquisarArquivoAsync();
        ListaDaPilha.GotKeyboardFocus += (_, e) => FocarItemDaPilha(e);
        ArvoreDeVariaveis.GotKeyboardFocus += (_, e) => FocarPrimeiraVariavel(e);
        BotaoCancelarSincronizacao.IsVisibleChanged += (_, _) => DevolverFocoAoOcultar(BotaoCancelarSincronizacao, CampoSituacaoDaSincronizacao);
        BotaoPararAplicacao.IsVisibleChanged += (_, _) => DevolverFocoAoOcultar(BotaoPararAplicacao, CampoSituacaoDaAplicacao);
        ConectarTelaDeGit(viewModel.Git);
        Loaded += async (_, _) => await viewModel.CarregarCommand.ExecuteAsync(null);
        Closing += AoFechar;
    }

    private async void AoFechar(object? sender, CancelEventArgs e)
    {
        if (podeFechar)
        {
            return;
        }

        e.Cancel = true;
        if (fechandoJanela)
        {
            return;
        }

        fechandoJanela = true;
        try
        {
            if (!await FecharRepositorioAsync())
            {
                return;
            }

            await ViewModel.Depuracao.EncerrarAsync();
            podeFechar = true;
            _ = Dispatcher.BeginInvoke(Close);
        }
        finally
        {
            fechandoJanela = false;
        }
    }

    private void AoClicarEmFecharRepositorio(object sender, RoutedEventArgs e) => _ = FecharRepositorioAsync();

    private async Task<bool> FecharRepositorioAsync()
    {
        var focoAnterior = Keyboard.FocusedElement as UIElement;
        var fechado = await ViewModel.FecharRepositorioAsync();
        if (fechado)
        {
            EsquecerRetornoDoMenu();
            DescartarTestesDoMenu();
        }
        else if (!(focoAnterior is { IsVisible: true, IsEnabled: true } && focoAnterior.Focus()))
        {
            DevolverFoco(false, null);
        }

        return fechado;
    }

    private void AbrirNaArvore()
    {
        MostrarTela(TelaCodigo);
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (!ViewModel.TemRepositorioAberto || !EstaNaTela(TelaCodigo))
            {
                return;
            }

            FocarArvore();
        });
    }

    private void FocarArvore()
    {
        if (!TelaCodigo.IsKeyboardFocusWithin)
        {
            TelaCodigo.Focus();
        }

        _ = PainelDeCodigo.FocarArvoreAsync();
    }

    private ContentControl[] TodasAsTelas => [TelaCodigo, TelaGit, TelaBuild, TelaDebug, TelaSincronizacao];

    private static bool EstaNaTela(ContentControl tela) => tela.Visibility == Visibility.Visible;

    private void MostrarTela(ContentControl tela)
    {
        foreach (var outra in TodasAsTelas)
        {
            outra.Visibility = ReferenceEquals(outra, tela) ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void FocarNaTela(ContentControl tela, Control? controle = null)
    {
        MostrarTela(tela);
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (!ViewModel.TemRepositorioAberto || !EstaNaTela(tela))
            {
                return;
            }

            if (controle is { IsEnabled: true, IsVisible: true })
            {
                controle.Focus();
            }
            else
            {
                FocarPrimeiroControle(tela);
            }
        });
    }

    private static void FocarPrimeiroControle(ContentControl tela)
    {
        if (tela.Content is UIElement conteudo)
        {
            conteudo.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }
    }

    private void AoIrParaCodigo(object sender, RoutedEventArgs e) => ExibirCodigo(FocarArvore);

    private void AoIrParaGit(object sender, RoutedEventArgs e) => AbrirTelaDeGit();

    private void AoIrParaBuild(object sender, RoutedEventArgs e) => FocarNaTela(TelaBuild);

    private void AoIrParaDebug(object sender, RoutedEventArgs e) => FocarNaTela(TelaDebug);

    private void AoIrParaSincronizacao(object sender, RoutedEventArgs e) => FocarNaTela(TelaSincronizacao);

    private void AbrirMenu()
    {
        if (!ViewModel.TemRepositorioAberto || ItemMenu.IsSubmenuOpen || !ViewModel.Codigo.AmbienteAtivo(ViewModel.Codigo.AmbienteAtual))
        {
            return;
        }

        ItemMenu.Focus();
        CapturarRetornoDoMenu(Keyboard.FocusedElement as UIElement);
        ItemMenu.IsSubmenuOpen = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (ViewModel.TemRepositorioAberto && ItemMenu.IsSubmenuOpen && ItemMenu.ItemContainerGenerator.ContainerFromIndex(0) is MenuItem primeiro)
            {
                primeiro.Focus();
            }
        });
    }

    private void AoAbrirMenu(object sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, ItemMenu))
        {
            _ = AtualizarTestesDoMenuAsync();
        }
    }

    private async Task AtualizarTestesDoMenuAsync()
    {
        var consulta = ++consultaDosTestesDoMenu;
        ExibirTestesDoMenu(PainelDeCodigo.ClasseDeTesteNoEditor(), null);
        using var prazo = new CancellationTokenSource(PrazoDosTestesDoMenu);
        var metodo = await PainelDeCodigo.MetodoDeTesteNoCursorAsync(prazo.Token);
        if (consulta == consultaDosTestesDoMenu && ViewModel.TemRepositorioAberto && ItemMenu.IsSubmenuOpen)
        {
            ExibirTestesDoMenu(PainelDeCodigo.ClasseDeTesteNoEditor(), metodo);
        }
    }

    private void DescartarTestesDoMenu()
    {
        consultaDosTestesDoMenu++;
        ExibirTestesDoMenu(null, null);
    }

    private void ExibirTestesDoMenu(ClasseDeTeste? classe, ClasseDeTeste? metodo)
    {
        var exibido = ViewModel.Execucoes.MetodoEmExecucao ?? metodo;
        ItemTestarClasse.CommandParameter = classe;
        ItemTestarMetodo.CommandParameter = exibido;
        var nome = exibido?.Metodo?.Replace("_", "__", StringComparison.Ordinal);
        ItemTestarMetodo.RotuloParado = nome is null ? null : $"Executar somente o _método {nome}";
        ItemTestarMetodo.RotuloEmExecucao = nome is null ? null : $"Parar o teste do _método {nome}";
        ItemTestarMetodo.Visibility = exibido is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void AoFecharMenu(object sender, RoutedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, ItemMenu))
        {
            return;
        }

        var editor = editorAntesDoMenu;
        var foco = focoAntesDoMenu;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (ItemMenu.IsSubmenuOpen)
            {
                return;
            }

            var focado = Keyboard.FocusedElement as UIElement;
            var semFoco = focado is null || MenuDoRepositorio.IsAncestorOf(focado);
            if (ViewModel.TemRepositorioAberto && IsActive && semFoco)
            {
                DevolverFoco(editor, foco);
            }

            EsquecerRetornoDoMenu();
            DescartarTestesDoMenu();
        });
    }

    private void EsquecerRetornoAoSairDoMenu()
    {
        if (MenuForaDeUso())
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                if (MenuForaDeUso())
                {
                    EsquecerRetornoDoMenu();
                }
            });
        }
    }

    private bool MenuForaDeUso() => !MenuDoRepositorio.IsKeyboardFocusWithin && !ItemMenu.IsSubmenuOpen;

    private void CapturarRetornoDoMenu(UIElement? origem)
    {
        if (MenuForaDeUso())
        {
            EsquecerRetornoDoMenu();
        }

        if (retornoDoMenuCapturado || origem is not null && MenuDoRepositorio.IsAncestorOf(origem))
        {
            return;
        }

        retornoDoMenuCapturado = true;
        editorAntesDoMenu = PainelDeCodigo.EditorComFoco;
        focoAntesDoMenu = origem;
    }

    private void EsquecerRetornoDoMenu()
    {
        retornoDoMenuCapturado = false;
        editorAntesDoMenu = false;
        focoAntesDoMenu = null;
    }

    private void DevolverFoco(bool editor, UIElement? foco)
    {
        if (!ViewModel.TemRepositorioAberto)
        {
            return;
        }

        if (editor && EstaNaTela(TelaCodigo))
        {
            PainelDeCodigo.FocarEditor();
            return;
        }

        if (foco is { IsVisible: true, IsEnabled: true } && !MenuDoRepositorio.IsAncestorOf(foco) && foco.Focus())
        {
            return;
        }

        if (TodasAsTelas.FirstOrDefault(EstaNaTela) is { } tela)
        {
            FocarPrimeiroControle(tela);
        }
    }

    private void AoEscolherFerramentaEPerfil(object sender, RoutedEventArgs e) => FocarNaTela(TelaBuild, SeletorDeFerramenta);

    private void AoEscolherPortaDeDebug(object sender, RoutedEventArgs e) => FocarNaTela(TelaDebug, CampoPortaDeDebug);

    private void DevolverFocoAoOcultar(Button botao, Control destino)
    {
        if (botao.Visibility == Visibility.Visible)
        {
            return;
        }

        if (ReferenceEquals(Keyboard.FocusedElement, botao))
        {
            destino.Focus();
        }
        else if (ReferenceEquals(FocusManager.GetFocusedElement(this), botao))
        {
            FocusManager.SetFocusedElement(this, destino);
        }
    }

    private void FocarItemDaPilha(KeyboardFocusChangedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, ListaDaPilha)
            && ListaDaPilha.SelectedItem is { } quadro
            && ListaDaPilha.ItemContainerGenerator.ContainerFromItem(quadro) is ListBoxItem item)
        {
            item.Focus();
        }
    }

    private void FocarPrimeiraVariavel(KeyboardFocusChangedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, ArvoreDeVariaveis)
            && ArvoreDeVariaveis.SelectedItem is null
            && ArvoreDeVariaveis.ItemContainerGenerator.ContainerFromIndex(0) is TreeViewItem primeira)
        {
            primeira.Focus();
        }
    }

    private bool editorAntesDoMenu;
    private static readonly TimeSpan PrazoDosTestesDoMenu = TimeSpan.FromSeconds(1);
    private bool retornoDoMenuCapturado;
    private int consultaDosTestesDoMenu;
    private UIElement? focoAntesDoMenu;

    private MainWindowViewModel ViewModel => (MainWindowViewModel)DataContext;

    private void AoPressionarTecla(object sender, KeyEventArgs e)
    {
        if (ItemMenu.IsSubmenuOpen)
        {
            return;
        }

        PainelDeCodigo.CancelarFocoAposAbertura();
        var tecla = e.Key == Key.System ? e.SystemKey : e.Key;
        if (TratarAtalho(Keyboard.Modifiers, tecla, e.IsRepeat))
        {
            e.Handled = true;
        }
    }

    private void TratarAtalhoDoEditor(string atalho)
    {
        if (ItemMenu.IsSubmenuOpen)
        {
            return;
        }

        (ModifierKeys Modificadores, Key Tecla)? combinacao = atalho switch
        {
            "Ctrl+O" => (ModifierKeys.Control, Key.O),
            "Ctrl+J" => (ModifierKeys.Control, Key.J),
            "Ctrl+Shift+W" => (ModifierKeys.Control | ModifierKeys.Shift, Key.W),
            "Ctrl+Shift+E" => (ModifierKeys.Control | ModifierKeys.Shift, Key.E),
            "Alt+1" => (ModifierKeys.Alt, Key.D1),
            "Alt+2" => (ModifierKeys.Alt, Key.D2),
            "Alt+M" => (ModifierKeys.Alt, Key.M),
            "F5" => (ModifierKeys.None, Key.F5),
            "Shift+F9" => (ModifierKeys.Shift, Key.F9),
            "Shift+F10" => (ModifierKeys.Shift, Key.F10),
            "Ctrl+F2" => (ModifierKeys.Control, Key.F2),
            "Shift+F5" => (ModifierKeys.Shift, Key.F5),
            "F6" => (ModifierKeys.None, Key.F6),
            "F10" => (ModifierKeys.None, Key.F10),
            "F11" => (ModifierKeys.None, Key.F11),
            "Shift+F11" => (ModifierKeys.Shift, Key.F11),
            _ => null,
        };

        if (combinacao is { } valor)
        {
            TratarAtalho(valor.Modificadores, valor.Tecla, repeticao: false);
        }
    }


    private bool TratarAtalho(ModifierKeys modificadores, Key tecla, bool repeticao)
    {
        if (!ViewModel.TemRepositorioAberto)
        {
            return false;
        }

        if (modificadores == (ModifierKeys.Control | ModifierKeys.Shift) && tecla == Key.W)
        {
            _ = FecharRepositorioAsync();
            return true;
        }

        if (modificadores == (ModifierKeys.Control | ModifierKeys.Shift) && tecla == Key.E)
        {
            ExibirCodigo(PainelDeCodigo.FocarEditor);
            return true;
        }

        if (modificadores == ModifierKeys.Alt && tecla == Key.D2)
        {
            if (!repeticao)
            {
                AbrirTelaDeGit();
            }

            return true;
        }

        if (modificadores == ModifierKeys.Control && tecla == Key.Z && EstaNaTela(TelaGit) && Keyboard.FocusedElement is not System.Windows.Controls.Primitives.TextBoxBase { CanUndo: true })
        {
            if (!repeticao)
            {
                if (PainelStashes.IsKeyboardFocusWithin) ViewModel.Git.DesfazerExclusaoDoStashCommand.Execute(null);
                else ViewModel.Git.DesfazerCommand.Execute(null);
            }

            return true;
        }

        if (modificadores == ModifierKeys.Control && EstaNaTela(TelaGit) && SecaoDoAtalho(tecla) is { } secao)
        {
            if (!repeticao)
            {
                AbrirSecaoDoGit(secao);
            }

            return true;
        }

        if (modificadores == ModifierKeys.Alt && tecla == Key.M)
        {
            if (!repeticao)
            {
                AbrirMenu();
            }

            return true;
        }

        if (modificadores == ModifierKeys.Alt && tecla == Key.D1)
        {
            if (!repeticao)
            {
                ExibirCodigo(FocarArvore);
            }

            return true;
        }

        if (AtalhoDaAplicacao(modificadores, tecla) is { } acao)
        {
            if (!repeticao)
            {
                acao(ViewModel.Aplicacao);
            }

            return true;
        }

        if (AtalhoDeDepuracao(modificadores, tecla) is { } comando)
        {
            _ = ViewModel.Depuracao.ExecutarAtalhoAsync(comando);
            return true;
        }

        if (modificadores != ModifierKeys.Control)
        {
            return false;
        }

        switch (tecla)
        {
            case Key.O:
                if (!repeticao)
                {
                    _ = PesquisarArquivoAsync();
                }

                return true;
            case Key.F12:
                if (!repeticao)
                {
                    ExibirCodigo(PainelDeCodigo.AbrirEstrutura);
                }
                return true;
            case Key.G:
                if (!repeticao)
                {
                    ExibirCodigo(PainelDeCodigo.IrParaLinha);
                }

                return true;
            default:
                return false;
        }
    }

    private static Action<AplicacaoViewModel>? AtalhoDaAplicacao(ModifierKeys modificadores, Key tecla) => (modificadores, tecla) switch
    {
        (ModifierKeys.Shift, Key.F10) => aplicacao => aplicacao.ExecutarCommand.Execute(null),
        (ModifierKeys.Shift, Key.F9) => aplicacao => aplicacao.DepurarCommand.Execute(null),
        (ModifierKeys.Control, Key.F2) => aplicacao => aplicacao.PararCommand.Execute(null),
        _ => null,
    };

    private Func<DepuracaoViewModel, IAsyncRelayCommand>? AtalhoDeDepuracao(ModifierKeys modificadores, Key tecla)
    {
        var desconectada = ViewModel.Depuracao.ConectarCommand.CanExecute(null);
        return (modificadores, tecla) switch
        {
            (ModifierKeys.None, Key.F5) => depuracao => desconectada ? depuracao.ConectarCommand : depuracao.ContinuarCommand,
            (ModifierKeys.Shift, Key.F5) => depuracao => depuracao.DesconectarCommand,
            (ModifierKeys.None, Key.F6) => depuracao => depuracao.PausarCommand,
            (ModifierKeys.None, Key.F10) => depuracao => depuracao.PassarPorCommand,
            (ModifierKeys.None, Key.F11) => depuracao => depuracao.EntrarCommand,
            (ModifierKeys.Shift, Key.F11) => depuracao => depuracao.SairCommand,
            (ModifierKeys.Control, Key.J) => depuracao => depuracao.IrAoPontoDeParadaCommand,
            _ => null,
        };
    }

    private async Task PesquisarArquivoAsync()
    {
        if (pesquisandoArquivo || ViewModel.Codigo.BuscarArquivoCommand.IsRunning)
        {
            return;
        }

        pesquisandoArquivo = true;
        var ambienteDeOrigem = ViewModel.Codigo.AmbienteAtual;
        var eraFocoNoEditor = EstaNaTela(TelaCodigo) && PainelDeCodigo.EditorComFoco;
        var focoAnterior = Keyboard.FocusedElement as UIElement;
        try
        {
            var abriu = await ViewModel.Codigo.PesquisarArquivoAsync();
            if (!abriu && ViewModel.TemRepositorioAberto && ViewModel.Codigo.AmbienteAtivo(ambienteDeOrigem))
            {
                RestaurarFocoDaPesquisa(ambienteDeOrigem, eraFocoNoEditor, focoAnterior);
            }
        }
        finally
        {
            pesquisandoArquivo = false;
        }
    }

    private void RestaurarFocoDaPesquisa(AmbienteDoRepositorio? ambienteDeOrigem, bool eraFocoNoEditor, UIElement? focoAnterior)
    {
        if (eraFocoNoEditor)
        {
            ExibirCodigo(PainelDeCodigo.FocarEditor);
            return;
        }

        if (focoAnterior is not { IsVisible: true, IsEnabled: true })
        {
            return;
        }

        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (ViewModel.TemRepositorioAberto
                && ViewModel.Codigo.AmbienteAtivo(ambienteDeOrigem)
                && focoAnterior is { IsVisible: true, IsEnabled: true })
            {
                focoAnterior.Focus();
            }
        });
    }

    private void PosicionarNoCodigo(PosicaoNoCodigo posicao)
    {
        if (posicao.DeveMoverFoco())
        {
            ExibirCodigo(() => PainelDeCodigo.Posicionar(posicao));
        }
        else
        {
            PainelDeCodigo.Posicionar(posicao);
        }
    }

    private void ExibirCodigo(Action acaoNoPainel)
    {
        MostrarTela(TelaCodigo);
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (ViewModel.TemRepositorioAberto && EstaNaTela(TelaCodigo))
            {
                acaoNoPainel();
            }
        });
    }

    private void FocarNaLista(RepositorioItemViewModel? item)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (ViewModel.TemRepositorioAberto)
            {
                return;
            }

            if (item is null)
            {
                ListaDeRepositorios.Focus();
                return;
            }

            ListaDeRepositorios.ScrollIntoView(item);
            ListaDeRepositorios.UpdateLayout();
            if (ListaDeRepositorios.ItemContainerGenerator.ContainerFromItem(item) is ListBoxItem container)
            {
                container.Focus();
            }
            else
            {
                ListaDeRepositorios.Focus();
            }
        });
    }
}
