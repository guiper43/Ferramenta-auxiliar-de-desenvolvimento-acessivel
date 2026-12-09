using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

namespace AuxiliarDesenvolvimento.App.Views;

public partial class DialogoDeEstruturaJava : Window
{
    public const string MensagemDePesquisaPendente = "Aguarde a pesquisa terminar para navegar.";
    public const string MensagemDeEstruturaIndisponivel =
        "Não foi possível obter a estrutura atual. Altere a pesquisa para tentar de novo, ou feche e abra novamente com Ctrl+F12.";

    private readonly Func<string, CancellationToken, Task<MensagemDoEditor?>> consultar;
    private CancellationTokenSource? consultaPendente;
    private int consultaAtual;
    private bool encerrado;

    public DialogoDeEstruturaJava(Func<string, CancellationToken, Task<MensagemDoEditor?>> consultar)
    {
        this.consultar = consultar;
        InitializeComponent();
        Loaded += (_, _) =>
        {
            Keyboard.Focus(CampoFiltro);
            Atualizar();
        };
        Closed += (_, _) =>
        {
            encerrado = true;
            consultaPendente?.Cancel();
        };
    }

    public DeclaracaoJava? Escolhida { get; private set; }
    public MensagemDoEditor? Resultado { get; private set; }
    public bool PesquisaPendente => consultaPendente is not null;

    private void AoAlterarFiltro(object sender, RoutedEventArgs e)
    {
        if (IsLoaded)
        {
            Atualizar();
        }
    }

    private async void Atualizar()
    {
        consultaPendente?.Cancel();
        using var cancelamento = new CancellationTokenSource();
        consultaPendente = cancelamento;
        var consulta = ++consultaAtual;
        var filtro = CampoFiltro.Text;
        Resultado = null;
        Lista.ItemsSource = null;
        BotaoNavegar.IsEnabled = false;
        DefinirEstado("Analisando estrutura Java…");
        try
        {
            await Task.Delay(150, cancelamento.Token);
            var resultado = await consultar(filtro, cancelamento.Token);
            if (encerrado || cancelamento.IsCancellationRequested)
            {
                return;
            }

            Resultado = resultado;
            if (resultado?.Situacao != "pronta")
            {
                AnunciarResultado(consulta, resultado?.Situacao == "linguagemNaoSuportada"
                    ? "Estrutura disponível somente para arquivos Java."
                    : MensagemDeEstruturaIndisponivel);
                return;
            }

            var itens = resultado.Itens!;
            Lista.ItemsSource = itens;
            Lista.SelectedItem = itens.FirstOrDefault(item => item.Id == resultado.IdAtual) ?? itens.FirstOrDefault();
            if (Lista.SelectedItem is { } selecionado)
            {
                Lista.ScrollIntoView(selecionado);
            }
            BotaoNavegar.IsEnabled = itens.Count > 0;
            AnunciarResultado(consulta, DescreverResultado(itens.Count, resultado.Total ?? itens.Count, string.IsNullOrWhiteSpace(filtro))
                + (resultado.Parcial == true ? " Estrutura parcial: há erros de sintaxe no arquivo." : string.Empty));
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (ReferenceEquals(consultaPendente, cancelamento))
            {
                consultaPendente = null;
            }
        }
    }

    private static string DescreverResultado(int exibidos, int total, bool semFiltro) =>
        exibidos == 0 ? "Nenhuma declaração encontrada."
        : total <= exibidos ? $"{exibidos} declarações encontradas."
        : semFiltro ? $"Mostrando {exibidos} de {total} declarações, incluindo a declaração atual quando reconhecida. Digite parte do nome para pesquisar no índice completo."
        : $"Mostrando {exibidos} de {total} declarações encontradas. Refine a pesquisa para reduzir os resultados.";

    private void AnunciarResultado(int consulta, string mensagem)
    {
        DefinirEstado(mensagem);
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
        {
            if (!encerrado && consulta == consultaAtual)
            {
                Anunciar();
            }
        });
    }

    private void DefinirEstado(string mensagem)
    {
        Estado.Text = mensagem;
        AutomationProperties.SetHelpText(Lista, mensagem);
    }

    private void Anunciar()
    {
        var peer = UIElementAutomationPeer.FromElement(Estado) ?? UIElementAutomationPeer.CreatePeerForElement(Estado);
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private void AoPressionarTeclaNaJanela(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || !PesquisaPendente || e.OriginalSource is ButtonBase)
        {
            return;
        }
        e.Handled = true;
        DefinirEstado(MensagemDePesquisaPendente);
        Anunciar();
    }

    private void AoPressionarTeclaNoFiltro(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Down || Lista.SelectedItem is null)
        {
            return;
        }
        e.Handled = true;
        Lista.ScrollIntoView(Lista.SelectedItem);
        Lista.UpdateLayout();
        (Lista.ItemContainerGenerator.ContainerFromItem(Lista.SelectedItem) as UIElement)?.Focus();
    }

    private void Escolher(object sender, RoutedEventArgs e)
    {
        if (!PesquisaPendente && Resultado?.Situacao == "pronta" && Lista.SelectedItem is DeclaracaoJava alvo)
        {
            Escolhida = alvo;
            DialogResult = true;
        }
    }
}
