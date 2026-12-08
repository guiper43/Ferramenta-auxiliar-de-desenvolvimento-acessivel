using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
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
        viewModel.AmbienteAberto += (_, _) => FocarNaAbaBuild();
        viewModel.Codigo.PosicaoSolicitada += (_, posicao) => PosicionarNoCodigo(posicao);
        PainelDeCodigo.Conectar(viewModel.Codigo);
        PainelDeCodigo.AtalhoGlobalAcionado += (_, atalho) => TratarAtalhoDoEditor(atalho);
        PainelDeCodigo.FocoNoEditorSolicitado += (_, _) => ExibirCodigo(PainelDeCodigo.FocarEditor);
        PainelDeCodigo.PesquisaDeArquivoSolicitada += (_, _) => _ = PesquisarArquivoAsync();
        ListaDaPilha.GotKeyboardFocus += (_, e) => FocarItemDaPilha(e);
        ArvoreDeVariaveis.GotKeyboardFocus += (_, e) => FocarPrimeiraVariavel(e);
        BotaoCancelarBuild.IsVisibleChanged += (_, _) => DevolverFocoAoOcultar(BotaoCancelarBuild, CampoSituacaoDoBuild);
        BotaoCancelarSincronizacao.IsVisibleChanged += (_, _) => DevolverFocoAoOcultar(BotaoCancelarSincronizacao, CampoSituacaoDaSincronizacao);
        BotaoPararAplicacao.IsVisibleChanged += (_, _) => DevolverFocoAoOcultar(BotaoPararAplicacao, CampoSituacaoDaAplicacao);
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
        if (!fechado && focoAnterior is { IsVisible: true })
        {
            focoAnterior.Focus();
        }

        return fechado;
    }

    private void FocarNaAbaBuild()
    {
        Abas.SelectedItem = AbaBuild;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (ViewModel.TemRepositorioAberto)
            {
                AbaBuild.Focus();
            }
        });
    }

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

    private MainWindowViewModel ViewModel => (MainWindowViewModel)DataContext;

    private void AoPressionarTecla(object sender, KeyEventArgs e)
    {
        PainelDeCodigo.CancelarFocoAposAbertura();
        var tecla = e.Key == Key.System ? e.SystemKey : e.Key;
        if (TratarAtalho(Keyboard.Modifiers, tecla, e.IsRepeat))
        {
            e.Handled = true;
        }
    }

    private void TratarAtalhoDoEditor(string atalho)
    {
        if (atalho is "Ctrl+Tab" or "Ctrl+Shift+Tab")
        {
            TrocarDeAba(atalho == "Ctrl+Tab" ? 1 : -1);
            return;
        }

        (ModifierKeys Modificadores, Key Tecla)? combinacao = atalho switch
        {
            "Ctrl+O" => (ModifierKeys.Control, Key.O),
            "Ctrl+J" => (ModifierKeys.Control, Key.J),
            "Ctrl+Shift+W" => (ModifierKeys.Control | ModifierKeys.Shift, Key.W),
            "Ctrl+Shift+E" => (ModifierKeys.Control | ModifierKeys.Shift, Key.E),
            "Alt+1" => (ModifierKeys.Alt, Key.D1),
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

    private void TrocarDeAba(int direcao)
    {
        var total = Abas.Items.Count;
        Abas.SelectedIndex = (Abas.SelectedIndex + direcao + total) % total;
        if (Abas.SelectedItem is TabItem aba)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () => aba.Focus());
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

        if (modificadores == ModifierKeys.Alt && tecla == Key.D1)
        {
            if (!repeticao)
            {
                ExibirCodigo(() => _ = PainelDeCodigo.FocarArvoreAsync());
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
        var eraFocoNoEditor = Abas.SelectedItem == AbaCodigo && PainelDeCodigo.EditorComFoco;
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
        Abas.SelectedItem = AbaCodigo;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, acaoNoPainel);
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
