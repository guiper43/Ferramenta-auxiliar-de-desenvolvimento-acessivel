using System.Windows;
using System.Windows.Controls;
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

    public void FocarRepositorioSelecionado() =>
        FocarNaLista(((MainWindowViewModel)DataContext).RepositorioSelecionado);

    private void FocarNaLista(RepositorioItemViewModel? item)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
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
