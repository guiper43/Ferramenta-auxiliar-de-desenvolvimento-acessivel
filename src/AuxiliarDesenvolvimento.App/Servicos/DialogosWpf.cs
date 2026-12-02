using System.Windows;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Execucoes;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.App.Views;
using Microsoft.Win32;

namespace AuxiliarDesenvolvimento.App.Servicos;

public interface IDialogos
{
    string? EscolherPasta(string titulo);

    string? EscolherScript(string titulo);

    string? ConfirmarCadastro(PropostaDeCadastro proposta, Func<string, Resultado<string>> calcularDestino);

    string? PedirTexto(string titulo, string rotulo, string? valorInicial, string ajuda);

    bool Confirmar(string titulo, string mensagem);

    void MostrarLog(Execucao execucao);
}

public sealed class DialogosWpf : IDialogos
{
    private readonly Dictionary<Execucao, JanelaDeLog> logsAbertos = [];

    public DialogosWpf(CentralDeExecucoes central)
    {
        central.ExecucaoConcluida += (_, execucao) =>
        {
            if (logsAbertos.TryGetValue(execucao, out var janela))
            {
                janela.AtualizarMensagemFinal();
            }
        };
    }

    public string? EscolherPasta(string titulo)
    {
        var dialogo = new OpenFolderDialog { Title = titulo, Multiselect = false };
        return dialogo.ShowDialog(JanelaAtiva()) == true ? dialogo.FolderName : null;
    }

    public string? EscolherScript(string titulo)
    {
        var dialogo = new OpenFileDialog { Title = titulo, Filter = "Script do PowerShell (*.ps1)|*.ps1", CheckFileExists = true };
        return dialogo.ShowDialog(JanelaAtiva()) == true ? dialogo.FileName : null;
    }

    public string? ConfirmarCadastro(PropostaDeCadastro proposta, Func<string, Resultado<string>> calcularDestino)
    {
        var dialogo = new DialogoDeCadastro(proposta, calcularDestino) { Owner = JanelaAtiva() };
        return dialogo.ShowDialog() == true ? dialogo.NomeEscolhido : null;
    }

    public string? PedirTexto(string titulo, string rotulo, string? valorInicial, string ajuda)
    {
        var dialogo = new DialogoDeTexto(titulo, rotulo, valorInicial, ajuda) { Owner = JanelaAtiva() };
        return dialogo.ShowDialog() == true ? dialogo.Texto : null;
    }

    public bool Confirmar(string titulo, string mensagem) =>
        MessageBox.Show(JanelaAtiva(), mensagem, titulo, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No)
            == MessageBoxResult.Yes;

    public void MostrarLog(Execucao execucao)
    {
        if (logsAbertos.TryGetValue(execucao, out var aberta))
        {
            aberta.Activate();
            return;
        }

        var janela = new JanelaDeLog(execucao) { Owner = Application.Current.MainWindow };
        logsAbertos[execucao] = janela;
        janela.Closed += (_, _) =>
        {
            logsAbertos.Remove(execucao);
            (Application.Current.MainWindow as MainWindow)?.FocarRepositorioSelecionado();
        };
        janela.Show();
    }

    private static Window JanelaAtiva() =>
        Application.Current.Windows.OfType<Window>().FirstOrDefault(janela => janela.IsActive) ?? Application.Current.MainWindow!;
}
