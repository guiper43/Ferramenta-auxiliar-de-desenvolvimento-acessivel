using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.App.Views;

public partial class DialogoDeCadastro : Window
{
    private readonly PropostaDeCadastro proposta;
    private readonly Func<string, Resultado<string>> calcularDestino;

    public DialogoDeCadastro(PropostaDeCadastro proposta, Func<string, Resultado<string>> calcularDestino)
    {
        InitializeComponent();
        this.proposta = proposta;
        this.calcularDestino = calcularDestino;
        CampoRaiz.Text = proposta.Raiz;
        var nomeDetectado = proposta.NomeDetectado is not null;
        RotuloNome.Content = nomeDetectado
            ? "_Nome original, detectado pelo remoto origin:"
            : "_Nome original, não informado pelo remoto origin. Digite o nome:";
        AutomationProperties.SetName(CampoNome, nomeDetectado ? "Nome original detectado" : "Nome original, digite o nome");
        AutomationProperties.SetHelpText(CampoNome, proposta.Origem.DescreverAviso() ?? "Confira o nome e pressione Enter para salvar.");
        CampoNome.Text = proposta.NomeDetectado ?? string.Empty;
        CampoNome.SelectAll();
        AtualizarDestino(this, null);
    }

    public string? NomeEscolhido { get; private set; }

    private void AtualizarDestino(object sender, TextChangedEventArgs? e)
    {
        var destino = calcularDestino(CampoNome.Text);
        CampoDestino.Text = destino.Valor ?? string.Empty;
        var situacao = destino.Sucesso ? "Pronto para salvar." : destino.Mensagem;
        CampoSituacao.Text = proposta.Origem.DescreverAviso() is { } aviso ? $"{situacao} {aviso}" : situacao;
    }

    private void Salvar(object sender, RoutedEventArgs e)
    {
        var destino = calcularDestino(CampoNome.Text);
        if (!destino.Sucesso)
        {
            MessageBox.Show(this, destino.Mensagem, "Não foi possível salvar", MessageBoxButton.OK, MessageBoxImage.Warning);
            CampoNome.Focus();
            return;
        }

        NomeEscolhido = CampoNome.Text;
        DialogResult = true;
    }
}
