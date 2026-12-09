using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace AuxiliarDesenvolvimento.App.Views;

public partial class DialogoDeEscolha : Window
{
    public DialogoDeEscolha(string titulo, string mensagem, IReadOnlyList<string> opcoes)
    {
        InitializeComponent();
        Title = titulo;
        CampoMensagem.Text = mensagem;
        AutomationProperties.SetName(CampoMensagem, titulo);
        for (var indice = 0; indice < opcoes.Count; indice++)
        {
            var escolha = indice;
            var botao = CriarBotao(opcoes[indice], mensagem);
            botao.IsDefault = indice == 0;
            botao.Click += (_, _) =>
            {
                Escolhida = escolha;
                DialogResult = true;
            };
            Opcoes.Children.Add(botao);
        }

        var cancelar = CriarBotao("_Cancelar", mensagem);
        cancelar.IsCancel = true;
        Opcoes.Children.Add(cancelar);

        Loaded += (_, _) => (Opcoes.Children[0] as Button)?.Focus();
    }

    public int? Escolhida { get; private set; }

    private static Button CriarBotao(string texto, string mensagem)
    {
        var botao = new Button
        {
            Content = texto,
            MinWidth = 100,
            Padding = new Thickness(10, 4, 10, 4),
            Margin = new Thickness(8, 0, 0, 8),
        };
        AutomationProperties.SetHelpText(botao, mensagem);
        return botao;
    }
}
