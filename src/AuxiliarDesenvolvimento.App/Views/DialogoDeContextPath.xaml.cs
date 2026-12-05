using System.Windows;
using AuxiliarDesenvolvimento.Aplicacao;

namespace AuxiliarDesenvolvimento.App.Views;

public partial class DialogoDeContextPath : Window
{
    public const string CamposAlterados = "A escolha mudou enquanto o destino era conferido. Confira o destino e salve de novo.";

    private readonly Func<string?, Resultado<string>> avaliar;
    private int consulta;
    private bool salvando;

    public DialogoDeContextPath(string nomeDoRepositorio, string? caminhoAtual, Func<string?, Resultado<string>> avaliar)
    {
        InitializeComponent();
        this.avaliar = avaliar;
        Title = $"Configurar ContextPath de {nomeDoRepositorio}";
        Seletor.Iniciar(caminhoAtual);
        AtualizarDestino(this, EventArgs.Empty);
        Loaded += (_, _) => Seletor.FocarNoPrimeiroCampoAfetado();
    }

    public EscolhaDeContextPath? Escolha { get; private set; }

    private async void AtualizarDestino(object? sender, EventArgs e)
    {
        var numero = ++consulta;
        var destino = await AvaliarAsync(Seletor.CaminhoExistente);
        if (numero != consulta)
        {
            return;
        }

        CampoDestino.Text = destino.Valor ?? string.Empty;
        CampoSituacao.Text = destino.Sucesso ? "Pronto para salvar." : destino.Mensagem;
    }

    private Task<Resultado<string>> AvaliarAsync(string? caminho) => Task.Run(() => avaliar(caminho));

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
        var caminho = Seletor.CaminhoExistente;
        var destino = await AvaliarAsync(caminho);
        if (!IsVisible)
        {
            return;
        }

        if (numero != consulta)
        {
            MessageBox.Show(this, CamposAlterados, "Não foi possível salvar", MessageBoxButton.OK, MessageBoxImage.Information);
            Seletor.FocarNoPrimeiroCampoAfetado();
            return;
        }

        if (!destino.Sucesso)
        {
            MessageBox.Show(this, destino.Mensagem, "Não foi possível salvar", MessageBoxButton.OK, MessageBoxImage.Warning);
            Seletor.FocarNoPrimeiroCampoAfetado();
            return;
        }

        Escolha = new EscolhaDeContextPath(caminho);
        DialogResult = true;
    }
}

public sealed record EscolhaDeContextPath(string? CaminhoExistente);
