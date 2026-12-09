using System.Windows;
using System.Windows.Automation;

namespace AuxiliarDesenvolvimento.App.Views;

public partial class DialogoDeTexto : Window
{
    private readonly Func<string, string?> validar;

    public DialogoDeTexto(string titulo, string explicacao, string rotulo, string inicial, Func<string, string?> validar)
    {
        InitializeComponent();
        this.validar = validar;
        Title = titulo;
        TextoExplicativo.Text = explicacao;
        TextoExplicativo.Visibility = explicacao.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        Rotulo.Content = rotulo;
        AutomationProperties.SetName(CampoTexto, rotulo.Replace("_", string.Empty, StringComparison.Ordinal).TrimEnd(':'));
        AutomationProperties.SetHelpText(CampoTexto, explicacao);
        CampoTexto.Text = inicial;
        CampoTexto.SelectAll();
    }

    public string Texto { get; private set; } = string.Empty;

    private void Confirmar(object sender, RoutedEventArgs e)
    {
        var texto = CampoTexto.Text.Trim();
        if (validar(texto) is { } problema)
        {
            MessageBox.Show(this, problema, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            CampoTexto.Focus();
            CampoTexto.SelectAll();
            return;
        }

        Texto = texto;
        DialogResult = true;
    }
}
