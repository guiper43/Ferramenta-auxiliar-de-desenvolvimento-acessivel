using System.Windows;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.App.Views;
using Microsoft.Win32;

namespace AuxiliarDesenvolvimento.App.Servicos;

public interface IDialogos
{
    string? EscolherPasta(string titulo);

    string? ConfirmarCadastro(PropostaDeCadastro proposta, Func<string, Resultado<string>> calcularDestino);

    bool Confirmar(string titulo, string mensagem);
}

public sealed class DialogosWpf : IDialogos
{
    public string? EscolherPasta(string titulo)
    {
        var dialogo = new OpenFolderDialog { Title = titulo, Multiselect = false };
        return dialogo.ShowDialog(JanelaAtiva()) == true ? dialogo.FolderName : null;
    }

    public string? ConfirmarCadastro(PropostaDeCadastro proposta, Func<string, Resultado<string>> calcularDestino)
    {
        var dialogo = new DialogoDeCadastro(proposta, calcularDestino) { Owner = JanelaAtiva() };
        return dialogo.ShowDialog() == true ? dialogo.NomeEscolhido : null;
    }

    public bool Confirmar(string titulo, string mensagem) =>
        MessageBox.Show(JanelaAtiva(), mensagem, titulo, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No)
            == MessageBoxResult.Yes;

    private static Window JanelaAtiva() =>
        Application.Current.Windows.OfType<Window>().FirstOrDefault(janela => janela.IsActive) ?? Application.Current.MainWindow!;
}
