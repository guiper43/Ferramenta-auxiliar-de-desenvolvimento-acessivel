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
        Loaded += async (_, _) => await viewModel.CarregarCommand.ExecuteAsync(null);
    }

    private void AoPressionarTecla(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control || AbaDoAtalho(e.Key) is not { } aba)
        {
            return;
        }

        e.Handled = true;
        if (aba == AbaRepositorios)
        {
            ((MainWindowViewModel)DataContext).VoltarAoRepositorio();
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
