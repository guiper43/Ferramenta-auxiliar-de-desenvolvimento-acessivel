using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;
using AuxiliarDesenvolvimento.App.Servicos;

namespace AuxiliarDesenvolvimento.App.Views;

public partial class JanelaDeDiferencas : Window
{
    private readonly DiferencaLegivel diferenca;
    private readonly IAnunciador anunciador;
    private bool navegou;

    public JanelaDeDiferencas(string titulo, DiferencaLegivel diferenca, IAnunciador anunciador)
    {
        InitializeComponent();
        this.diferenca = diferenca;
        this.anunciador = anunciador;
        Title = titulo;
        CampoResumo.Text = diferenca.Resumo;
        CampoDiferencas.Text = diferenca.Texto;
        AutomationProperties.SetName(CampoDiferencas, titulo);
        var navegacao = diferenca.Trechos.Count > 0 ? " F7 vai ao próximo trecho e Shift+F7 ao anterior." : string.Empty;
        AutomationProperties.SetHelpText(CampoDiferencas, $"{diferenca.Resumo}{navegacao} Escape fecha.");
        BotaoTrechoAnterior.IsEnabled = diferenca.Trechos.Count > 0;
        BotaoProximoTrecho.IsEnabled = diferenca.Trechos.Count > 0;
    }

    private void AoPressionarTecla(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.F7 || Keyboard.Modifiers is not (ModifierKeys.None or ModifierKeys.Shift))
        {
            return;
        }

        IrAoTrecho(Keyboard.Modifiers == ModifierKeys.Shift ? -1 : 1);
        e.Handled = true;
    }

    private void IrAoProximoTrecho(object sender, RoutedEventArgs e) => IrAoTrecho(1);

    private void IrAoTrechoAnterior(object sender, RoutedEventArgs e) => IrAoTrecho(-1);

    private void IrAoTrecho(int direcao)
    {
        if (diferenca.Trechos.Count == 0)
        {
            anunciador.Anunciar("Não há trechos alterados.");
            return;
        }

        var linhaAtual = CampoDiferencas.GetLineIndexFromCharacterIndex(CampoDiferencas.CaretIndex) + 1;
        var trecho = direcao > 0
            ? diferenca.Trechos.FirstOrDefault(candidato => candidato.Linha > linhaAtual || (!navegou && candidato.Linha == linhaAtual))
            : diferenca.Trechos.LastOrDefault(candidato => candidato.Linha < linhaAtual);
        if (trecho is null)
        {
            anunciador.Anunciar(direcao > 0 ? "Não há trecho depois deste." : "Não há trecho antes deste.");
            return;
        }

        navegou = true;
        var indice = Math.Min(trecho.Linha - 1, CampoDiferencas.LineCount - 1);
        CampoDiferencas.Focus();
        CampoDiferencas.CaretIndex = CampoDiferencas.GetCharacterIndexFromLineIndex(indice);
        CampoDiferencas.ScrollToLine(indice);
        anunciador.Anunciar(trecho.Descricao);
    }

    private void Fechar(object sender, RoutedEventArgs e) => Close();
}
