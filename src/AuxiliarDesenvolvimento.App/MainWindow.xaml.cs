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
    private bool encerrandoDepuracao;
    private bool depuracaoEncerrada;


    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.FocoNaListaSolicitado += (_, item) => FocarNaLista(item);
        viewModel.Codigo.PosicaoSolicitada += (_, posicao) => ExibirCodigo(() => PainelDeCodigo.Posicionar(posicao));
        ListaDaPilha.GotKeyboardFocus += (_, e) => FocarItemDaPilha(e);
        ArvoreDeVariaveis.GotKeyboardFocus += (_, e) => FocarPrimeiraVariavel(e);
        BotaoCancelarBuild.IsVisibleChanged += (_, _) => DevolverFocoAoOcultarCancelarBuild();
        Loaded += async (_, _) => await viewModel.CarregarCommand.ExecuteAsync(null);
        Closing += AoFechar;
    }

    private async void AoFechar(object? sender, CancelEventArgs e)
    {
        if (depuracaoEncerrada)
        {
            return;
        }

        e.Cancel = true;
        if (encerrandoDepuracao)
        {
            return;
        }

        encerrandoDepuracao = true;
        await ViewModel.Depuracao.EncerrarAsync();
        depuracaoEncerrada = true;
        _ = Dispatcher.BeginInvoke(Close);
    }

    private void DevolverFocoAoOcultarCancelarBuild()
    {
        if (!BotaoCancelarBuild.IsVisible && ReferenceEquals(Keyboard.FocusedElement, BotaoCancelarBuild))
        {
            CampoSituacaoDoBuild.Focus();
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
            case Key.D5 or Key.NumPad5:
                ExibirCodigo(PainelDeCodigo.FocarEditor);
                break;
            default:
                if (AbaDoAtalho(e.Key) is not { } aba)
                {
                    return;
                }

                FocarAba(aba);
                break;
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

    private void ExibirCodigo(Action acaoNoPainel)
    {
        Abas.SelectedItem = AbaCodigo;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, acaoNoPainel);
    }

    private void FocarAba(TabItem aba)
    {
        if (aba == AbaRepositorios)
        {
            ViewModel.VoltarAoRepositorio();
            return;
        }

        Abas.SelectedItem = aba;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => aba.Focus());
    }

    private TabItem? AbaDoAtalho(Key tecla) => tecla switch
    {
        Key.D1 or Key.NumPad1 => AbaRepositorios,
        Key.D2 or Key.NumPad2 => AbaBuild,
        Key.D3 or Key.NumPad3 => AbaSincronizacao,
        Key.D4 or Key.NumPad4 => AbaDebug,
        _ => null,
    };

    private void FocarNaLista(RepositorioItemViewModel? item)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            Abas.SelectedItem = AbaRepositorios;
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
