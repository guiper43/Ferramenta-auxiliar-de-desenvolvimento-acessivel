using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using AuxiliarDesenvolvimento.Aplicacao.Builds;

namespace AuxiliarDesenvolvimento.App.Views;

public partial class DialogoDeClasseDeTeste : Window
{
    private readonly IReadOnlyList<ClasseDeTeste> classes;

    public DialogoDeClasseDeTeste(string nomeDoRepositorio, IReadOnlyList<ClasseDeTeste> classes)
    {
        this.classes = classes;
        InitializeComponent();
        Title = $"Testar uma classe de {nomeDoRepositorio}";
        Filtrar(this, null);
    }

    public ClasseDeTeste? ClasseEscolhida { get; private set; }

    private void Filtrar(object sender, RoutedEventArgs? e)
    {
        var filtro = CampoFiltro.Text.Trim();
        var encontradas = classes
            .Where(classe => classe.Descricao.Contains(filtro, StringComparison.OrdinalIgnoreCase))
            .ToList();
        ListaDeClasses.ItemsSource = encontradas;
        ListaDeClasses.SelectedIndex = encontradas.Count > 0 ? 0 : -1;
        AutomationProperties.SetHelpText(ListaDeClasses, $"{encontradas.Count} de {classes.Count} classes.");
    }

    private void AoPressionarTeclaNoFiltro(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Down || ListaDeClasses.Items.Count == 0)
        {
            return;
        }

        e.Handled = true;
        ListaDeClasses.UpdateLayout();
        if (ListaDeClasses.ItemContainerGenerator.ContainerFromIndex(Math.Max(ListaDeClasses.SelectedIndex, 0)) is UIElement item)
        {
            item.Focus();
        }
    }

    private void Testar(object sender, RoutedEventArgs e)
    {
        if (ListaDeClasses.SelectedItem is not ClasseDeTeste classe)
        {
            CampoFiltro.Focus();
            return;
        }

        ClasseEscolhida = classe;
        DialogResult = true;
    }
}
