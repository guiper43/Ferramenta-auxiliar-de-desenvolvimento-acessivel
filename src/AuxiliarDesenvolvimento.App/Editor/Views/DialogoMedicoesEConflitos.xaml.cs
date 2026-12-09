using System.Windows;

namespace AuxiliarDesenvolvimento.App.Editor.Views;

public partial class DialogoMedicoesEConflitos : Window
{
    public DialogoMedicoesEConflitos(string conteudo)
    {
        InitializeComponent();
        CampoRelatorio.Text = conteudo;
        Loaded += (_, _) => CampoRelatorio.Focus();
    }

    private void AoCopiar(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(CampoRelatorio.Text);
        }
        catch
        {
            CampoRelatorio.Focus();
            CampoRelatorio.SelectAll();
        }
    }
}
