using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

namespace AuxiliarDesenvolvimento.App.Editor.Views;

public partial class PainelTextBoxReferencia : UserControl
{
    public const string OperacaoDeEdicao = "Edição até a renderização do WPF";
    private bool carregandoDocumento;
    private bool medicaoDeEdicaoPendente;
    private int geracaoDoDocumento;
    private int ultimaLinha = 1;
    private int ultimaColuna = 1;
    private int totalDeLinhas = 1;
    private int tamanhoSelecao;

    public PainelTextBoxReferencia()
    {
        InitializeComponent();
    }

    public event EventHandler<string>? ConteudoAlterado;

    public event EventHandler<PosicaoTextual>? PosicaoAtualizada;

    public event EventHandler<bool>? ModoTabAlterado;

    public event EventHandler<string>? AtalhoReservadoAcionado;

    public event EventHandler<string>? MensagemDeStatus;

    public event EventHandler<(string Operacao, double DuracaoMs, int ComprimentoEmCaracteres)>? MedicaoRegistrada;

    public bool TabMoveFoco => !EditorTexto.AcceptsTab;

    public int LinhaAtual => ultimaLinha;

    public int ColunaAtual => ultimaColuna;

    public int TotalDeLinhas => totalDeLinhas;

    public int TamanhoSelecao => tamanhoSelecao;

    public string TextoAtual => EditorTexto.Text;

    public bool BuscaVisivel => BarraDeBusca.Visibility == Visibility.Visible;

    public void CarregarDocumento(string texto, bool tabMoveFoco)
    {
        var cronometro = Stopwatch.StartNew();
        carregandoDocumento = true;
        geracaoDoDocumento++;
        medicaoDeEdicaoPendente = false;
        try
        {
            EditorTexto.Text = texto;
            EditorTexto.CaretIndex = 0;
            EditorTexto.AcceptsTab = !tabMoveFoco;
        }
        finally
        {
            carregandoDocumento = false;
        }

        cronometro.Stop();
        AtualizarPosicao();
        MedicaoRegistrada?.Invoke(this, ("Abertura de exemplo", cronometro.Elapsed.TotalMilliseconds, EditorTexto.Text.Length));
    }

    public void DefinirModoTab(bool tabMoveFoco, bool notificar)
    {
        EditorTexto.AcceptsTab = !tabMoveFoco;
        if (notificar)
        {
            ModoTabAlterado?.Invoke(this, tabMoveFoco);
        }
    }

    public void FocarEditor()
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => EditorTexto.Focus());
    }

    public void IrParaLinha(int numeroLinha)
    {
        var indice = AnalisadorDePosicaoTextBox.IndiceDaLinha(EditorTexto.Text, numeroLinha);
        EditorTexto.CaretIndex = indice;
        EditorTexto.SelectionLength = 0;
        var indiceLinha = EditorTexto.GetLineIndexFromCharacterIndex(indice);
        if (indiceLinha >= 0)
        {
            EditorTexto.ScrollToLine(indiceLinha);
        }

        AtualizarPosicao();
        FocarEditor();
    }

    public void AbrirBusca(bool comSubstituicao)
    {
        BarraDeBusca.Visibility = Visibility.Visible;
        PainelSubstituicao.Visibility = comSubstituicao ? Visibility.Visible : Visibility.Collapsed;
        if (EditorTexto.SelectionLength > 0 && !EditorTexto.SelectedText.Contains('\n'))
        {
            CampoBusca.Text = EditorTexto.SelectedText;
        }

        CampoBusca.Focus();
        CampoBusca.SelectAll();
        MensagemDeStatus?.Invoke(this, comSubstituicao
            ? "Busca e substituição abertas no TextBox. Pressione Escape para retornar ao editor."
            : "Busca aberta no TextBox. Pressione Escape para retornar ao editor.");
    }

    public void FecharBuscaERetornarFoco()
    {
        BarraDeBusca.Visibility = Visibility.Collapsed;
        PainelSubstituicao.Visibility = Visibility.Collapsed;
        EditorTexto.Focus();
        MensagemDeStatus?.Invoke(this, $"Busca fechada. Cursor na linha {ultimaLinha}, coluna {ultimaColuna}.");
    }

    public void Desfazer()
    {
        if (EditorTexto.CanUndo)
        {
            EditorTexto.Undo();
            MensagemDeStatus?.Invoke(this, "Alteração desfeita no TextBox.");
        }
        else
        {
            MensagemDeStatus?.Invoke(this, "Nada para desfazer no TextBox.");
        }
    }

    public void Refazer()
    {
        if (EditorTexto.CanRedo)
        {
            EditorTexto.Redo();
            MensagemDeStatus?.Invoke(this, "Alteração refeita no TextBox.");
        }
        else
        {
            MensagemDeStatus?.Invoke(this, "Nada para refazer no TextBox.");
        }
    }

    public void AjustarIndentacao(bool desindentar)
    {
        var cronometro = Stopwatch.StartNew();
        var resultado = AnalisadorDePosicaoTextBox.AjustarIndentacao(
            EditorTexto.Text,
            EditorTexto.SelectionStart,
            EditorTexto.SelectionLength,
            desindentar);

        if (!resultado.Alterou)
        {
            MensagemDeStatus?.Invoke(this, "Nenhuma indentação para remover.");
            return;
        }

        EditorTexto.BeginChange();
        try
        {
            EditorTexto.Text = resultado.TextoResultante;
            EditorTexto.Select(resultado.NovoInicioSelecao, resultado.NovoComprimentoSelecao);
        }
        finally
        {
            EditorTexto.EndChange();
        }

        cronometro.Stop();
        AtualizarPosicao();
        MedicaoRegistrada?.Invoke(this, (desindentar ? "Desindentação" : "Indentação", cronometro.Elapsed.TotalMilliseconds, EditorTexto.Text.Length));
        MensagemDeStatus?.Invoke(this, desindentar ? "Indentação reduzida no TextBox." : "Indentação aplicada no TextBox.");
    }

    public bool BuscarOcorrencia(bool reverso)
    {
        var termo = CampoBusca.Text;
        if (string.IsNullOrEmpty(termo))
        {
            MensagemDeStatus?.Invoke(this, "Informe um texto para buscar.");
            return false;
        }

        var indiceInicial = reverso
            ? EditorTexto.SelectionStart
            : EditorTexto.SelectionStart + EditorTexto.SelectionLength;

        var resultado = AnalisadorDePosicaoTextBox.Buscar(EditorTexto.Text, termo, indiceInicial, reverso);
        if (!resultado.Encontrou)
        {
            MensagemDeStatus?.Invoke(this, $"Nenhuma ocorrência encontrada para '{termo}'.");
            return false;
        }

        EditorTexto.Select(resultado.IndiceInicio, resultado.Comprimento);
        var linhaIndice = EditorTexto.GetLineIndexFromCharacterIndex(resultado.IndiceInicio);
        if (linhaIndice >= 0)
        {
            EditorTexto.ScrollToLine(linhaIndice);
        }

        AtualizarPosicao();
        MensagemDeStatus?.Invoke(this, $"Ocorrência encontrada na linha {ultimaLinha}, coluna {ultimaColuna}.");
        return true;
    }

    public bool SubstituirOcorrenciaAtual()
    {
        var termo = CampoBusca.Text;
        if (string.IsNullOrEmpty(termo))
        {
            MensagemDeStatus?.Invoke(this, "Informe um texto para buscar antes de substituir.");
            return false;
        }

        if (!string.Equals(EditorTexto.SelectedText, termo, StringComparison.OrdinalIgnoreCase))
        {
            if (!BuscarOcorrencia(false))
            {
                return false;
            }
        }

        var inicio = EditorTexto.SelectionStart;
        var substituto = CampoSubstituicao.Text;
        EditorTexto.SelectedText = substituto;
        EditorTexto.Select(inicio, substituto.Length);
        AtualizarPosicao();
        MensagemDeStatus?.Invoke(this, $"Ocorrência substituída na linha {ultimaLinha}, coluna {ultimaColuna}.");
        return true;
    }

    private void AoAlterarTexto(object sender, TextChangedEventArgs e)
    {
        if (carregandoDocumento)
        {
            return;
        }

        MedirEdicaoAteOProximoQuadro();
        AtualizarPosicao();
        ConteudoAlterado?.Invoke(this, EditorTexto.Text);
    }

    private void MedirEdicaoAteOProximoQuadro()
    {
        if (medicaoDeEdicaoPendente || !IsVisible)
        {
            return;
        }

        medicaoDeEdicaoPendente = true;
        var geracaoMedida = geracaoDoDocumento;
        var cronometro = Stopwatch.StartNew();
        Dispatcher.BeginInvoke(DispatcherPriority.Render, () =>
        {
            if (geracaoMedida != geracaoDoDocumento)
            {
                return;
            }

            medicaoDeEdicaoPendente = false;
            if (!IsVisible)
            {
                return;
            }

            MedicaoRegistrada?.Invoke(this, (OperacaoDeEdicao, cronometro.Elapsed.TotalMilliseconds, EditorTexto.Text.Length));
        });
    }

    private void AoAlterarSelecao(object sender, RoutedEventArgs e)
    {
        if (!carregandoDocumento)
        {
            AtualizarPosicao();
        }
    }

    private void AtualizarPosicao()
    {
        var posicao = AnalisadorDePosicaoTextBox.CalcularPosicao(EditorTexto.Text, EditorTexto.CaretIndex);
        ultimaLinha = posicao.Linha;
        ultimaColuna = posicao.Coluna;
        totalDeLinhas = posicao.TotalLinhas;
        tamanhoSelecao = EditorTexto.SelectionLength;
        PosicaoAtualizada?.Invoke(this, posicao);
    }

    private void AoPressionarTeclaNoEditor(object sender, KeyEventArgs e)
    {
        var ctrl = Keyboard.Modifiers == ModifierKeys.Control;
        var semModificadores = Keyboard.Modifiers == ModifierKeys.None;
        var shift = Keyboard.Modifiers == ModifierKeys.Shift;

        if (ctrl && e.Key == Key.M)
        {
            DefinirModoTab(!TabMoveFoco, true);
            e.Handled = true;
            return;
        }

        if (ctrl && e.Key == Key.F)
        {
            AbrirBusca(false);
            e.Handled = true;
            return;
        }

        if (ctrl && e.Key == Key.H)
        {
            AbrirBusca(true);
            e.Handled = true;
            return;
        }

        if (semModificadores && e.Key == Key.F3)
        {
            BuscarOcorrencia(false);
            e.Handled = true;
            return;
        }

        if (shift && e.Key == Key.F3)
        {
            BuscarOcorrencia(true);
            e.Handled = true;
            return;
        }

        if (shift && e.Key == Key.Tab && !TabMoveFoco)
        {
            AjustarIndentacao(true);
            e.Handled = true;
            return;
        }

        if (ctrl && e.Key == Key.S)
        {
            AtalhoReservadoAcionado?.Invoke(this, "Ctrl+S");
            e.Handled = true;
            return;
        }

        if (ctrl && e.Key == Key.O)
        {
            AtalhoReservadoAcionado?.Invoke(this, "Ctrl+O");
            e.Handled = true;
            return;
        }

        if (ctrl && e.Key == Key.G)
        {
            AtalhoReservadoAcionado?.Invoke(this, "Ctrl+G");
            e.Handled = true;
            return;
        }

        if (ctrl && e.Key == Key.L)
        {
            AtalhoReservadoAcionado?.Invoke(this, "Ctrl+L");
            e.Handled = true;
            return;
        }

        if (semModificadores && e.Key == Key.F9)
        {
            AtalhoReservadoAcionado?.Invoke(this, "F9");
            e.Handled = true;
        }
    }

    private void AoPressionarTeclaNaBusca(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            FecharBuscaERetornarFoco();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter && ReferenceEquals(Keyboard.FocusedElement, CampoBusca))
        {
            BuscarOcorrencia(Keyboard.Modifiers == ModifierKeys.Shift);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter && ReferenceEquals(Keyboard.FocusedElement, CampoSubstituicao))
        {
            SubstituirOcorrenciaAtual();
            e.Handled = true;
        }
    }

    private void AoBuscarProxima(object sender, RoutedEventArgs e) => BuscarOcorrencia(false);

    private void AoBuscarAnterior(object sender, RoutedEventArgs e) => BuscarOcorrencia(true);

    private void AoSubstituirAtual(object sender, RoutedEventArgs e) => SubstituirOcorrenciaAtual();

    private void AoFecharBusca(object sender, RoutedEventArgs e) => FecharBuscaERetornarFoco();
}
