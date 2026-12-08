using System.ComponentModel;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AuxiliarDesenvolvimento.App.Editor.Servicos;
using AuxiliarDesenvolvimento.App.Editor.Views;
using AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

namespace AuxiliarDesenvolvimento.App.Editor;

public partial class JanelaComparacaoDoEditor : Window
{
    private readonly IAnunciador anunciador = new AnunciadorUia();
    private readonly RegistroDeMedicoes medicoes = new();
    private DocumentoEmMemoria? documentoTextBox;
    private DocumentoEmMemoria? documentoMonaco;
    private bool tabMoveFoco = true;
    private int sequenciaDocumento;
    private bool inicializado;

    public JanelaComparacaoDoEditor()
    {
        InitializeComponent();
        ConectarEventosDosPaineis();
        Loaded += AoCarregarJanela;
        Closing += AoFecharJanela;
    }

    private bool AbaMonacoSelecionada => ReferenceEquals(AbasEditores.SelectedItem, AbaMonaco);

    private DocumentoEmMemoria? DocumentoAtivo => AbaMonacoSelecionada ? documentoMonaco : documentoTextBox;

    private async void AoCarregarJanela(object sender, RoutedEventArgs e)
    {
        SeletorDeExemplo.ItemsSource = ExemplosDeCodigo.Todos;
        SeletorDeExemplo.SelectedIndex = 0;
        AtualizarIndicadorModoTab();
        inicializado = true;
        CarregarExemploSelecionado(anunciar: false);
        Anunciar("Editor experimental do FADDA aberto em modo somente em memória, sem salvamento em disco. Modo de Tab inicial: Tab move o foco.");
        await PainelMonaco.InicializarAsync();
    }

    private void AoFecharJanela(object? sender, CancelEventArgs e)
    {
        PainelMonaco.Encerrar();
    }

    private void ConectarEventosDosPaineis()
    {
        PainelTextBox.ConteudoAlterado += (_, texto) =>
        {
            if (documentoTextBox is not null)
            {
                var eraModificado = documentoTextBox.Modificado;
                documentoTextBox.AtualizarTexto(texto);
                if (eraModificado != documentoTextBox.Modificado)
                {
                    AtualizarIndicadorDocumento();
                }
            }
        };
        PainelTextBox.ModoTabAlterado += (_, novoModo) => AplicarModoTabCompartilhado(novoModo, anunciar: true);
        PainelTextBox.AtalhoReservadoAcionado += (_, atalho) => TratarAtalhoReservado("TextBox WPF", atalho);
        PainelTextBox.MensagemDeStatus += (_, mensagem) => Anunciar(mensagem);
        PainelTextBox.MedicaoRegistrada += (_, dados) =>
            medicoes.Adicionar("TextBox WPF", documentoTextBox?.NomeDoArquivo ?? "-", dados.Operacao, dados.DuracaoMs, dados.ComprimentoEmCaracteres);

        PainelMonaco.ConteudoAlterado += (_, dados) =>
        {
            if (documentoMonaco is not null && string.Equals(documentoMonaco.IdDocumento, dados.IdDocumento, StringComparison.Ordinal))
            {
                var eraModificado = documentoMonaco.Modificado;
                documentoMonaco.RegistrarEstadoExterno(dados.Modificado, dados.ComprimentoEmCaracteres);
                if (eraModificado != documentoMonaco.Modificado)
                {
                    AtualizarIndicadorDocumento();
                }
            }
        };
        PainelMonaco.ModoTabAlterado += (_, novoModo) => AplicarModoTabCompartilhado(novoModo, anunciar: true);
        PainelMonaco.AtalhoReservadoAcionado += (_, atalho) => TratarAtalhoReservado("Monaco + WebView2", atalho);
        PainelMonaco.SaidaDeFocoSolicitada += (_, reverso) =>
        {
            if (reverso)
            {
                AbaMonaco.Focus();
                Anunciar("Foco movido para a aba Monaco + WebView2.");
            }
            else
            {
                CampoUltimoStatus.Focus();
                Anunciar("Foco movido para o campo Último status.");
            }
        };
        PainelMonaco.MensagemDeStatus += (_, mensagem) => Anunciar(mensagem);
        PainelMonaco.MedicaoRegistrada += (_, dados) =>
            medicoes.Adicionar("Monaco + WebView2", documentoMonaco?.NomeDoArquivo ?? "-", dados.Operacao, dados.DuracaoMs, dados.ComprimentoEmCaracteres);
    }

    private void CarregarExemploSelecionado(bool anunciar)
    {
        if (SeletorDeExemplo.SelectedItem is not ExemploDeCodigo exemplo)
        {
            return;
        }

        var texto = exemplo.GerarConteudo();
        var idTextBox = $"tb-{++sequenciaDocumento}";
        var idMonaco = $"mc-{++sequenciaDocumento}";

        documentoTextBox = new DocumentoEmMemoria(idTextBox, exemplo.Id, exemplo.Titulo, exemplo.NomeDoArquivo, exemplo.Linguagem, texto);
        documentoMonaco = new DocumentoEmMemoria(idMonaco, exemplo.Id, exemplo.Titulo, exemplo.NomeDoArquivo, exemplo.Linguagem, texto);

        PainelTextBox.CarregarDocumento(texto, tabMoveFoco);
        PainelMonaco.CarregarDocumento(documentoMonaco, tabMoveFoco);
        AtualizarIndicadorDocumento();

        if (anunciar)
        {
            Anunciar($"Exemplo carregado em memória nos dois controles: {exemplo.NomeDoArquivo} ({documentoTextBox.ComprimentoEmCaracteres} caracteres). Alterações não são salvas em disco.");
        }
    }

    private void AplicarModoTabCompartilhado(bool novoModoMoveFoco, bool anunciar)
    {
        tabMoveFoco = novoModoMoveFoco;
        PainelTextBox.DefinirModoTab(tabMoveFoco, notificar: false);
        if (PainelMonaco.TabMoveFoco != tabMoveFoco)
        {
            PainelMonaco.DefinirModoTab(tabMoveFoco);
        }

        AtualizarIndicadorModoTab();
        if (anunciar)
        {
            Anunciar(tabMoveFoco
                ? "Modo de Tab alterado: Tab agora move o foco entre controles."
                : "Modo de Tab alterado: Tab agora insere indentação no editor. Use Ctrl+M ou Alt+S para sair.");
        }
    }

    private void TratarAtalhoReservado(string origem, string atalho)
    {
        switch (atalho)
        {
            case "Ctrl+G":
                AbrirDialogoIrParaLinha();
                break;
            case "Ctrl+L":
                AnunciarPosicaoAtual();
                break;
            case "Ctrl+S":
                Anunciar($"Atalho Ctrl+S interceptado em {origem}: a janela de comparação não salva; os exemplos ficam apenas em memória.");
                break;
            case "Ctrl+O":
                Anunciar($"Atalho Ctrl+O interceptado em {origem}: reservado no FADDA para abrir e pesquisar arquivo do repositório. Em WebView2/navegador, Ctrl+O nativo abriria arquivo local.");
                break;
            case "F9":
                var linha = AbaMonacoSelecionada ? PainelMonaco.LinhaAtual : PainelTextBox.LinhaAtual;
                Anunciar($"Atalho F9 interceptado em {origem} na linha {linha}: reservado no FADDA para marcar ou remover breakpoint (simulado no protótipo).");
                break;
            case "Ctrl+Tab":
                AlternarAbaDoPrototipo();
                break;
            case "Ctrl+Shift+Tab":
                AlternarAbaDoPrototipo();
                break;
        }
    }

    private void AlternarAbaDoPrototipo()
    {
        AbasEditores.SelectedItem = AbaMonacoSelecionada ? AbaTextBox : AbaMonaco;
    }

    private void AbrirDialogoIrParaLinha()
    {
        var linhaAtual = AbaMonacoSelecionada ? PainelMonaco.LinhaAtual : PainelTextBox.LinhaAtual;
        var total = AbaMonacoSelecionada ? PainelMonaco.TotalDeLinhas : PainelTextBox.TotalDeLinhas;
        var dialogo = new DialogoIrParaLinha(linhaAtual, total) { Owner = this };
        if (dialogo.ShowDialog() == true)
        {
            if (AbaMonacoSelecionada)
            {
                PainelMonaco.IrParaLinha(dialogo.LinhaEscolhida);
            }
            else
            {
                PainelTextBox.IrParaLinha(dialogo.LinhaEscolhida);
            }

            Anunciar($"Cursor movido para a linha {dialogo.LinhaEscolhida}.");
        }
        else
        {
            FocarEditorAtivo();
        }
    }

    private void AnunciarPosicaoAtual()
    {
        var controle = AbaMonacoSelecionada ? "Monaco + WebView2" : "TextBox WPF";
        var linha = AbaMonacoSelecionada ? PainelMonaco.LinhaAtual : PainelTextBox.LinhaAtual;
        var coluna = AbaMonacoSelecionada ? PainelMonaco.ColunaAtual : PainelTextBox.ColunaAtual;
        var total = AbaMonacoSelecionada ? PainelMonaco.TotalDeLinhas : PainelTextBox.TotalDeLinhas;
        var selecao = AbaMonacoSelecionada ? PainelMonaco.TamanhoSelecao : PainelTextBox.TamanhoSelecao;
        var estado = DocumentoAtivo?.DescricaoDeEstado ?? "Sem documento";
        var modoTab = tabMoveFoco ? "Tab move o foco" : "Tab insere indentação";
        var textoSelecao = selecao > 0 ? $"{selecao} caracteres selecionados. " : string.Empty;

        Anunciar($"{controle}: linha {linha} de {total}, coluna {coluna}. {textoSelecao}{estado}. {modoTab}.");
    }

    private void FocarEditorAtivo()
    {
        if (AbaMonacoSelecionada)
        {
            PainelMonaco.FocarEditor();
        }
        else
        {
            PainelTextBox.FocarEditor();
        }
    }

    private void AtualizarIndicadorDocumento()
    {
        var doc = DocumentoAtivo;
        CampoEstadoDocumento.Text = doc is null
            ? "Nenhum exemplo carregado"
            : $"{doc.NomeDoArquivo} — {doc.DescricaoDeEstado}";
    }

    private void AtualizarIndicadorModoTab()
    {
        CampoModoTab.Text = tabMoveFoco ? "Tab move o foco" : "Tab insere indentação";
    }

    private void Anunciar(string mensagem)
    {
        CampoUltimoStatus.Text = mensagem;
        anunciador.Anunciar(mensagem);
    }

    private string ConstruirRelatorioMedicoesEConflitos()
    {
        var sb = new StringBuilder();
        sb.AppendLine("FADDA — AMBIENTE DO EDITOR EXPERIMENTAL");
        sb.AppendLine($"Windows: {Environment.OSVersion.VersionString}");
        sb.AppendLine($".NET: {Environment.Version}");
        sb.AppendLine($"WebView2 Runtime: {PainelMonaco.UltimoDiagnostico?.VersaoRuntimeWebView2 ?? "Não detectado"}");
        sb.AppendLine($"Assets locais Monaco: {(PainelMonaco.UltimoDiagnostico?.AssetsLocaisPresentes == true ? "Presentes (offline)" : "Ausentes")}");
        sb.AppendLine();
        sb.AppendLine("MEDIÇÕES DA SESSÃO ATUAL");
        sb.AppendLine(medicoes.FormatarResumo());
        sb.AppendLine("As medições de edição não são equivalentes: no Monaco vão até o próximo quadro do navegador; no TextBox, até a fila de renderização do WPF. Edições com a página do Monaco oculta não são medidas.");
        sb.AppendLine();
        sb.AppendLine("MAPA DE CONFLITOS DE ATALHO MONITORADOS");
        sb.AppendLine("- Ctrl+M: alterna Tab entre mover foco e indentar; no Monaco equivale a editor.action.toggleTabFocusMode.");
        sb.AppendLine("- Ctrl+O: reservado no FADDA (pesquisar e abrir arquivo); no WebView2 nativo abriria seletor local se não interceptado.");
        sb.AppendLine("- Ctrl+G: reservado no FADDA (ir para linha); no Monaco padrão também abre ir para linha.");
        sb.AppendLine("- Ctrl+L: reservado no FADDA (anunciar posição/breakpoint); no Monaco padrão seleciona a linha inteira (expandLineSelection).");
        sb.AppendLine("- Ctrl+Tab / Ctrl+Shift+Tab: alterna abas no TabControl WPF; dentro do WebView2 precisa ser repassado explicitamente ao host.");
        sb.AppendLine("- F9: reservado no FADDA (alternar breakpoint); interceptado para não ser consumido pelo componente.");
        sb.AppendLine("- NVDA: conferir Insert+Espaço (modo de foco vs navegação), leitura por linha/palavra/caractere e ausência de anúncios duplicados.");
        return sb.ToString();
    }

    private void AoPressionarTeclaNaJanela(object sender, KeyEventArgs e)
    {
        var tecla = e.Key == Key.System ? e.SystemKey : e.Key;
        if (Keyboard.Modifiers == ModifierKeys.Alt && tecla == Key.S)
        {
            SeletorDeExemplo.Focus();
            Anunciar("Foco movido para o seletor de exemplos de código.");
            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control && tecla == Key.M)
        {
            AplicarModoTabCompartilhado(!tabMoveFoco, anunciar: true);
            e.Handled = true;
        }
    }

    private void AoTrocarExemplo(object sender, SelectionChangedEventArgs e)
    {
        if (inicializado)
        {
            CarregarExemploSelecionado(anunciar: true);
        }
    }

    private void AoTrocarAba(object sender, SelectionChangedEventArgs e)
    {
        if (!inicializado || !ReferenceEquals(e.Source, AbasEditores))
        {
            return;
        }

        AtualizarIndicadorDocumento();
        var controle = AbaMonacoSelecionada ? "Monaco + WebView2" : "TextBox WPF de referência";
        Anunciar($"Aba selecionada: {controle}. {DocumentoAtivo?.DescricaoDeEstado}.");
    }

    private void AoRecarregarExemplo(object sender, RoutedEventArgs e) => CarregarExemploSelecionado(anunciar: true);

    private void AoAlternarModoTab(object sender, RoutedEventArgs e) => AplicarModoTabCompartilhado(!tabMoveFoco, anunciar: true);

    private void AoFocarEditor(object sender, RoutedEventArgs e) => FocarEditorAtivo();

    private void AoSairDoEditor(object sender, RoutedEventArgs e)
    {
        SeletorDeExemplo.Focus();
        Anunciar("Foco movido para a barra de controles.");
    }

    private void AoConsultarPosicao(object sender, RoutedEventArgs e) => AnunciarPosicaoAtual();

    private void AoIrParaLinha(object sender, RoutedEventArgs e) => AbrirDialogoIrParaLinha();

    private void AoBuscar(object sender, RoutedEventArgs e)
    {
        if (AbaMonacoSelecionada)
        {
            PainelMonaco.AbrirBusca(comSubstituicao: false);
        }
        else
        {
            PainelTextBox.AbrirBusca(comSubstituicao: false);
        }
    }

    private void AoSubstituir(object sender, RoutedEventArgs e)
    {
        if (AbaMonacoSelecionada)
        {
            PainelMonaco.AbrirBusca(comSubstituicao: true);
        }
        else
        {
            PainelTextBox.AbrirBusca(comSubstituicao: true);
        }
    }

    private void AoDesfazer(object sender, RoutedEventArgs e)
    {
        if (AbaMonacoSelecionada)
        {
            PainelMonaco.ExecutarAcao("desfazer");
        }
        else
        {
            PainelTextBox.Desfazer();
        }
    }

    private void AoRefazer(object sender, RoutedEventArgs e)
    {
        if (AbaMonacoSelecionada)
        {
            PainelMonaco.ExecutarAcao("refazer");
        }
        else
        {
            PainelTextBox.Refazer();
        }
    }

    private void AoIndentar(object sender, RoutedEventArgs e)
    {
        if (AbaMonacoSelecionada)
        {
            PainelMonaco.ExecutarAcao("indentar");
        }
        else
        {
            PainelTextBox.AjustarIndentacao(desindentar: false);
        }
    }

    private void AoDesindentar(object sender, RoutedEventArgs e)
    {
        if (AbaMonacoSelecionada)
        {
            PainelMonaco.ExecutarAcao("desindentar");
        }
        else
        {
            PainelTextBox.AjustarIndentacao(desindentar: true);
        }
    }

    private void AoVerMedicoesEConflitos(object sender, RoutedEventArgs e)
    {
        var dialogo = new DialogoMedicoesEConflitos(ConstruirRelatorioMedicoesEConflitos()) { Owner = this };
        dialogo.ShowDialog();
    }
}
