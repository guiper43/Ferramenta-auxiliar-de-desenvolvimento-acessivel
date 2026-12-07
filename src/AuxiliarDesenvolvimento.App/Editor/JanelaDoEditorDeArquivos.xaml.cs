using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using AuxiliarDesenvolvimento.App.Servicos;
using AuxiliarDesenvolvimento.App.ViewModels;

namespace AuxiliarDesenvolvimento.App.Editor;

public partial class JanelaDoEditorDeArquivos : Window, ISuperficieDoEditor
{
    private const string AjudaDoEditor = "Ctrl+S salva. Ctrl+P abre outro arquivo. Ctrl+Espaço mostra sugestões; Tab aceita a sugestão. Ctrl+M alterna Tab entre mover o foco e indentar. Ctrl+F busca. Ctrl+H substitui. Ctrl+G vai para linha. Ctrl+L informa posição e estado. Alt+S volta para a barra de botões.";
    private const string SomenteNaJanelaPrincipal = "Breakpoints e depuração funcionam na janela principal do FADDA. Use Alt+Tab para voltar a ela.";
    private static readonly TimeSpan PrazoDoTexto = TimeSpan.FromSeconds(10);
    private readonly EditorDeArquivoViewModel editor;
    private readonly IDialogos dialogos;
    private bool podeFechar;
    private bool fechando;
    private bool editorJaPronto;
    private bool focoLiberadoParaAbertura;

    public JanelaDoEditorDeArquivos(EditorDeArquivoViewModel editor, IDialogos dialogos)
    {
        InitializeComponent();
        this.editor = editor;
        this.dialogos = dialogos;
        DataContext = editor;
        AtualizarModoTab();
        Painel.DefinirDescricaoAcessivel("Editor de código, nenhum arquivo aberto", AjudaDoEditor);
        ConectarPainel();
        editor.AberturaIniciada += (_, _) => focoLiberadoParaAbertura = true;
        editor.FocoNoEditorSolicitado += (_, _) => FocarEditorAposAbertura();
        Loaded += async (_, _) => await Painel.InicializarAsync();
        Closing += AoFechar;
        Closed += AoConcluirFechamento;
    }

    public void Carregar(string idDocumento, string texto, string linguagem, bool somenteLeitura, string rotulo)
    {
        Painel.DefinirDescricaoAcessivel(rotulo, AjudaDoEditor);
        Painel.CarregarArquivo(idDocumento, texto, linguagem, somenteLeitura, rotulo);
    }

    public Task<TextoDoEditor?> ObterTextoAsync() => Painel.ObterTextoAsync(PrazoDoTexto);

    public void MarcarSalvo(string idDocumento, int versao) => Painel.MarcarSalvo(idDocumento, versao);

    public void BloquearEdicao(bool bloqueada) => Painel.BloquearEdicao(bloqueada);

    public void FecharSemPerguntar()
    {
        podeFechar = true;
        Close();
    }

    private void ConectarPainel()
    {
        Painel.DocumentoCarregado += (_, dados) => editor.RegistrarCarga(dados.IdDocumento, dados.Versao);
        Painel.ConteudoAlterado += (_, dados) => editor.RegistrarAlteracao(dados.IdDocumento, dados.Versao);
        Painel.ModoTabAlterado += (_, _) => AnunciarModoTab();
        Painel.SugestaoAnunciada += (_, anuncio) => editor.Informar(anuncio);
        Painel.AtalhoReservadoAcionado += (_, atalho) => Dispatcher.BeginInvoke(() => TratarAtalho(atalho));
        Painel.SaidaDeFocoSolicitada += (_, reverso) =>
        {
            focoLiberadoParaAbertura = false;
            Painel.CancelarFocoPendente();
            if (reverso)
            {
                CampoModoTab.Focus();
            }
            else
            {
                CampoUltimoStatus.Focus();
            }
        };
        Painel.MensagemDeStatus += (_, mensagem) => AoReceberStatusDoPainel(mensagem);
    }

    private void FocarEditorAposAbertura()
    {
        if (focoLiberadoParaAbertura)
        {
            focoLiberadoParaAbertura = false;
            Painel.FocarEditor();
        }
    }

    private void AoReceberStatusDoPainel(string mensagem)
    {
        if (Painel.EditorPronto && !editorJaPronto)
        {
            editorJaPronto = true;
            return;
        }

        editor.Informar(mensagem);
    }

    private void TratarAtalho(string atalho)
    {
        switch (atalho)
        {
            case "Ctrl+S":
                _ = editor.SalvarAsync();
                break;
            case "Ctrl+P":
                _ = editor.BuscarArquivoAsync();
                break;
            case "Ctrl+G":
                IrParaLinha();
                break;
            case "Ctrl+L":
                AnunciarPosicao();
                break;
            case "F9" or "F5" or "Shift+F5" or "F6" or "F10" or "F11" or "Shift+F11" or "Ctrl+J":
                editor.Informar(SomenteNaJanelaPrincipal);
                break;
        }
    }

    private void AoPressionarTecla(object sender, KeyEventArgs e)
    {
        focoLiberadoParaAbertura = false;
        Painel.CancelarFocoPendente();
        var tecla = e.Key == Key.System ? e.SystemKey : e.Key;
        var atalho = (Keyboard.Modifiers, tecla) switch
        {
            (ModifierKeys.Control, Key.S) => "Ctrl+S",
            (ModifierKeys.Control, Key.P) => "Ctrl+P",
            (ModifierKeys.Control, Key.G) => "Ctrl+G",
            (ModifierKeys.Control, Key.L) => "Ctrl+L",
            (ModifierKeys.Control, Key.J) => "Ctrl+J",
            (ModifierKeys.None, Key.F9) => "F9",
            (ModifierKeys.None, Key.F5) => "F5",
            (ModifierKeys.Shift, Key.F5) => "Shift+F5",
            (ModifierKeys.None, Key.F6) => "F6",
            (ModifierKeys.None, Key.F10) => "F10",
            (ModifierKeys.None, Key.F11) => "F11",
            (ModifierKeys.Shift, Key.F11) => "Shift+F11",
            _ => null,
        };

        if (atalho is not null)
        {
            if (!e.IsRepeat)
            {
                TratarAtalho(atalho);
            }

            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control && tecla == Key.M)
        {
            AlternarModoTab();
            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Alt && tecla == Key.S)
        {
            BotaoSalvar.Focus();
            editor.Informar("Foco na barra de botões do editor.");
            e.Handled = true;
        }
    }

    private void IrParaLinha()
    {
        if (editor.Documento is null || !Painel.EditorPronto)
        {
            editor.Informar("Nenhum arquivo aberto no editor.");
            return;
        }

        if (dialogos.EscolherLinha(Painel.TotalDeLinhas, Painel.LinhaAtual) is { } linha)
        {
            Painel.IrParaLinha(linha);
            editor.Informar($"Cursor na linha {linha}.");
        }
        else
        {
            Painel.FocarEditor();
        }
    }

    private void AnunciarPosicao() =>
        editor.AnunciarPosicao(Painel.LinhaAtual, Painel.ColunaAtual, Painel.TotalDeLinhas, Painel.TamanhoSelecao, Painel.TabMoveFoco);

    private void AlternarModoTab()
    {
        Painel.DefinirModoTab(!Painel.TabMoveFoco);
        if (!Painel.EditorPronto)
        {
            AnunciarModoTab();
        }
    }

    private void AnunciarModoTab()
    {
        AtualizarModoTab();
        editor.Informar(Painel.TabMoveFoco
            ? "Tab agora move o foco entre os controles."
            : "Tab agora insere indentação no editor. Ctrl+M ou Alt+S para sair.");
    }

    private void AtualizarModoTab() =>
        CampoModoTab.Text = Painel.TabMoveFoco ? "Tab move o foco" : "Tab insere indentação";

    private async void AoFechar(object? sender, CancelEventArgs e)
    {
        if (podeFechar)
        {
            return;
        }

        e.Cancel = true;
        if (fechando)
        {
            return;
        }

        fechando = true;
        try
        {
            if (await editor.FecharAsync())
            {
                podeFechar = true;
                _ = Dispatcher.BeginInvoke(Close);
            }
        }
        finally
        {
            fechando = false;
        }
    }

    private void AoConcluirFechamento(object? sender, EventArgs e)
    {
        editor.Desconectar();
        Painel.Encerrar();
        Application.Current.MainWindow?.Activate();
    }

    private void AoSalvar(object sender, RoutedEventArgs e) => _ = editor.SalvarAsync();

    private void AoAbrirArquivo(object sender, RoutedEventArgs e) => _ = editor.BuscarArquivoAsync();

    private void AoIrParaLinha(object sender, RoutedEventArgs e) => IrParaLinha();

    private void AoConsultarPosicao(object sender, RoutedEventArgs e) => AnunciarPosicao();

    private void AoAlternarModoTab(object sender, RoutedEventArgs e) => AlternarModoTab();

    private void AoBuscar(object sender, RoutedEventArgs e) => Painel.AbrirBusca(comSubstituicao: false);

    private void AoSubstituir(object sender, RoutedEventArgs e) => Painel.AbrirBusca(comSubstituicao: true);

    private void AoDesfazer(object sender, RoutedEventArgs e) => Painel.ExecutarAcao("desfazer");

    private void AoRefazer(object sender, RoutedEventArgs e) => Painel.ExecutarAcao("refazer");

    private void AoFocarEditor(object sender, RoutedEventArgs e) => Painel.FocarEditor();
}
