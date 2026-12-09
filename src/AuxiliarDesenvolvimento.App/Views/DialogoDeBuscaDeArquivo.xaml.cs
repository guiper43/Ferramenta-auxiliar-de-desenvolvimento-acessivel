using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using AuxiliarDesenvolvimento.Aplicacao.Codigo;

namespace AuxiliarDesenvolvimento.App.Views;

public partial class DialogoDeBuscaDeArquivo : Window
{
    private const int MaximoDeResultados = 200;
    private readonly IReadOnlyList<string> arquivos;

    public DialogoDeBuscaDeArquivo(string nomeDoRepositorio, IReadOnlyList<string> arquivos)
    {
        this.arquivos = arquivos;
        InitializeComponent();
        Title = $"Buscar arquivo em {nomeDoRepositorio}";
        Filtrar(this, null);
    }

    public string? ArquivoEscolhido { get; private set; }

    private void Filtrar(object sender, RoutedEventArgs? e)
    {
        var encontrados = BuscaDeArquivos.Buscar(arquivos, CampoFiltro.Text);
        var exibidos = encontrados.Take(MaximoDeResultados).ToList();
        ListaDeArquivos.ItemsSource = exibidos;
        ListaDeArquivos.SelectedIndex = exibidos.Count > 0 ? 0 : -1;
        var resumo = encontrados.Count > exibidos.Count
            ? $"Mostrando {exibidos.Count} de {encontrados.Count} arquivos encontrados. Refine o filtro."
            : $"{encontrados.Count} de {arquivos.Count} arquivos.";
        AutomationProperties.SetHelpText(ListaDeArquivos, resumo);
    }

    private void AoPressionarTeclaNoFiltro(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Down || ListaDeArquivos.Items.Count == 0)
        {
            return;
        }

        e.Handled = true;
        ListaDeArquivos.UpdateLayout();
        if (ListaDeArquivos.ItemContainerGenerator.ContainerFromIndex(Math.Max(ListaDeArquivos.SelectedIndex, 0)) is UIElement item)
        {
            item.Focus();
        }
    }

    private void Abrir(object sender, RoutedEventArgs e)
    {
        if (ListaDeArquivos.SelectedItem is not string arquivo)
        {
            CampoFiltro.Focus();
            return;
        }

        ArquivoEscolhido = arquivo;
        DialogResult = true;
    }
}
