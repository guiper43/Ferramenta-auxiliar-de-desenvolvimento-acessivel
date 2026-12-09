namespace AuxiliarDesenvolvimento.Aplicacao.Repositorios;

public static class LimitesDeCaminho
{
    public const int MaximoDaOrigem = 259;
    public const int TamanhoDoHashSha1 = 40;
    public const string SufixoDoDestino = "-context-path";

    private const int MaximoDaPastaGeradaPeloScript = 200;
    private const int SufixoDaPastaDoHistoricoGit = 23;

    public static int MaximoDoDestino(int tamanhoDoHash) =>
        MaximoDaPastaGeradaPeloScript - SufixoDaPastaDoHistoricoGit - tamanhoDoHash;

    public static string MontarDestino(string pastaDePublicacao, string nomeOriginal) =>
        Path.Combine(Path.GetFullPath(pastaDePublicacao), nomeOriginal + SufixoDoDestino);

    public static string? ValidarDestino(string destino, int tamanhoDoHash, bool explicito = false)
    {
        var maximo = MaximoDoDestino(tamanhoDoHash);
        if (destino.Length <= maximo)
        {
            return null;
        }

        var orientacao = explicito ? "Escolha uma pasta com caminho mais curto." : "Use um nome original mais curto.";
        return $"O destino do ContextPath tem {destino.Length} caracteres e o máximo é {maximo}. {orientacao}";
    }

    public static VerificacaoDaOrigem VerificarOrigem(string raiz, IEnumerable<string> arquivosRelativos)
    {
        var longos = arquivosRelativos
            .Select(relativo => Path.Combine(raiz, relativo.Replace('/', Path.DirectorySeparatorChar)))
            .Where(caminho => caminho.Length > MaximoDaOrigem)
            .ToList();
        var maior = longos.MaxBy(caminho => caminho.Length);
        return new VerificacaoDaOrigem(longos.Count, maior);
    }
}

public sealed record VerificacaoDaOrigem(int QuantidadeAcimaDoLimite, string? MaiorCaminho)
{
    public bool TemCaminhosLongos => QuantidadeAcimaDoLimite > 0;

    public string? DescreverAviso() => TemCaminhosLongos
        ? $"{QuantidadeAcimaDoLimite} arquivo(s) têm caminho com mais de {LimitesDeCaminho.MaximoDaOrigem} caracteres e não serão sincronizados. O maior tem {MaiorCaminho!.Length} caracteres: {MaiorCaminho}. Mova o repositório para uma pasta mais curta e use Localizar repositório."
        : null;
}
