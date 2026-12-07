using System.Text.RegularExpressions;

namespace AuxiliarDesenvolvimento.Aplicacao.Aplicacoes;

public sealed record PerfisDoSpring(IReadOnlyList<string> Disponiveis, string? AtivoPorPadrao)
{
    public static PerfisDoSpring Nenhum { get; } = new([], null);
}

public static partial class DetectorDePerfis
{
    public const string PastaDeRecursos = "src/main/resources";

    public static PerfisDoSpring Detectar(string raiz)
    {
        var pasta = Path.Combine(raiz, PastaDeRecursos);
        if (!Directory.Exists(pasta))
        {
            return PerfisDoSpring.Nenhum;
        }

        try
        {
            var perfis = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            string? ativo = null;
            var arquivos = Directory.EnumerateFiles(pasta, "application*.*")
                .Select(Path.GetFileName)
                .OfType<string>()
                .OrderBy(nome => nome.EndsWith(".properties", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(nome => nome, StringComparer.OrdinalIgnoreCase);
            foreach (var nome in arquivos)
            {
                var arquivo = Path.Combine(pasta, nome);
                if (ArquivoDePerfil().Match(nome) is { Success: true } doNome && NomeValido(doNome.Groups[1].Value))
                {
                    perfis.Add(doNome.Groups[1].Value);
                }

                if (!ArquivoDeConfiguracao().IsMatch(nome))
                {
                    continue;
                }

                var linhas = File.ReadAllLines(arquivo);
                foreach (var perfil in LerPerfisDeclarados(linhas))
                {
                    perfis.Add(perfil);
                }

                if (nome.StartsWith("application.", StringComparison.OrdinalIgnoreCase))
                {
                    ativo ??= LerPerfisAtivos(linhas);
                }
            }

            return new PerfisDoSpring([.. perfis], ativo);
        }
        catch (Exception falha) when (falha is IOException or UnauthorizedAccessException)
        {
            return PerfisDoSpring.Nenhum;
        }
    }

    public static bool NomeValido(string perfil) => NomeDePerfil().IsMatch(perfil);

    public static IEnumerable<string> LerPerfisDeclarados(IEnumerable<string> linhas)
    {
        foreach (var linha in linhas)
        {
            if (DeclaracaoDePerfil().Match(linha) is { Success: true } declaracao)
            {
                foreach (var perfil in Separar(declaracao.Groups[1].Value))
                {
                    yield return perfil;
                }
            }
        }
    }

    public static string? LerPerfisAtivos(IReadOnlyList<string> linhas)
    {
        var recuoDoBlocoDePerfis = -1;
        foreach (var linha in linhas)
        {
            if (PropriedadeAtiva().Match(linha) is { Success: true } propriedade)
            {
                return Juntar(propriedade.Groups[1].Value);
            }

            var recuo = linha.Length - linha.TrimStart().Length;
            if (BlocoDePerfis().IsMatch(linha))
            {
                recuoDoBlocoDePerfis = recuo;
                continue;
            }

            if (recuoDoBlocoDePerfis < 0 || string.IsNullOrWhiteSpace(linha))
            {
                continue;
            }

            if (recuo <= recuoDoBlocoDePerfis)
            {
                recuoDoBlocoDePerfis = -1;
            }
            else if (ChaveAtiva().Match(linha) is { Success: true } chave)
            {
                return Juntar(chave.Groups[1].Value);
            }
        }

        return null;
    }

    private static string? Juntar(string valor) =>
        Separar(valor).ToList() is { Count: > 0 } perfis ? string.Join(", ", perfis) : null;

    private static IEnumerable<string> Separar(string valor)
    {
        var limpo = valor.Trim().Trim('"', '\'');
        if (Substituicao().Match(limpo) is { Success: true } substituicao)
        {
            limpo = substituicao.Groups[1].Value;
        }

        return limpo.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(perfil => perfil.Trim('"', '\''))
            .Where(NomeValido);
    }

    [GeneratedRegex(@"\Aapplication-(.+)\.(?:properties|ya?ml)\z", RegexOptions.IgnoreCase)]
    private static partial Regex ArquivoDePerfil();

    [GeneratedRegex(@"\Aapplication(?:-.+)?\.(?:properties|ya?ml)\z", RegexOptions.IgnoreCase)]
    private static partial Regex ArquivoDeConfiguracao();

    [GeneratedRegex(@"\A[\p{L}\p{N}_.\-]+\z")]
    private static partial Regex NomeDePerfil();

    [GeneratedRegex(@"\A\s*(?:spring\.config\.activate\.)?on-profile\s*[:=]\s*(.+?)\s*\z")]
    private static partial Regex DeclaracaoDePerfil();

    [GeneratedRegex(@"\A\s*spring\.profiles\.active\s*[:=]\s*(.+?)\s*\z")]
    private static partial Regex PropriedadeAtiva();

    [GeneratedRegex(@"\A\s*profiles\s*:\s*\z")]
    private static partial Regex BlocoDePerfis();

    [GeneratedRegex(@"\A\s*active\s*:\s*(.+?)\s*\z")]
    private static partial Regex ChaveAtiva();

    [GeneratedRegex(@"\A\$\{[^:}]*:([^}]*)\}\z")]
    private static partial Regex Substituicao();
}
