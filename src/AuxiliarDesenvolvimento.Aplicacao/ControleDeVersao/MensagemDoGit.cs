namespace AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;

public static class MensagemDoGit
{
    private const int MaximoDeLinhas = 4;

    public static string Resumir(string erro, string saida)
    {
        var linhas = Relevantes(erro);
        if (linhas.Count == 0)
        {
            linhas = Relevantes(saida);
        }

        return linhas.Count == 0 ? "O Git não informou o motivo." : string.Join(" ", linhas.Take(MaximoDeLinhas));
    }

    public static string NormalizarMensagemDeCommit(string mensagem) =>
        string.Join("\n", mensagem.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n').Select(linha => linha.TrimEnd())).Trim('\n');

    private static List<string> Relevantes(string texto) =>
        texto.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n')
            .Select(linha => linha.Trim())
            .Where(linha => linha.Length > 0 && !linha.StartsWith("hint:", StringComparison.OrdinalIgnoreCase))
            .ToList();
}
