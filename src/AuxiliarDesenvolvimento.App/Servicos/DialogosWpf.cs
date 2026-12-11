using System.Windows;
using AuxiliarDesenvolvimento.Aplicacao.Aplicacoes;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Builds;
using AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;
using AuxiliarDesenvolvimento.Aplicacao.Execucoes;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.App.Views;
using Microsoft.Win32;

namespace AuxiliarDesenvolvimento.App.Servicos;

public interface IDialogos
{
    string? EscolherPasta(string titulo);

    string? ClonarRepositorio();

    string? EscolherScript(string titulo);

    EscolhaDoCadastro? ConfirmarCadastro(PropostaDeCadastro proposta, Func<string, string?, Resultado<string>> calcularDestino);

    EscolhaDeContextPath? ConfigurarContextPath(string nomeDoRepositorio, string? caminhoAtual, Func<string?, Resultado<string>> avaliar);

    ClasseDeTeste? EscolherClasseDeTeste(string nomeDoRepositorio, IReadOnlyList<ClasseDeTeste> classes);

    string? EscolherArquivo(string nomeDoRepositorio, IReadOnlyList<string> arquivos);

    int? EscolherLinha(int totalDeLinhas, int linhaAtual);

    IReadOnlyList<VariavelDeAmbiente>? EditarVariaveisDeAmbiente(string nomeDoRepositorio, IReadOnlyList<VariavelDeAmbiente> atuais);

    bool Confirmar(string titulo, string mensagem);

    int? Escolher(string titulo, string mensagem, IReadOnlyList<string> opcoes);

    string? PedirTexto(string titulo, string explicacao, string rotulo, string inicial, Func<string, string?> validar);

    void MostrarLog(Execucao execucao);

    void MostrarDiferencas(string titulo, DiferencaLegivel diferenca);
}

public sealed class DialogosWpf : IDialogos
{
    private readonly Dictionary<Execucao, JanelaDeLog> logsAbertos = [];
    private readonly IAnunciador anunciador;
    private readonly IClonadorDeRepositorio clonador;

    public DialogosWpf(CentralDeExecucoes central, IAnunciador anunciador, IClonadorDeRepositorio clonador)
    {
        this.anunciador = anunciador;
        this.clonador = clonador;
        central.ExecucaoConcluida += (_, execucao) =>
        {
            if (logsAbertos.TryGetValue(execucao, out var janela))
            {
                janela.AtualizarMensagemFinal();
            }
        };
    }

    public string? ClonarRepositorio()
    {
        var dialogo = new DialogoDeClonagem(clonador, anunciador) { Owner = JanelaAtiva() };
        return dialogo.ShowDialog() == true ? dialogo.PastaClonada : null;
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

    public EscolhaDoCadastro? ConfirmarCadastro(PropostaDeCadastro proposta, Func<string, string?, Resultado<string>> calcularDestino)
    {
        var dialogo = new DialogoDeCadastro(proposta, calcularDestino) { Owner = JanelaAtiva() };
        return dialogo.ShowDialog() == true ? dialogo.Escolha : null;
    }

    public EscolhaDeContextPath? ConfigurarContextPath(string nomeDoRepositorio, string? caminhoAtual, Func<string?, Resultado<string>> avaliar)
    {
        var dialogo = new DialogoDeContextPath(nomeDoRepositorio, caminhoAtual, avaliar) { Owner = JanelaAtiva() };
        return dialogo.ShowDialog() == true ? dialogo.Escolha : null;
    }

    public IReadOnlyList<VariavelDeAmbiente>? EditarVariaveisDeAmbiente(string nomeDoRepositorio, IReadOnlyList<VariavelDeAmbiente> atuais)
    {
        var dialogo = new DialogoDeVariaveisDeAmbiente(nomeDoRepositorio, atuais) { Owner = JanelaAtiva() };
        return dialogo.ShowDialog() == true ? dialogo.Variaveis : null;
    }

    public ClasseDeTeste? EscolherClasseDeTeste(string nomeDoRepositorio, IReadOnlyList<ClasseDeTeste> classes)
    {
        var dialogo = new DialogoDeClasseDeTeste(nomeDoRepositorio, classes) { Owner = JanelaAtiva() };
        return dialogo.ShowDialog() == true ? dialogo.ClasseEscolhida : null;
    }

    public string? EscolherArquivo(string nomeDoRepositorio, IReadOnlyList<string> arquivos)
    {
        var dialogo = new DialogoDeBuscaDeArquivo(nomeDoRepositorio, arquivos) { Owner = JanelaAtiva() };
        return dialogo.ShowDialog() == true ? dialogo.ArquivoEscolhido : null;
    }

    public int? EscolherLinha(int totalDeLinhas, int linhaAtual)
    {
        var dialogo = new DialogoIrParaLinha(totalDeLinhas, linhaAtual) { Owner = JanelaAtiva() };
        return dialogo.ShowDialog() == true ? dialogo.LinhaEscolhida : null;
    }

    public bool Confirmar(string titulo, string mensagem) =>
        MessageBox.Show(JanelaAtiva(), mensagem, titulo, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No)
            == MessageBoxResult.Yes;

    public int? Escolher(string titulo, string mensagem, IReadOnlyList<string> opcoes)
    {
        var dialogo = new DialogoDeEscolha(titulo, mensagem, opcoes) { Owner = JanelaAtiva() };
        return dialogo.ShowDialog() == true ? dialogo.Escolhida : null;
    }

    public string? PedirTexto(string titulo, string explicacao, string rotulo, string inicial, Func<string, string?> validar)
    {
        var dialogo = new DialogoDeTexto(titulo, explicacao, rotulo, inicial, validar) { Owner = JanelaAtiva() };
        return dialogo.ShowDialog() == true ? dialogo.Texto : null;
    }

    public void MostrarLog(Execucao execucao)
    {
        if (logsAbertos.TryGetValue(execucao, out var aberta))
        {
            aberta.Activate();
            return;
        }

        var janela = new JanelaDeLog(execucao) { Owner = Application.Current.MainWindow };
        logsAbertos[execucao] = janela;
        janela.Closed += (_, _) => logsAbertos.Remove(execucao);
        janela.Show();
    }

    public void MostrarDiferencas(string titulo, DiferencaLegivel diferenca)
    {
        var janela = new JanelaDeDiferencas(titulo, diferenca, anunciador) { Owner = JanelaAtiva() };
        janela.ShowDialog();
    }

    private static Window JanelaAtiva() =>
        Application.Current.Windows.OfType<Window>().FirstOrDefault(janela => janela.IsActive) ?? Application.Current.MainWindow!;
}
