using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using AuxiliarDesenvolvimento.App.ViewModels;
using CommunityToolkit.Mvvm.Input;

namespace AuxiliarDesenvolvimento.App;

public partial class MainWindow : Window
{
    private bool fechandoJanela;
    private bool podeFechar;

    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.FocoNaListaSolicitado += (_, item) => FocarNaLista(item);
        viewModel.AmbienteAberto += (_, _) => FocarNaAbaBuild();
        viewModel.Codigo.PosicaoSolicitada += (_, posicao) => PosicionarNoCodigo(posicao);
        ListaDaPilha.GotKeyboardFocus += (_, e) => FocarItemDaPilha(e);
        ArvoreDeVariaveis.GotKeyboardFocus += (_, e) => FocarPrimeiraVariavel(e);
        BotaoCancelarBuild.IsVisibleChanged += (_, _) => DevolverFocoAoOcultar(BotaoCancelarBuild, CampoSituacaoDoBuild);
        BotaoCancelarSincronizacao.IsVisibleChanged += (_, _) => DevolverFocoAoOcultar(BotaoCancelarSincronizacao, CampoSituacaoDaSincronizacao);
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
        if (!ViewModel.TemRepositorioAberto)
        {
            return;
        }

        if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.W)
        {
            _ = FecharRepositorioAsync();
            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.E)
        {
            if (!e.IsRepeat && !ViewModel.Codigo.EditarEmJanelaSeparadaCommand.IsRunning)
            {
                ViewModel.Codigo.EditarEmJanelaSeparadaCommand.Execute(null);
            }

            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Alt && e.Key == Key.System && e.SystemKey == Key.D1)
        {
            if (!e.IsRepeat)
            {
                ExibirCodigo(() => _ = PainelDeCodigo.FocarArvoreAsync());
            }

            e.Handled = true;
            return;
        }

        if (AtalhoDeDepuracao(e) is { } comando)
        {
            _ = ViewModel.Depuracao.ExecutarAtalhoAsync(comando);
            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers != ModifierKeys.Control)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.P:
                BuscarArquivo();
                break;
            case Key.G:
                ExibirCodigo(PainelDeCodigo.IrParaLinha);
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private Func<DepuracaoViewModel, IAsyncRelayCommand>? AtalhoDeDepuracao(KeyEventArgs e)
    {
        var tecla = e.Key == Key.System ? e.SystemKey : e.Key;
        var desconectada = ViewModel.Depuracao.ConectarCommand.CanExecute(null);
        return (Keyboard.Modifiers, tecla) switch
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

    private void BuscarArquivo()
    {
        if (!ViewModel.Codigo.BuscarArquivoCommand.IsRunning)
        {
            ViewModel.Codigo.BuscarArquivoCommand.Execute(null);
        }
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
