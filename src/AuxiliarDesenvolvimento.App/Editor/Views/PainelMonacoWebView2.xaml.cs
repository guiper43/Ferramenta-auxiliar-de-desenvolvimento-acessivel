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
    private bool editorComFoco;
    private bool encerrado;
    private bool focoPendente;
    private VinculoDeCarga? vinculoDoFocoPendente;
    private int pedidoDeFoco;
    private int cargaAtual;
    private bool indisponivel;
    private ulong? navegacaoDaPagina;
    private bool tabMoveFoco = true;
    private string idDocumentoAtivo = string.Empty;
    private MensagemParaEditor? cargaPendente;
    private (int Linha, Func<bool> Valida, Func<bool> Focar, (string IdDocumento, int? Versao)? VersaoDoTexto)? linhaPendente;
    private bool edicaoBloqueada;
    private MensagemParaEditor marcas = new("definirMarcas", Linhas: []);
    private int ultimoPedidoDeEstrutura;
    private readonly Dictionary<int, TaskCompletionSource<MensagemDoEditor?>> pedidosDeEstrutura = [];
    private int ultimoPedidoDeTexto;
    private int ultimoPedidoDeNavegacao;
    private (int Pedido, string IdDocumento, bool FocarAoEncontrar, VinculoDeCarga? RetornoDaEstrutura)? navegacaoComFocoPendente;
    private readonly Dictionary<int, TaskCompletionSource<TextoDoEditor?>> pedidosDeTexto = [];
    private int ultimaLinha = 1;
    private int ultimaColuna = 1;
    private int totalDeLinhas = 1;
    private int tamanhoSelecao;

    public PainelMonacoWebView2()
    {
        InitializeComponent();
        CampoDiagnostico.Text = "Aguardando inicialização do ambiente Monaco + WebView2...";
        NavegadorEditor.LostKeyboardFocus += AoPerderFocoDoTeclado;
    }

    private void AoPerderFocoDoTeclado(object sender, System.Windows.Input.KeyboardFocusChangedEventArgs e)
    {
        if (e.NewFocus is DependencyObject novoFoco && !NavegadorEditor.IsAncestorOf(novoFoco) && !ReferenceEquals(novoFoco, NavegadorEditor))
        {
            editorComFoco = false;
        }
    }

    public event EventHandler<(string IdDocumento, bool Modificado, int ComprimentoEmCaracteres, int Versao)>? ConteudoAlterado;

    public event EventHandler<(string IdDocumento, int Versao)>? DocumentoCarregado;

    public event EventHandler<PosicaoTextual>? PosicaoAtualizada;

    public event EventHandler<bool>? ModoTabAlterado;

    public event EventHandler<string>? AtalhoReservadoAcionado;

    public event EventHandler<string>? SugestaoAnunciada;

    public event EventHandler<bool>? SaidaDeFocoSolicitada;

    public event EventHandler<string>? MensagemDeStatus;

    public event EventHandler<ResultadoDeNavegacaoDeDeclaracao>? NavegacaoDeDeclaracaoConcluida;

    public event EventHandler<(string Operacao, double DuracaoMs, int ComprimentoEmCaracteres)>? MedicaoRegistrada;

    public DiagnosticoAmbienteMonaco? UltimoDiagnostico { get; private set; }

    public bool EditorPronto => editorPronto;

    public bool EditorComFoco => editorComFoco;

    public bool TabMoveFoco => tabMoveFoco;

    public int LinhaAtual => ultimaLinha;

    public int ColunaAtual => ultimaColuna;

    public int TotalDeLinhas => totalDeLinhas;

    public int TamanhoSelecao => tamanhoSelecao;

    public PosicaoNoAtalho? PosicaoDoUltimoAtalho { get; private set; }

    public VinculoDeCarga CargaVigente => new(idDocumentoAtivo, cargaAtual);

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
            var mensagem = $"Não foi possível inicializar o WebView2: {ex.Message}.";
            MostrarIndisponivel(mensagem);
            MensagemDeStatus?.Invoke(this, mensagem);
        }
    }

    public void CarregarDocumento(DocumentoEmMemoria documento, bool modoTabMoveFoco) =>
        Carregar(new MensagemParaEditor(
            "carregarDocumento",
            IdDocumento: documento.IdDocumento,
            Linguagem: documento.Linguagem,
            Texto: documento.TextoAtual,
            TabMoveFoco: modoTabMoveFoco));

    public void CarregarArquivo(string idDocumento, string texto, string linguagem, bool somenteLeitura, string rotulo) =>
        Carregar(new MensagemParaEditor(
            "carregarDocumento",
            IdDocumento: idDocumento,
            Linguagem: linguagem,
            Texto: texto,
            TabMoveFoco: tabMoveFoco,
            SomenteLeitura: somenteLeitura,
            Rotulo: rotulo));

    public Task<TextoDoEditor?> ObterTextoAsync(TimeSpan prazo)
    {
        if (!editorPronto || encerrado || string.IsNullOrEmpty(idDocumentoAtivo))
        {
            return Task.FromResult<TextoDoEditor?>(null);
        }

        var pedido = ++ultimoPedidoDeTexto;
        var resposta = new TaskCompletionSource<TextoDoEditor?>(TaskCreationOptions.RunContinuationsAsynchronously);
        pedidosDeTexto[pedido] = resposta;
        EnviarMensagem(new MensagemParaEditor("solicitarTexto", IdDocumento: idDocumentoAtivo, Pedido: pedido));
        _ = Task.Delay(prazo).ContinueWith(_ => Dispatcher.BeginInvoke(() => ConcluirPedido(pedido, null)), TaskScheduler.Default);
        return resposta.Task;
    }

    public void BloquearEdicao(bool bloqueada)
    {
        edicaoBloqueada = bloqueada;
        EnviarMensagem(new MensagemParaEditor("bloquearEdicao", SomenteLeitura: bloqueada));
    }

    public void MarcarSalvo(string idDocumento, int versao) =>
        EnviarMensagem(new MensagemParaEditor("marcarSalvo", IdDocumento: idDocumento, Versao: versao));

    public void NavegarDeclaracao(string direcao, bool focar)
    {
        if (!editorPronto || encerrado || string.IsNullOrEmpty(idDocumentoAtivo))
        {
            MensagemDeStatus?.Invoke(this, AnuncioDeDeclaracao.Descrever("indisponivel"));
            return;
        }

        var pedido = ++ultimoPedidoDeNavegacao;
        navegacaoComFocoPendente = (pedido, idDocumentoAtivo, focar, null);
        EnviarMensagem(new MensagemParaEditor("navegarDeclaracao", IdDocumento: idDocumentoAtivo, Direcao: direcao, Pedido: pedido, Focar: focar));
    }

    public async Task<MensagemDoEditor?> ConsultarEstruturaAsync(string filtro, CancellationToken cancelamento)
    {
        if (!editorPronto || encerrado || string.IsNullOrEmpty(idDocumentoAtivo))
        {
            return null;
        }

        var pedido = ++ultimoPedidoDeEstrutura;
        var resposta = new TaskCompletionSource<MensagemDoEditor?>(TaskCreationOptions.RunContinuationsAsynchronously);
        pedidosDeEstrutura[pedido] = resposta;
        try
        {
            EnviarMensagem(new MensagemParaEditor("consultarEstruturaJava", IdDocumento: idDocumentoAtivo, Texto: filtro, Pedido: pedido));
            return await resposta.Task.WaitAsync(TimeSpan.FromSeconds(12), cancelamento);
        }
        catch (Exception ex) when (ex is TimeoutException or OperationCanceledException)
        {
            return null;
        }
        finally
        {
            pedidosDeEstrutura.Remove(pedido);
        }
    }

    public void IrParaDeclaracao(MensagemDoEditor consulta, DeclaracaoJava alvo, VinculoDeCarga vinculo)
    {
        if (encerrado || vinculo != CargaVigente || consulta.IdDocumento != idDocumentoAtivo)
        {
            return;
        }

        var pedido = ++ultimoPedidoDeNavegacao;
        navegacaoComFocoPendente = (pedido, idDocumentoAtivo, true, vinculo);
        EnviarMensagem(new MensagemParaEditor("irParaDeclaracao", IdDocumento: idDocumentoAtivo,
            Pedido: pedido, Consulta: consulta.Pedido, IdDeclaracao: alvo.Id));
    }

    public void DefinirDescricaoAcessivel(string nome, string ajuda)
    {
        System.Windows.Automation.AutomationProperties.SetName(NavegadorEditor, nome);
        System.Windows.Automation.AutomationProperties.SetHelpText(NavegadorEditor, ajuda);
    }

    private void Carregar(MensagemParaEditor carga)
    {
        idDocumentoAtivo = carga.IdDocumento ?? string.Empty;
        if (carga.TabMoveFoco is { } modo)
        {
            tabMoveFoco = modo;
        }

        cargaPendente = carga with { Carga = ++cargaAtual };
        linhaPendente = null;
        navegacaoComFocoPendente = null;
        edicaoBloqueada = false;
        CancelarPedidosDeTexto();
        EnviarDocumentoAtual();
    }

    private void ConcluirPedido(int pedido, TextoDoEditor? texto)
    {
        if (pedidosDeTexto.Remove(pedido, out var resposta))
        {
            resposta.TrySetResult(texto);
        }
    }

    private void CancelarPedidosDeTexto()
    {
        foreach (var resposta in pedidosDeEstrutura.Values)
        {
            resposta.TrySetResult(null);
        }
        pedidosDeEstrutura.Clear();
        foreach (var pedido in pedidosDeTexto.Keys.ToList())
        {
            ConcluirPedido(pedido, null);
        }
    }

    public void DefinirModoTab(bool modoTabMoveFoco)
    {
        tabMoveFoco = modoTabMoveFoco;
        EnviarMensagem(new MensagemParaEditor("definirModoTab", TabMoveFoco: modoTabMoveFoco));
    }

    public void FocarEditor() => AgendarFoco(null);

    public void FocarEditor(VinculoDeCarga vinculo) => AgendarFoco(vinculo);

    private void AgendarFoco(VinculoDeCarga? vinculo)
    {
        if (vinculo is { } exigido && exigido != CargaVigente)
        {
            return;
        }

        var pedido = ++pedidoDeFoco;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (encerrado || pedido != pedidoDeFoco || (vinculo is { } esperado && esperado != CargaVigente))
            {
                return;
            }

            if (editorPronto)
            {
                focoPendente = false;
                NavegadorEditor.Focus();
                EnviarMensagem(new MensagemParaEditor("focarEditor", IdDocumento: vinculo?.IdDocumento, Carga: vinculo?.Carga));
            }
            else if (indisponivel)
            {
                CampoDiagnostico.Focus();
            }
            else
            {
                focoPendente = true;
                vinculoDoFocoPendente = vinculo;
            }
        });
    }

    public void CancelarFocoPendente()
    {
        if (navegacaoComFocoPendente is { } navegacao)
        {
            EnviarMensagem(new MensagemParaEditor("cancelarNavegacaoDeclaracao", Pedido: navegacao.Pedido));
        }
        focoPendente = false;
        navegacaoComFocoPendente = null;
        pedidoDeFoco++;
    }

    public void IrParaLinha(int numeroLinha, bool focar = true) =>
        IrParaLinha(numeroLinha, () => true, () => focar);

    public void IrParaLinha(int numeroLinha, Func<bool> valida, Func<bool> focar, (string IdDocumento, int? Versao)? versaoDoTexto = null)
    {
        if (!editorPronto)
        {
            linhaPendente = (numeroLinha, valida, focar, versaoDoTexto);
            return;
        }

        EnviarLinha(numeroLinha, focar(), versaoDoTexto);
    }

    private void EnviarLinha(int numeroLinha, bool focar, (string IdDocumento, int? Versao)? versaoDoTexto = null)
    {
        if (focar)
        {
            NavegadorEditor.Focus();
        }

        EnviarMensagem(new MensagemParaEditor("irParaLinha", IdDocumento: versaoDoTexto?.IdDocumento, Linha: numeroLinha, Focar: focar, Versao: versaoDoTexto?.Versao));
    }

    public void DefinirMarcas(IEnumerable<int> linhasComBreakpoint, int? linhaPausada)
    {
        marcas = new MensagemParaEditor("definirMarcas", Linhas: [.. linhasComBreakpoint.Order()], Linha: linhaPausada);
        EnviarMensagem(marcas);
    }

    public bool MoverFocoParaFora(bool reverso) =>
        NavegadorEditor.MoveFocus(new System.Windows.Input.TraversalRequest(reverso
            ? System.Windows.Input.FocusNavigationDirection.Previous
            : System.Windows.Input.FocusNavigationDirection.Next));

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
        CancelarPedidosDeTexto();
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
        indisponivel = true;
        if (focoPendente)
        {
            focoPendente = false;
            AgendarFoco(vinculoDoFocoPendente);
        }

        NavegadorEditor.Visibility = Visibility.Collapsed;
        PainelIndisponivel.Visibility = Visibility.Visible;
        CampoDiagnostico.Text = mensagem;
    }

    private void EnviarDocumentoAtual()
    {
        if (cargaPendente is null || !editorPronto)
        {
            return;
        }

        EnviarMensagem(cargaPendente with { TabMoveFoco = tabMoveFoco });
    }

    public bool TentarAnunciar(string mensagem)
    {
        if (!editorPronto || !editorComFoco || NavegadorEditor.CoreWebView2 is null || Window.GetWindow(this) is not { IsActive: true })
        {
            return false;
        }

        EnviarMensagem(new MensagemParaEditor("anunciar", Texto: mensagem));
        return true;
    }

    private void RegistrarResultadoDeNavegacao(MensagemDoEditor mensagem)
    {
        if (mensagem.IdDocumento is not { } idNavegado
            || mensagem.Versao is not { } versaoNavegada
            || mensagem.Revisao is not { } revisaoNavegada
            || mensagem.Pedido is not { } pedidoNavegado
            || mensagem.Situacao is not { } situacaoNavegada)
        {
            return;
        }

        var veioDoHost = mensagem.OrigemAtalho == false;
        var pendente = navegacaoComFocoPendente;
        if (veioDoHost && (pendente is null
            || pendente.Value.Pedido != pedidoNavegado
            || !string.Equals(pendente.Value.IdDocumento, idNavegado, StringComparison.Ordinal)))
        {
            return;
        }

        if (string.Equals(situacaoNavegada, "encontrada", StringComparison.Ordinal))
        {
            AtualizarEstadoPosicao(mensagem);
            if (veioDoHost && pendente is { FocarAoEncontrar: true } focoAoEncontrar)
            {
                AgendarFoco(focoAoEncontrar.RetornoDaEstrutura);
            }
        }
        else if (veioDoHost && pendente is { RetornoDaEstrutura: { } retorno }
            && !string.Equals(situacaoNavegada, "analisando", StringComparison.Ordinal))
        {
            FocarEditor(retorno);
        }

        if (veioDoHost && !string.Equals(situacaoNavegada, "analisando", StringComparison.Ordinal))
        {
            navegacaoComFocoPendente = null;
        }

        NavegacaoDeDeclaracaoConcluida?.Invoke(
            this,
            new ResultadoDeNavegacaoDeDeclaracao(
                idNavegado, versaoNavegada, revisaoNavegada, pedidoNavegado,
                situacaoNavegada, mensagem.TipoDeclaracao, mensagem.NomeDeclaracao, mensagem.Linha));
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

        var mensagem = $"Não foi possível carregar a página do editor Monaco ({e.WebErrorStatus}).";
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
                if (mensagem.TabMoveFoco is { } modoDaPagina && modoDaPagina != tabMoveFoco)
                {
                    EnviarMensagem(new MensagemParaEditor("definirModoTab", TabMoveFoco: tabMoveFoco));
                }

                EnviarMensagem(marcas);
                EnviarDocumentoAtual();
                if (edicaoBloqueada)
                {
                    EnviarMensagem(new MensagemParaEditor("bloquearEdicao", SomenteLeitura: true));
                }

                if (linhaPendente is { } pendente)
                {
                    linhaPendente = null;
                    if (pendente.Valida())
                    {
                        EnviarLinha(pendente.Linha, pendente.Focar(), pendente.VersaoDoTexto);
                    }
                }

                if (focoPendente)
                {
                    AgendarFoco(vinculoDoFocoPendente);
                }

                MensagemDeStatus?.Invoke(this, $"Editor Monaco {mensagem.VersaoMonaco ?? "local"} pronto, sem acesso à rede.");
                break;

            case "conteudoAlterado":
                if (mensagem.IdDocumento is not null && mensagem.Modificado.HasValue)
                {
                    AtualizarEstadoPosicao(mensagem);
                    ConteudoAlterado?.Invoke(this, (mensagem.IdDocumento, mensagem.Modificado.Value, mensagem.ComprimentoEmCaracteres ?? 0, mensagem.Versao ?? 0));
                }

                break;

            case "documentoCarregado":
                if (mensagem.IdDocumento is not null && mensagem.Versao is { } versaoCarregada)
                {
                    DocumentoCarregado?.Invoke(this, (mensagem.IdDocumento, versaoCarregada));
                }

                break;

            case "estruturaJava":
                if (mensagem.Pedido is { } pedidoEstrutura && pedidosDeEstrutura.TryGetValue(pedidoEstrutura, out var respostaEstrutura))
                {
                    respostaEstrutura.TrySetResult(mensagem);
                }
                break;

            case "textoAtual":
                if (mensagem.Pedido is { } pedido && mensagem.Versao is { } versaoDoTexto && mensagem.Texto is { } texto
                    && string.Equals(mensagem.IdDocumento, idDocumentoAtivo, StringComparison.Ordinal))
                {
                    ConcluirPedido(pedido, new TextoDoEditor(idDocumentoAtivo, texto, versaoDoTexto));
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
                    PosicaoDoUltimoAtalho = mensagem.Linha is { } linhaDoAtalho
                        ? new PosicaoNoAtalho(mensagem.IdDocumento, mensagem.Versao, linhaDoAtalho, mensagem.Coluna ?? 1, mensagem.TotalLinhas ?? 1, mensagem.TextoLinha ?? string.Empty, mensagem.Contexto)
                        : null;
                    AtalhoReservadoAcionado?.Invoke(this, mensagem.Atalho);
                }

                break;

            case "sugestaoFocada":
                if (mensagem.Texto is { } textoFocado && mensagem.Posicao is { } posicao && mensagem.Total is { } total)
                {
                    SugestaoAnunciada?.Invoke(this, AnuncioDeSugestao.DescreverFocada(textoFocado, mensagem.Detalhe, posicao, total, mensagem.ComInstrucao == true));
                }

                break;

            case "sugestaoAceita":
                if (mensagem.Texto is { } textoAceito)
                {
                    SugestaoAnunciada?.Invoke(this, AnuncioDeSugestao.DescreverAceita(textoAceito));
                }

                break;

            case "focoAlterado":
                editorComFoco = mensagem.Focado == true;
                break;

            case "navegacaoDeclaracao":
                RegistrarResultadoDeNavegacao(mensagem);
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
