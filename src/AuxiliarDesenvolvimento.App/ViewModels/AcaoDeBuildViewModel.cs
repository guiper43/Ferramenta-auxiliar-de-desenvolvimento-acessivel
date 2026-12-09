using AuxiliarDesenvolvimento.Aplicacao.Builds;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed partial class AcaoDeBuildViewModel(AcaoDeBuild acao) : ObservableObject
{
    private const string OrientacaoSemFerramenta = "Escolha Maven ou Gradle em Ferramenta de build.";

    [ObservableProperty]
    private string conteudo = string.Empty;

    [ObservableProperty]
    private string conteudoEmExecucao = string.Empty;

    [ObservableProperty]
    private string nomeAcessivel = string.Empty;

    [ObservableProperty]
    private string ajuda = OrientacaoSemFerramenta;

    [ObservableProperty]
    private string ajudaDoMenu = OrientacaoSemFerramenta;

    public AcaoDeBuild Acao { get; } = acao;

    [ObservableProperty]
    private bool emExecucao;

    public void DefinirEmExecucao(bool valor) => EmExecucao = valor;

    public void Atualizar(FerramentaDeBuild? ferramenta)
    {
        var exibida = ferramenta ?? FerramentaDeBuild.Gradle;
        var comando = ComandosDeBuild.NomeDoComando(exibida, Acao);
        var comandoComTecla = ComTeclaDeAcesso(comando, exibida);
        Conteudo = $"Executar {comandoComTecla}";
        ConteudoEmExecucao = $"Parar {comandoComTecla}";
        NomeAcessivel = $"Executar {comando}";
        var explicacao = ferramenta is { } escolhida ? ComandosDeBuild.Explicar(escolhida, Acao) : null;
        Ajuda = explicacao is null
            ? OrientacaoSemFerramenta
            : $"{explicacao} Fica pressionado enquanto o build roda; acionar de novo cancela o build.";
        AjudaDoMenu = explicacao is null
            ? OrientacaoSemFerramenta
            : $"{explicacao} Enquanto o build roda, o item passa a começar por Parar; acionar de novo cancela o build.";
    }

    private string ComTeclaDeAcesso(string comando, FerramentaDeBuild ferramenta)
    {
        var (palavra, posicaoNaPalavra) = (ferramenta, Acao) switch
        {
            (_, AcaoDeBuild.LimparEConstruir) => ("clean", 0),
            (FerramentaDeBuild.Maven, AcaoDeBuild.Construir) => ("install", 0),
            (FerramentaDeBuild.Maven, AcaoDeBuild.ConstruirComDetalhes) => ("X", 0),
            (FerramentaDeBuild.Maven, AcaoDeBuild.TestarComDetalhes) => ("useFile", 0),
            (_, AcaoDeBuild.Construir) => ("build", 0),
            (_, AcaoDeBuild.ConstruirComDetalhes) => ("info", 0),
            (_, AcaoDeBuild.TestarComDetalhes) => ("stacktrace", 4),
            (_, AcaoDeBuild.Testar) => ("test", 0),
            _ => ("classe", 2),
        };
        var inicioDaPalavra = comando.IndexOf(palavra, StringComparison.Ordinal);
        return inicioDaPalavra < 0 ? comando : comando.Insert(inicioDaPalavra + posicaoNaPalavra, "_");
    }
}
