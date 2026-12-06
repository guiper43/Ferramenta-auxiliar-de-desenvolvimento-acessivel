using System.Windows;

namespace AuxiliarDesenvolvimento.App.Editor.Views;

public partial class DialogoIrParaLinha : Window
{
    private readonly int totalDeLinhas;

    public DialogoIrParaLinha(int linhaAtual, int totalDeLinhas)
    {
        InitializeComponent();
        this.totalDeLinhas = Math.Max(1, totalDeLinhas);
        RotuloLinha.Content = $"_Número da linha (1 a {this.totalDeLinhas}):";
        CampoLinha.Text = Math.Clamp(linhaAtual, 1, this.totalDeLinhas).ToString();
        Loaded += (_, _) =>
        {
            CampoLinha.Focus();
            CampoLinha.SelectAll();
        };
    }

    public int LinhaEscolhida { get; private set; }

    private void AoConfirmar(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(CampoLinha.Text.Trim(), out var numero) || numero < 1 || numero > totalDeLinhas)
        {
            MessageBox.Show(
                this,
                $"Informe um número inteiro entre 1 e {totalDeLinhas}.",
                "Linha inválida",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            CampoLinha.Focus();
            CampoLinha.SelectAll();
            return;
        }

        LinhaEscolhida = numero;
        DialogResult = true;
    }
}
