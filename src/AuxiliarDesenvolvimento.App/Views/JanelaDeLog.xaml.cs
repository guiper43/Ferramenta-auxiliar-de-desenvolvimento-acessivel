using System.Windows;
using System.Windows.Automation;
using System.Windows.Threading;
using AuxiliarDesenvolvimento.Aplicacao.Execucoes;

namespace AuxiliarDesenvolvimento.App.Views;

public partial class JanelaDeLog : Window
{
    private readonly Execucao execucao;
    private int linhasExibidas;
    private int atualizacaoAgendada;
    private bool fechada;

    public JanelaDeLog(Execucao execucao)
    {
        InitializeComponent();
        this.execucao = execucao;
        Title = $"Log do {execucao.Descricao}";
        AutomationProperties.SetName(CampoLog, Title);
        execucao.LinhaRecebida += AgendarAtualizacao;
        AtualizarMensagemFinal();
        Closed += (_, _) =>
        {
            fechada = true;
            execucao.LinhaRecebida -= AgendarAtualizacao;
        };
    }

    public void AtualizarMensagemFinal()
    {
        AcrescentarLinhasDisponiveis();
        CampoMensagemFinal.Text = execucao.EmExecucao ? "Em execução. O log é atualizado sem mover o cursor." : execucao.Resumo.MensagemFinal;
        BotaoIrParaCausa.IsEnabled = execucao.Resumo.LinhaDaCausa is not null;
    }

    private void AgendarAtualizacao(object? sender, LinhaDeSaida linha)
    {
        if (Interlocked.Exchange(ref atualizacaoAgendada, 1) == 0)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Background, AcrescentarLinhasDisponiveis);
        }
    }

    private void AcrescentarLinhasDisponiveis()
    {
        Interlocked.Exchange(ref atualizacaoAgendada, 0);
        if (fechada)
        {
            return;
        }

        var novasLinhas = execucao.LerLinhasAPartirDe(linhasExibidas);
        if (novasLinhas.Count == 0)
        {
            return;
        }

        var separador = linhasExibidas == 0 ? string.Empty : Environment.NewLine;
        CampoLog.AppendText(separador + string.Join(Environment.NewLine, novasLinhas.Select(linha => linha.Texto)));
        linhasExibidas += novasLinhas.Count;
    }

    private void Fechar(object sender, RoutedEventArgs e) => Close();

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
