using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;
using Microsoft.Web.WebView2.Core;

namespace AuxiliarDesenvolvimento.App.Editor.Views;

public partial class PainelMonacoWebView2 : UserControl
{
    private bool inicializacaoIniciada;
    private bool editorPronto;
    private bool encerrado;
    private ulong? navegacaoDaPagina;
    private bool tabMoveFoco = true;
    private string idDocumentoAtivo = string.Empty;
    private DocumentoEmMemoria? documentoPendente;
    private int ultimaLinha = 1;
    private int ultimaColuna = 1;
    private int totalDeLinhas = 1;
    private int tamanhoSelecao;

    public PainelMonacoWebView2()
    {
        InitializeComponent();
        CampoDiagnostico.Text = "Aguardando inicialização do ambiente Monaco + WebView2...";
    }

    public event EventHandler<(string IdDocumento, bool Modificado, int ComprimentoEmCaracteres)>? ConteudoAlterado;

    public event EventHandler<PosicaoTextual>? PosicaoAtualizada;

    public event EventHandler<bool>? ModoTabAlterado;

    public event EventHandler<string>? AtalhoReservadoAcionado;

    public event EventHandler<bool>? SaidaDeFocoSolicitada;

    public event EventHandler<string>? MensagemDeStatus;

    public event EventHandler<(string Operacao, double DuracaoMs, int ComprimentoEmCaracteres)>? MedicaoRegistrada;

    public DiagnosticoAmbienteMonaco? UltimoDiagnostico { get; private set; }

    public bool EditorPronto => editorPronto;

    public bool TabMoveFoco => tabMoveFoco;

    public int LinhaAtual => ultimaLinha;

    public int ColunaAtual => ultimaColuna;

    public int TotalDeLinhas => totalDeLinhas;

    public int TamanhoSelecao => tamanhoSelecao;

    public async Task InicializarAsync()
    {
        if (inicializacaoIniciada)
        {
            return;
        }

        inicializacaoIniciada = true;
        var pastaWwwroot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        var diagnostico = VerificadorDeRuntimeWebView2.Avaliar(
            () => CoreWebView2Environment.GetAvailableBrowserVersionString(),
            pastaWwwroot);
        UltimoDiagnostico = diagnostico;

        if (!diagnostico.Disponivel)
        {
            MostrarIndisponivel(diagnostico.Mensagem);
            MensagemDeStatus?.Invoke(this, diagnostico.Mensagem);
            return;
        }

        try
        {
            var pastaDados = Path.Combine(Path.GetTempPath(), "FADDA-Prototipo-Editor-WebView2");
            var ambiente = await CoreWebView2Environment.CreateAsync(null, pastaDados);
            if (encerrado)
            {
                return;
            }

            await NavegadorEditor.EnsureCoreWebView2Async(ambiente);
            if (encerrado)
            {
                return;
            }

            var core = NavegadorEditor.CoreWebView2;
            core.Settings.AreDefaultScriptDialogsEnabled = false;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.IsWebMessageEnabled = true;

            core.SetVirtualHostNameToFolderMapping(
                ProtocoloDaPonte.HostVirtual,
                pastaWwwroot,
                CoreWebView2HostResourceAccessKind.DenyCors);

            core.NavigationStarting += AoIniciarNavegacao;
            core.NavigationCompleted += AoConcluirNavegacao;
            core.NewWindowRequested += AoSolicitarNovaJanela;
            core.WebMessageReceived += AoReceberMensagemWeb;

            PainelIndisponivel.Visibility = Visibility.Collapsed;
            NavegadorEditor.Visibility = Visibility.Visible;
            NavegadorEditor.Source = new Uri($"{ProtocoloDaPonte.OrigemPermitida}/index.html");
        }
        catch (Exception ex)
        {
            var mensagem = $"Não foi possível inicializar o WebView2: {ex.Message}. O controle TextBox WPF continua disponível.";
            MostrarIndisponivel(mensagem);
            MensagemDeStatus?.Invoke(this, mensagem);
        }
    }

    public void CarregarDocumento(DocumentoEmMemoria documento, bool modoTabMoveFoco)
    {
        idDocumentoAtivo = documento.IdDocumento;
        tabMoveFoco = modoTabMoveFoco;
        documentoPendente = documento;

        if (!editorPronto)
        {
            return;
        }

        EnviarDocumentoAtual();
    }

    public void DefinirModoTab(bool modoTabMoveFoco)
    {
        tabMoveFoco = modoTabMoveFoco;
        EnviarMensagem(new MensagemParaEditor("definirModoTab", TabMoveFoco: modoTabMoveFoco));
    }

    public void FocarEditor()
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (encerrado)
            {
                return;
            }

            if (NavegadorEditor.Visibility == Visibility.Visible)
            {
                NavegadorEditor.Focus();
                EnviarMensagem(new MensagemParaEditor("focarEditor"));
            }
            else
            {
                CampoDiagnostico.Focus();
            }
        });
    }

    public void IrParaLinha(int numeroLinha)
    {
        if (!editorPronto)
        {
            return;
        }

        NavegadorEditor.Focus();
        EnviarMensagem(new MensagemParaEditor("irParaLinha", Linha: numeroLinha));
    }

    public void AbrirBusca(bool comSubstituicao)
    {
        if (!editorPronto)
        {
            return;
        }

        NavegadorEditor.Focus();
        EnviarMensagem(new MensagemParaEditor("abrirBusca", Substituir: comSubstituicao));
    }

    public void ExecutarAcao(string acao)
    {
        if (!editorPronto)
        {
            return;
        }

        EnviarMensagem(new MensagemParaEditor("executarAcao", Acao: acao));
    }

    public void Encerrar()
    {
        encerrado = true;
        if (NavegadorEditor.CoreWebView2 is { } core)
        {
            core.NavigationStarting -= AoIniciarNavegacao;
            core.NavigationCompleted -= AoConcluirNavegacao;
            core.NewWindowRequested -= AoSolicitarNovaJanela;
            core.WebMessageReceived -= AoReceberMensagemWeb;
        }

        NavegadorEditor.Dispose();
    }

    private void MostrarIndisponivel(string mensagem)
    {
        NavegadorEditor.Visibility = Visibility.Collapsed;
        PainelIndisponivel.Visibility = Visibility.Visible;
        CampoDiagnostico.Text = mensagem;
    }

    private void EnviarDocumentoAtual()
    {
        if (documentoPendente is null || !editorPronto)
        {
            return;
        }

        var documento = documentoPendente;
        EnviarMensagem(new MensagemParaEditor(
            "carregarDocumento",
            IdDocumento: documento.IdDocumento,
            Linguagem: documento.Linguagem,
            Texto: documento.TextoAtual,
            TabMoveFoco: tabMoveFoco));
    }

    private void EnviarMensagem(MensagemParaEditor mensagem)
    {
        if (!editorPronto || NavegadorEditor.CoreWebView2 is null)
        {
            return;
        }

        var json = ProtocoloDaPonte.SerializarParaEditor(mensagem);
        NavegadorEditor.CoreWebView2.PostWebMessageAsJson(json);
    }

    private void AoIniciarNavegacao(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (!ValidadorDeNavegacaoWebView.NavegacaoPermitida(e.Uri, editorPronto))
        {
            e.Cancel = true;
            MensagemDeStatus?.Invoke(this, editorPronto
                ? "Navegação da página do editor bloqueada para preservar o conteúdo editado."
                : $"Navegação bloqueada por segurança: {e.Uri}");
            return;
        }

        navegacaoDaPagina = e.NavigationId;
    }

    private void AoConcluirNavegacao(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (encerrado || editorPronto || e.NavigationId != navegacaoDaPagina)
        {
            return;
        }

        if (e.IsSuccess)
        {
            PainelIndisponivel.Visibility = Visibility.Collapsed;
            NavegadorEditor.Visibility = Visibility.Visible;
            return;
        }

        if (e.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled)
        {
            return;
        }

        var mensagem = $"Não foi possível carregar a página do editor Monaco ({e.WebErrorStatus}). O controle TextBox WPF continua disponível.";
        MostrarIndisponivel(mensagem);
        MensagemDeStatus?.Invoke(this, mensagem);
    }

    private void AoSolicitarNovaJanela(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        e.Handled = true;
        MensagemDeStatus?.Invoke(this, "Abertura de nova janela bloqueada por segurança no WebView2.");
    }

    private void AoReceberMensagemWeb(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        var validacao = ProtocoloDaPonte.ValidarRecebida(e.Source, e.WebMessageAsJson, idDocumentoAtivo);
        if (!validacao.Valida || validacao.Mensagem is null)
        {
            return;
        }

        var mensagem = validacao.Mensagem;
        switch (mensagem.Tipo)
        {
            case "editorPronto":
                editorPronto = true;
                if (mensagem.TabMoveFoco.HasValue)
                {
                    tabMoveFoco = mensagem.TabMoveFoco.Value;
                }

                EnviarDocumentoAtual();
                MensagemDeStatus?.Invoke(this, $"Monaco {mensagem.VersaoMonaco ?? "local"} pronto offline (somente em memória).");
                break;

            case "conteudoAlterado":
                if (mensagem.IdDocumento is not null && mensagem.Modificado.HasValue)
                {
                    AtualizarEstadoPosicao(mensagem);
                    ConteudoAlterado?.Invoke(this, (mensagem.IdDocumento, mensagem.Modificado.Value, mensagem.ComprimentoEmCaracteres ?? 0));
                }

                break;

            case "posicaoAlterada":
                AtualizarEstadoPosicao(mensagem);
                break;

            case "modoTabAlterado":
                if (mensagem.TabMoveFoco.HasValue)
                {
                    tabMoveFoco = mensagem.TabMoveFoco.Value;
                    ModoTabAlterado?.Invoke(this, tabMoveFoco);
                }

                break;

            case "atalhoReservado":
                if (!string.IsNullOrWhiteSpace(mensagem.Atalho))
                {
                    AtalhoReservadoAcionado?.Invoke(this, mensagem.Atalho);
                }

                break;

            case "saidaDeFocoSolicitada":
                var reverso = string.Equals(mensagem.Atalho, "Shift+Tab", StringComparison.Ordinal);
                SaidaDeFocoSolicitada?.Invoke(this, reverso);
                break;

            case "metricaRegistrada":
                if (!string.IsNullOrWhiteSpace(mensagem.Operacao)
                    && mensagem.DuracaoMs.HasValue
                    && (mensagem.IdDocumento is null || string.Equals(mensagem.IdDocumento, idDocumentoAtivo, StringComparison.Ordinal)))
                {
                    MedicaoRegistrada?.Invoke(this, (mensagem.Operacao, mensagem.DuracaoMs.Value, mensagem.ComprimentoEmCaracteres ?? 0));
                }

                break;
        }
    }

    private void AtualizarEstadoPosicao(MensagemDoEditor mensagem)
    {
        ultimaLinha = Math.Max(1, mensagem.Linha ?? ultimaLinha);
        ultimaColuna = Math.Max(1, mensagem.Coluna ?? ultimaColuna);
        totalDeLinhas = Math.Max(1, mensagem.TotalLinhas ?? totalDeLinhas);
        tamanhoSelecao = Math.Max(0, mensagem.TamanhoSelecao ?? 0);
        PosicaoAtualizada?.Invoke(this, new PosicaoTextual(
            ultimaLinha,
            ultimaColuna,
            totalDeLinhas,
            mensagem.TextoLinha ?? string.Empty));
    }
}
