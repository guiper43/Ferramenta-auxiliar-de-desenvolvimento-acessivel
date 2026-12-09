namespace AuxiliarDesenvolvimento.Aplicacao.Codigo;

public static class BuscaDeArquivos
{
    private static readonly string[] PastasIgnoradasEmQualquerNivel = [".git", "node_modules"];
    private static readonly string[] PastasDeSaidaDeBuild = ["target", "build"];
    private static readonly string[] LinguagensDeFontes = ["java", "kotlin", "groovy", "scala", "resources"];

    public static IReadOnlyList<string> RemoverIgnorados(IEnumerable<string> arquivosRelativos) =>
        [.. arquivosRelativos
            .Select(arquivo => arquivo.Replace('\\', '/'))
            .Where(arquivo => !Ignorado(arquivo))
            .Order(StringComparer.OrdinalIgnoreCase)];

    public static IReadOnlyList<string> Buscar(IEnumerable<string> arquivosRelativos, string termo)
    {
        var termoNormalizado = termo.Trim().Replace('\\', '/');
        if (termoNormalizado.Length == 0)
        {
            return [.. arquivosRelativos];
        }

        return [.. arquivosRelativos
            .Select(arquivo => (Arquivo: arquivo, Relevancia: Relevancia(arquivo, termoNormalizado)))
            .Where(item => item.Relevancia is not null)
            .OrderBy(item => item.Relevancia)
            .ThenBy(item => item.Arquivo, StringComparer.OrdinalIgnoreCase)
            .Select(item => item.Arquivo)];
    }

    private static bool Ignorado(string arquivo)
    {
        var pastas = arquivo.Split('/')[..^1];
        var fimDaRaizDeFontes = FimDaRaizDeFontes(pastas);
        return pastas.Any(pasta => PastasIgnoradasEmQualquerNivel.Contains(pasta, StringComparer.OrdinalIgnoreCase))
            || pastas[..fimDaRaizDeFontes].Any(pasta => PastasDeSaidaDeBuild.Contains(pasta, StringComparer.OrdinalIgnoreCase));
    }

    private static int FimDaRaizDeFontes(string[] pastas)
    {
        for (var indice = 0; indice + 2 < pastas.Length; indice++)
        {
            if (pastas[indice].Equals("src", StringComparison.OrdinalIgnoreCase)
                && !PastasDeSaidaDeBuild.Contains(pastas[indice + 1], StringComparer.OrdinalIgnoreCase)
                && LinguagensDeFontes.Contains(pastas[indice + 2], StringComparer.OrdinalIgnoreCase))
            {
                return indice;
            }
        }

        return pastas.Length;
    }

    private static int? Relevancia(string arquivo, string termo)
    {
        if (arquivo.Equals(termo, StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        var nome = arquivo[(arquivo.LastIndexOf('/') + 1)..];
        if (nome.Equals(termo, StringComparison.OrdinalIgnoreCase))
        {
            return 1;
        }

        if (nome.StartsWith(termo, StringComparison.OrdinalIgnoreCase))
        {
            return 2;
        }

        if (nome.Contains(termo, StringComparison.OrdinalIgnoreCase))
        {
            return 3;
        }

        return arquivo.Contains(termo, StringComparison.OrdinalIgnoreCase) ? 4 : null;
    }
}
