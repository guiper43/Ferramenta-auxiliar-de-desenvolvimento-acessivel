using AuxiliarDesenvolvimento.Aplicacao.Builds;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed partial class AcaoDeBuildViewModel(AcaoDeBuild acao) : ObservableObject
{
    private const string OrientacaoSemFerramenta = "Escolha Maven ou Gradle em Ferramenta de build.";

    [ObservableProperty]
    private string conteudo = string.Empty;

    [ObservableProperty]
    private string nomeAcessivel = string.Empty;

    [ObservableProperty]
    private string ajuda = OrientacaoSemFerramenta;

    public AcaoDeBuild Acao { get; } = acao;

    public void Atualizar(FerramentaDeBuild? ferramenta)
    {
        var exibida = ferramenta ?? FerramentaDeBuild.Gradle;
        var rotulo = $"Executar {ComandosDeBuild.NomeDoComando(exibida, Acao)}";
        Conteudo = ComTeclaDeAcesso(rotulo, exibida);
        NomeAcessivel = rotulo;
        Ajuda = ferramenta is { } escolhida ? ComandosDeBuild.Explicar(escolhida, Acao) : OrientacaoSemFerramenta;
    }

    private string ComTeclaDeAcesso(string rotulo, FerramentaDeBuild ferramenta)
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
        var inicioDaPalavra = rotulo.IndexOf(palavra, StringComparison.Ordinal);
        return inicioDaPalavra < 0 ? rotulo : rotulo.Insert(inicioDaPalavra + posicaoNaPalavra, "_");
    }
}
