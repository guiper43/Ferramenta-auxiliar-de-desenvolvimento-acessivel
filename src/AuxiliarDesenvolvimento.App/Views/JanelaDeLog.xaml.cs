using System.Windows;
using System.Windows.Automation;
using System.Windows.Threading;
using AuxiliarDesenvolvimento.Aplicacao.Execucoes;

namespace AuxiliarDesenvolvimento.App.Views;

public partial class JanelaDeLog : Window
{
    private readonly Execucao execucao;

    public JanelaDeLog(Execucao execucao)
    {
        InitializeComponent();
        this.execucao = execucao;
        Title = $"Log do {execucao.Descricao}";
        AutomationProperties.SetName(CampoLog, Title);
        CampoLog.Text = string.Join(Environment.NewLine, execucao.Linhas.Select(linha => linha.Texto));
        AtualizarMensagemFinal();
        execucao.LinhaRecebida += AcrescentarLinha;
        Closed += (_, _) => execucao.LinhaRecebida -= AcrescentarLinha;
    }

    public void AtualizarMensagemFinal()
    {
        CampoMensagemFinal.Text = execucao.EmExecucao ? "Em execução. O log é atualizado sem mover o cursor." : execucao.Resumo.MensagemFinal;
        BotaoIrParaCausa.IsEnabled = execucao.Resumo.LinhaDaCausa is not null;
    }

    private void AcrescentarLinha(object? sender, LinhaDeSaida linha)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            CampoLog.AppendText(CampoLog.Text.Length == 0 ? linha.Texto : Environment.NewLine + linha.Texto));
    }

    private void Voltar(object sender, RoutedEventArgs e) => Close();

    private void IrParaCausa(object sender, RoutedEventArgs e)
    {
        if (execucao.Resumo.LinhaDaCausa is not { } linha || linha > CampoLog.LineCount)
        {
            return;
        }

        CampoLog.CaretIndex = CampoLog.GetCharacterIndexFromLineIndex(linha - 1);
        CampoLog.ScrollToLine(linha - 1);
        CampoLog.Focus();
    }
}
