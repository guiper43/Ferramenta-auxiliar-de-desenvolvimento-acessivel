using System.Windows;
using System.Windows.Automation;

namespace AuxiliarDesenvolvimento.App.Views;

public partial class DialogoDeTexto : Window
{
    public DialogoDeTexto(string titulo, string rotulo, string? valorInicial, string ajuda)
    {
        InitializeComponent();
        Title = titulo;
        Rotulo.Content = rotulo;
        AutomationProperties.SetName(CampoTexto, rotulo.Replace("_", string.Empty).TrimEnd(':'));
        AutomationProperties.SetHelpText(CampoTexto, ajuda);
        CampoTexto.Text = valorInicial ?? string.Empty;
        CampoTexto.SelectAll();
    }

    public string Texto => CampoTexto.Text;

    private void Salvar(object sender, RoutedEventArgs e) => DialogResult = true;
}
