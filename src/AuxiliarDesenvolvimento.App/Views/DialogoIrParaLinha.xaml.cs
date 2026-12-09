using System.Globalization;
using System.Windows;
using System.Windows.Automation;

namespace AuxiliarDesenvolvimento.App.Views;

public partial class DialogoIrParaLinha : Window
{
    private readonly int totalDeLinhas;

    public DialogoIrParaLinha(int totalDeLinhas, int linhaAtual)
    {
        InitializeComponent();
        this.totalDeLinhas = totalDeLinhas;
        RotuloLinha.Content = $"_Número da linha, de 1 a {totalDeLinhas}:";
        AutomationProperties.SetName(CampoLinha, $"Número da linha, de 1 a {totalDeLinhas}");
        CampoLinha.Text = linhaAtual.ToString(CultureInfo.CurrentCulture);
        CampoLinha.SelectAll();
    }

    public int LinhaEscolhida { get; private set; }

    private void Confirmar(object sender, RoutedEventArgs e)
    {
        if (int.TryParse(CampoLinha.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var linha) && linha >= 1 && linha <= totalDeLinhas)
        {
            LinhaEscolhida = linha;
            DialogResult = true;
            return;
        }

        MessageBox.Show(this, $"Digite um número de 1 a {totalDeLinhas}.", "Linha inválida", MessageBoxButton.OK, MessageBoxImage.Warning);
        CampoLinha.Focus();
        CampoLinha.SelectAll();
    }
}
