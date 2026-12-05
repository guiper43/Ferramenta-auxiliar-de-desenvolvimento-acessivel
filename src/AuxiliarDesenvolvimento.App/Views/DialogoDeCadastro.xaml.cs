using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.App.Views;

public partial class DialogoDeCadastro : Window
{
    private readonly PropostaDeCadastro proposta;
    private readonly Func<string, string?, Resultado<string>> calcularDestino;
    private int consulta;
    private bool salvando;

    public DialogoDeCadastro(PropostaDeCadastro proposta, Func<string, string?, Resultado<string>> calcularDestino)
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

    public EscolhaDoCadastro? Escolha { get; private set; }

    private async void AtualizarDestino(object? sender, EventArgs? e)
    {
        var numero = ++consulta;
        var destino = await CalcularAsync();
        if (numero != consulta)
        {
            return;
        }

        CampoDestino.Text = destino.Valor ?? string.Empty;
        var situacao = destino.Sucesso ? "Pronto para salvar." : destino.Mensagem;
        CampoSituacao.Text = proposta.Origem.DescreverAviso() is { } aviso ? $"{situacao} {aviso}" : situacao;
    }

    private Task<Resultado<string>> CalcularAsync()
    {
        var nome = CampoNome.Text;
        var caminho = Seletor.CaminhoExistente;
        return Task.Run(() => calcularDestino(nome, caminho));
    }

    private async void Salvar(object sender, RoutedEventArgs e)
    {
        if (salvando)
        {
            return;
        }

        salvando = true;
        try
        {
            await SalvarAsync();
        }
        finally
        {
            salvando = false;
        }
    }

    private async Task SalvarAsync()
    {
        var numero = consulta;
        var nome = CampoNome.Text;
        var caminho = Seletor.CaminhoExistente;
        var destino = await CalcularAsync();
        if (!IsVisible)
        {
            return;
        }

        if (numero != consulta)
        {
            MessageBox.Show(this, DialogoDeContextPath.CamposAlterados, "Não foi possível salvar", MessageBoxButton.OK, MessageBoxImage.Information);
            CampoNome.Focus();
            return;
        }

        if (!destino.Sucesso)
        {
            MessageBox.Show(this, destino.Mensagem, "Não foi possível salvar", MessageBoxButton.OK, MessageBoxImage.Warning);
            if (Seletor.UsaExistente && NomeOriginal.EhValido(CampoNome.Text))
            {
                Seletor.FocarNoPrimeiroCampoAfetado();
            }
            else
            {
                CampoNome.Focus();
            }

            return;
        }

        Escolha = new EscolhaDoCadastro(nome, caminho);
        DialogResult = true;
    }
}

public sealed record EscolhaDoCadastro(string NomeOriginal, string? CaminhoExistente);
