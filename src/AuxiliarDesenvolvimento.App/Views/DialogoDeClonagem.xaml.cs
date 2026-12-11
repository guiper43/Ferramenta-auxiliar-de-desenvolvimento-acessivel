using System.ComponentModel;
using System.IO;
using System.Windows;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.App.Servicos;
using Microsoft.Win32;

namespace AuxiliarDesenvolvimento.App.Views;

public partial class DialogoDeClonagem : Window
{
    private readonly IClonadorDeRepositorio clonador;
    private readonly IAnunciador anunciador;
    private CancellationTokenSource? cancelamento;
    private bool encerramentoPendente;

    public DialogoDeClonagem(IClonadorDeRepositorio clonador, IAnunciador anunciador)
    {
        InitializeComponent();
        this.clonador = clonador;
        this.anunciador = anunciador;
    }

    public string? PastaClonada { get; private set; }

    private void ProcurarPasta(object sender, RoutedEventArgs e)
    {
        var escolha = new OpenFolderDialog { Title = "Escolha a pasta que receberá o projeto", Multiselect = false };
        if (escolha.ShowDialog(this) != true)
        {
            return;
        }
        var nome = NomeOriginal.ExtrairDoRemoto(CampoEndereco.Text) ?? "repositorio";
        CampoDestino.Text = Path.Combine(escolha.FolderName, nome);
        CampoDestino.Focus();
        CampoDestino.SelectAll();
    }

    private async void Clonar(object sender, RoutedEventArgs e)
    {
        if (cancelamento is not null || encerramentoPendente)
        {
            return;
        }
        var validacao = PedidoDeClonagem.Criar(CampoEndereco.Text, CampoDestino.Text);
        if (!validacao.Sucesso)
        {
            Informar(validacao.Mensagem);
            return;
        }
        var pedido = validacao.Valor!;
        using var operacao = new CancellationTokenSource();
        cancelamento = operacao;
        Campos.IsEnabled = false;
        BotaoClonar.IsEnabled = false;
        BotaoCancelar.Content = "Cancelar clonagem";
        BotaoCancelar.Focus();
        Informar("Clonando o repositório. Aguarde ou use Cancelar clonagem. A autenticação do Git pode abrir uma janela própria.");
        try
        {
            await clonador.ClonarAsync(pedido, operacao.Token);
            operacao.Token.ThrowIfCancellationRequested();
            PastaClonada = pedido.Destino;
        }
        catch (OperationCanceledException)
        {
            Informar($"Clonagem cancelada. Se houver arquivos parciais em {pedido.Destino}, eles foram preservados. Escolha outra pasta para tentar novamente.");
        }
        catch (FalhaDeOperacaoException falha)
        {
            encerramentoPendente = falha is Aplicacao.ControleDeVersao.GitAindaEmExecucaoException;
            Informar($"{falha.Message} Se houver arquivos em {pedido.Destino}, eles foram preservados.");
        }
        catch (Exception falha) when (falha is IOException or UnauthorizedAccessException)
        {
            Informar($"Não foi possível clonar na pasta de destino. {falha.Message}");
        }
        finally
        {
            cancelamento = null;
            Campos.IsEnabled = !encerramentoPendente;
            BotaoClonar.IsEnabled = !encerramentoPendente;
            BotaoCancelar.IsEnabled = true;
            BotaoCancelar.Content = "Fechar";
        }
        if (PastaClonada is not null)
        {
            DialogResult = true;
        }
    }

    private void Cancelar(object sender, RoutedEventArgs e)
    {
        if (cancelamento is null)
        {
            Close();
            return;
        }
        PedirCancelamento();
    }

    private void AoFechar(object? sender, CancelEventArgs e)
    {
        if (cancelamento is null)
        {
            return;
        }
        e.Cancel = true;
        PedirCancelamento();
    }

    private void PedirCancelamento()
    {
        if (cancelamento is not { IsCancellationRequested: false } operacao)
        {
            return;
        }
        operacao.Cancel();
        BotaoCancelar.IsEnabled = false;
        CampoSituacao.Focus();
        Informar("Cancelando a clonagem. Aguarde o encerramento do Git; depois use Fechar para sair.");
    }

    private void Informar(string mensagem)
    {
        CampoSituacao.Text = mensagem;
        anunciador.Anunciar(mensagem);
    }
}
