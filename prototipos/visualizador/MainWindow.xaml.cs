using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Visualizador;

public partial class MainWindow : Window
{
    private readonly Anunciador anunciador;
    private readonly DispatcherTimer geradorDeSaida;
    private int linhasDeSaidaGeradas;

    public MainWindow()
    {
        InitializeComponent();
        anunciador = new Anunciador(this, CampoUltimoStatus);
        Margem.Acompanhar(Editor);
        geradorDeSaida = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        geradorDeSaida.Tick += (_, _) => AcrescentarSaida();
        geradorDeSaida.Start();
        Closed += (_, _) => geradorDeSaida.Stop();
        Loaded += (_, _) => AbrirArquivoInicial();
    }

    private void AbrirArquivoInicial()
    {
        var argumentos = Environment.GetCommandLineArgs();
        var arquivoDeExemplo = Path.Combine(AppContext.BaseDirectory, "AplicacaoDeExemplo.java");
        Editor.Text = "Nenhum arquivo aberto. Pressione Ctrl+O para abrir um arquivo.";
        if (argumentos.Length > 1)
        {
            AbrirArquivo(argumentos[1]);
        }
        else if (File.Exists(arquivoDeExemplo))
        {
            AbrirArquivo(arquivoDeExemplo);
        }

        Editor.Focus();
    }

    private void AbrirArquivo(string caminho)
    {
        string conteudo;
        try
        {
            conteudo = File.ReadAllText(caminho);
        }
        catch (Exception excecao) when (excecao is IOException or UnauthorizedAccessException or ArgumentException)
        {
            anunciador.AnunciarAposEstabilizarFoco(() => $"Não foi possível abrir o arquivo. {excecao.Message}");
            return;
        }

        Editor.Text = conteudo;
        Editor.CaretIndex = 0;
        Margem.LinhasComBreakpoint.Clear();
        var nome = Path.GetFileName(caminho);
        AutomationProperties.SetName(Editor, $"Código: {nome}");
        Title = $"{nome} - Protótipo do visualizador de código";
        anunciador.AnunciarAposEstabilizarFoco(() => $"{nome} aberto, {Editor.LineCount} linhas.");
    }

    private void TratarAtalho(object sender, KeyEventArgs e)
    {
        var controle = Keyboard.Modifiers == ModifierKeys.Control;
        var semModificador = Keyboard.Modifiers == ModifierKeys.None;
        if (controle && e.Key == Key.O)
        {
            EscolherArquivo();
        }
        else if (controle && e.Key == Key.G)
        {
            IrParaLinha();
        }
        else if (controle && e.Key == Key.L)
        {
            AnunciarLocalizacao();
        }
        else if (semModificador && e.Key == Key.F9 && Editor.IsKeyboardFocused)
        {
            AlternarBreakpoint();
        }
        else if (controle && e.Key == Key.D1)
        {
            VoltarAoCodigo();
        }
        else if (controle && e.Key == Key.D2)
        {
            AbrirSaida();
        }
        else
        {
            return;
        }

        e.Handled = true;
    }

    private void EscolherArquivo()
    {
        var dialogo = new OpenFileDialog { Title = "Abrir arquivo de código" };
        if (dialogo.ShowDialog(this) == true)
        {
            Paineis.SelectedItem = AbaCodigo;
            AbrirArquivo(dialogo.FileName);
            Editor.Focus();
        }
    }

    private void IrParaLinha()
    {
        Paineis.SelectedItem = AbaCodigo;
        var dialogo = new DialogoIrParaLinha(Editor.LineCount, LinhaAtual()) { Owner = this };
        if (dialogo.ShowDialog() == true)
        {
            Editor.CaretIndex = Editor.GetCharacterIndexFromLineIndex(dialogo.LinhaEscolhida - 1);
            Editor.ScrollToLine(dialogo.LinhaEscolhida - 1);
        }

        Editor.Focus();
    }

    private void AnunciarLocalizacao()
    {
        var linha = LinhaAtual();
        var coluna = Editor.CaretIndex - Editor.GetCharacterIndexFromLineIndex(linha - 1) + 1;
        var breakpoint = Margem.LinhasComBreakpoint.Contains(linha) ? "com breakpoint" : "sem breakpoint";
        anunciador.Anunciar($"Linha {linha}, coluna {coluna}, {breakpoint}.");
    }

    private void AlternarBreakpoint()
    {
        var linha = LinhaAtual();
        var marcado = Margem.LinhasComBreakpoint.Add(linha);
        if (!marcado)
        {
            Margem.LinhasComBreakpoint.Remove(linha);
        }

        Margem.InvalidateVisual();
        anunciador.Anunciar(marcado ? $"Breakpoint marcado na linha {linha}." : $"Breakpoint removido da linha {linha}.");
    }

    private void VoltarAoCodigo()
    {
        Paineis.SelectedItem = AbaCodigo;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => Editor.Focus());
    }

    private void AbrirSaida()
    {
        Paineis.SelectedItem = AbaSaida;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => Saida.Focus());
    }

    private void SimularConclusaoDoBuild(object sender, RoutedEventArgs e)
    {
        anunciador.Anunciar($"Build concluído com sucesso às {DateTime.Now:HH:mm:ss}.");
    }

    private void AcrescentarSaida()
    {
        linhasDeSaidaGeradas++;
        Saida.AppendText($"[{DateTime.Now:HH:mm:ss}] linha de saída {linhasDeSaidaGeradas}{Environment.NewLine}");
    }

    private int LinhaAtual() => Editor.GetLineIndexFromCharacterIndex(Editor.CaretIndex) + 1;
}
