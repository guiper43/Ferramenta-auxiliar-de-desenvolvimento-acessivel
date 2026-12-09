using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace AuxiliarDesenvolvimento.App.Views;

public partial class SeletorDeContextPath : UserControl
{
    public SeletorDeContextPath()
    {
        InitializeComponent();
    }

    public event EventHandler? Alterado;

    public bool UsaExistente => CaixaUsarExistente.IsChecked == true;

    public string? CaminhoExistente => UsaExistente ? CampoCaminho.Text : null;

    public void Iniciar(string? caminhoExistente)
    {
        CampoCaminho.Text = caminhoExistente ?? string.Empty;
        CaixaUsarExistente.IsChecked = caminhoExistente is not null;
    }

    public void FocarNoPrimeiroCampoAfetado()
    {
        if (UsaExistente)
        {
            CampoCaminho.Focus();
            CampoCaminho.SelectAll();
        }
        else
        {
            CaixaUsarExistente.Focus();
        }
    }

    private void AoMudarOModo(object sender, RoutedEventArgs e) => Alterado?.Invoke(this, EventArgs.Empty);

    private void AoMudarOCaminho(object sender, TextChangedEventArgs e) => Alterado?.Invoke(this, EventArgs.Empty);

    private void EscolherPasta(object sender, RoutedEventArgs e)
    {
        var dialogo = new OpenFolderDialog { Title = "Escolha a raiz do ContextPath existente", Multiselect = false };
        if (dialogo.ShowDialog(Window.GetWindow(this)) == true)
        {
            CampoCaminho.Text = dialogo.FolderName;
        }

        CampoCaminho.Focus();
    }
}
