using System.Text.RegularExpressions;

namespace AuxiliarDesenvolvimento.Aplicacao.Depuracao;

public enum SituacaoDoLocal
{
    Encontrado,
    Ausente,
    Ambiguo,
}

public sealed record LocalNoRepositorio(SituacaoDoLocal Situacao, string? Arquivo, IReadOnlyList<string> Candidatos);

public static partial class LocalizacaoDoFonte
{
    public static string? CaminhoDoPacote(string caminhoRelativo)
    {
        var correspondencia = RaizDeFontes().Match(caminhoRelativo.Replace('\\', '/'));
        return correspondencia.Success ? correspondencia.Groups["pacote"].Value : null;
    }

    public static LocalNoRepositorio Resolver(IEnumerable<string> arquivosDoRepositorio, string caminhoDoFonte)
    {
        var fonte = caminhoDoFonte.Replace('\\', '/');
        var candidatos = ArquivosDoPacote(arquivosDoRepositorio, fonte);
        return candidatos.Count switch
        {
            0 => new LocalNoRepositorio(SituacaoDoLocal.Ausente, null, candidatos),
            1 => new LocalNoRepositorio(SituacaoDoLocal.Encontrado, candidatos[0], candidatos),
            _ => new LocalNoRepositorio(SituacaoDoLocal.Ambiguo, null, candidatos),
        };
    }

    public static IReadOnlyList<string> ArquivosDoPacote(IEnumerable<string> arquivosDoRepositorio, string caminhoDoPacote) =>
        [.. arquivosDoRepositorio
            .Select(arquivo => arquivo.Replace('\\', '/'))
            .Where(arquivo => CaminhoDoPacote(arquivo) is { } pacote && pacote.Equals(caminhoDoPacote, StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.OrdinalIgnoreCase)];

    [GeneratedRegex(@"(?:^|/)src/(?:main|test)/java/(?<pacote>.+\.java)$", RegexOptions.IgnoreCase)]
    private static partial Regex RaizDeFontes();
}

public static class RegrasDeBreakpoint
{
    public static string? MotivoDeRecusa(string caminhoRelativo, string textoDaLinha)
    {
        if (LocalizacaoDoFonte.CaminhoDoPacote(caminhoRelativo) is null)
        {
            return "breakpoints só valem para arquivos .java dentro de src/main/java ou src/test/java";
        }

        var linha = textoDaLinha.Trim();
        if (linha.Length == 0)
        {
            return "a linha está em branco";
        }

        if (linha.StartsWith("//", StringComparison.Ordinal) || linha.StartsWith("/*", StringComparison.Ordinal) || linha.StartsWith('*'))
        {
            return "a linha é um comentário";
        }

        if (linha.StartsWith("package ", StringComparison.Ordinal))
        {
            return "a linha declara o pacote";
        }

        return linha.StartsWith("import ", StringComparison.Ordinal) ? "a linha é um import" : null;
    }
}
