using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using AuxiliarDesenvolvimento.Aplicacao.Aplicacoes;

namespace AuxiliarDesenvolvimento.App.Views;

public partial class DialogoDeVariaveisDeAmbiente : Window
{
    private readonly ObservableCollection<ItemDeVariavel> itens;
    private string? anuncioPendente;
    private readonly Stack<(int Indice, ItemDeVariavel Item)> removidas = new();

    public DialogoDeVariaveisDeAmbiente(string nomeDoRepositorio, IReadOnlyList<VariavelDeAmbiente> atuais)
    {
        InitializeComponent();
        Title = $"Variáveis de ambiente de {nomeDoRepositorio}";
        itens = [.. atuais.Select(variavel => new ItemDeVariavel(variavel))];
        Lista.ItemsSource = itens;
        Estado.Text = DescreverLista();
        Loaded += (_, _) =>
        {
            if (itens.Count > 0)
            {
                FocarItem(0);
            }
            else
            {
                CampoNome.Focus();
            }
        };
    }

    public IReadOnlyList<VariavelDeAmbiente>? Variaveis { get; private set; }

    private void AoSelecionar(object sender, SelectionChangedEventArgs e)
    {
        if (Lista.SelectedItem is not ItemDeVariavel item)
        {
            return;
        }

        CampoNome.Text = item.Variavel.Nome;
        CampoValor.Text = item.Variavel.Valor ?? string.Empty;
    }

    private void AoPressionarTeclaNoCampo(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        e.Handled = true;
        Adicionar();
    }

    private void AoAdicionar(object sender, RoutedEventArgs e) => Adicionar();

    private bool Adicionar()
    {
        var nome = CampoNome.Text.Trim();
        var variavel = new VariavelDeAmbiente(nome, CampoValor.Text);
        if (VariavelDeAmbiente.Validar([variavel]) is { } erro)
        {
            Avisar(erro, CampoNome);
            return false;
        }

        var indice = IndiceDe(nome);
        if (indice >= 0 && !itens[indice].Variavel.Disponivel && CampoValor.Text.Length == 0)
        {
            Avisar($"O valor de {itens[indice].Variavel.Nome} não pôde ser lido neste usuário do Windows. Digite o novo valor ou use Remover.", CampoValor);
            return false;
        }

        if (indice >= 0)
        {
            itens[indice] = new ItemDeVariavel(variavel);
        }
        else
        {
            itens.Add(new ItemDeVariavel(variavel));
        }

        CampoNome.Clear();
        CampoValor.Clear();
        Lista.SelectedIndex = -1;
        Avisar($"{nome} {(indice >= 0 ? "atualizada" : "adicionada")}. {DescreverLista()}", CampoNome);
        return true;
    }

    private void AoRemover(object sender, RoutedEventArgs e)
    {
        var nome = CampoNome.Text.Trim();
        var indice = IndiceDe(nome);
        if (indice < 0)
        {
            Avisar(string.IsNullOrEmpty(nome)
                ? "Selecione na lista a variável a remover."
                : $"A variável {nome} não está na lista.", CampoNome);
            return;
        }

        removidas.Push((indice, itens[indice]));
        itens.RemoveAt(indice);
        CampoNome.Clear();
        CampoValor.Clear();
        var mensagem = $"{nome} removida. Ctrl+Z desfaz. {DescreverLista()}";
        if (itens.Count > 0)
        {
            FocarItem(Math.Min(indice, itens.Count - 1));
            Avisar(mensagem, null);
        }
        else
        {
            Avisar(mensagem, CampoNome);
        }
    }

    private void AoPressionarTecla(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Z || Keyboard.Modifiers != ModifierKeys.Control || Keyboard.FocusedElement is TextBox { CanUndo: true })
        {
            return;
        }

        e.Handled = true;
        if (!e.IsRepeat)
        {
            DesfazerRemocao();
        }
    }

    private void DesfazerRemocao()
    {
        if (!removidas.TryPeek(out var removida))
        {
            Avisar("Não há remoção para desfazer.", null);
            return;
        }

        if ((CampoNome.Text.Length > 0 || CampoValor.Text.Length > 0) && !CamposJaAplicados())
        {
            Avisar("Aplique ou limpe os campos da variável em edição antes de desfazer a remoção.", null);
            return;
        }

        var nome = removida.Item.Variavel.Nome;
        if (IndiceDe(nome) >= 0)
        {
            removidas.Pop();
            Avisar($"{nome} já está na lista de novo. A remoção não foi desfeita.", null);
            return;
        }

        var indice = Math.Min(removida.Indice, itens.Count);
        itens.Insert(indice, removida.Item);
        removidas.Pop();
        FocarItem(indice);
        Avisar($"{nome} restaurada. {DescreverLista()}", null);
    }

    private void AoSalvar(object sender, RoutedEventArgs e)
    {
        if (CampoNome.Text.Trim().Length > 0 && !CamposJaAplicados() && !Adicionar())
        {
            return;
        }

        var variaveis = itens.Select(item => item.Variavel).ToList();
        if (VariavelDeAmbiente.Validar(variaveis) is { } erro)
        {
            var problema = variaveis.FindIndex(variavel => !variavel.Disponivel);
            FocarItem(Math.Max(problema, 0));
            Avisar(erro, null);
            return;
        }

        Variaveis = variaveis;
        DialogResult = true;
    }

    private bool CamposJaAplicados()
    {
        var indice = IndiceDe(CampoNome.Text.Trim());
        if (indice < 0)
        {
            return false;
        }

        var aplicada = itens[indice].Variavel;
        return string.Equals(aplicada.Nome, CampoNome.Text.Trim(), StringComparison.Ordinal) &&
            (aplicada.Valor == CampoValor.Text || !aplicada.Disponivel && CampoValor.Text.Length == 0);
    }

    private int IndiceDe(string nome)
    {
        for (var indice = 0; indice < itens.Count; indice++)
        {
            if (string.Equals(itens[indice].Variavel.Nome, nome, StringComparison.OrdinalIgnoreCase))
            {
                return indice;
            }
        }

        return -1;
    }

    private void FocarItem(int indice)
    {
        Lista.SelectedIndex = indice;
        Lista.ScrollIntoView(Lista.SelectedItem);
        Lista.UpdateLayout();
        if (Lista.ItemContainerGenerator.ContainerFromIndex(indice) is ListBoxItem item)
        {
            item.Focus();
        }
        else
        {
            Lista.Focus();
        }
    }

    private string DescreverLista() => itens.Count == 0
        ? "Nenhuma variável de ambiente."
        : $"{VariavelDeAmbiente.Descrever(itens.Count)} na lista.";

    private void Avisar(string mensagem, IInputElement? proximoFoco)
    {
        Estado.Text = mensagem;
        proximoFoco?.Focus();
        var agendado = anuncioPendente is not null;
        anuncioPendente = mensagem;
        if (!agendado)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, AnunciarPendente);
        }
    }

    private void AnunciarPendente()
    {
        var mensagem = anuncioPendente;
        anuncioPendente = null;
        if (mensagem is null || !IsVisible)
        {
            return;
        }

        var peer = UIElementAutomationPeer.FromElement(this) ?? UIElementAutomationPeer.CreatePeerForElement(this);
        peer?.RaiseNotificationEvent(
            AutomationNotificationKind.ActionCompleted,
            AutomationNotificationProcessing.ImportantMostRecent,
            mensagem,
            "fadda-variaveis-de-ambiente");
    }

    private sealed record ItemDeVariavel(VariavelDeAmbiente Variavel)
    {
        public string Descricao => Variavel.Disponivel
            ? Variavel.Nome
            : $"{Variavel.Nome}, valor indisponível neste usuário do Windows";
    }
}
