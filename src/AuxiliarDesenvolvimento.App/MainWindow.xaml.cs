using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using AuxiliarDesenvolvimento.App.ViewModels;

namespace AuxiliarDesenvolvimento.App;

public partial class MainWindow : Window
{
    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.FocoNaListaSolicitado += (_, item) => FocarNaLista(item);
        viewModel.Codigo.PosicaoSolicitada += (_, indice) => ExibirCodigo(() => PainelDeCodigo.Posicionar(indice));
        Loaded += async (_, _) => await viewModel.CarregarCommand.ExecuteAsync(null);
    }

    private MainWindowViewModel ViewModel => (MainWindowViewModel)DataContext;

    private void AoPressionarTecla(object sender, KeyEventArgs e)
    {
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
