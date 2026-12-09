using System.Text.RegularExpressions;
using AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

namespace AuxiliarDesenvolvimento.Aplicacao.Builds;

public sealed partial record ClasseDeTeste(string NomeQualificado, string Modulo, string? Metodo = null)
{
    private static readonly string[] PastasDeTeste = ["src/test/java/", "src/test/kotlin/"];
    private static readonly string[] SufixosDeTeste = ["Test", "Tests", "IT", "TestCase"];

    public string NomeSimples => NomeQualificado[(NomeQualificado.LastIndexOf('.') + 1)..];

    public string Descricao => Modulo.Length == 0 ? NomeQualificado : $"{NomeQualificado}, módulo {Modulo}";

    public string FiltroDoMaven => Metodo is null ? NomeQualificado : $"{NomeQualificado}#{Metodo}";

    public string FiltroDoGradle => Metodo is null ? NomeQualificado : $"{NomeQualificado}.{Metodo}";

    public static ClasseDeTeste? DoArquivo(string arquivoRelativo) => Extrair([arquivoRelativo]).SingleOrDefault();

    public ClasseDeTeste? NoMetodo(DeclaracaoJava? declaracao)
    {
        if (declaracao is not { Tipo: "Método" } || declaracao.Caminho != NomeSimples)
        {
            return null;
        }

        var nome = declaracao.Assinatura.Split('(')[0];
        return NomeDeClasseValido().IsMatch(nome) && !nome.Contains('.') ? this with { Metodo = nome } : null;
    }

    public static IReadOnlyList<ClasseDeTeste> Extrair(IEnumerable<string> arquivosRelativos) =>
        [.. arquivosRelativos
            .Select(arquivo => Interpretar(arquivo.Replace('\\', '/')))
            .OfType<ClasseDeTeste>()
            .Distinct()
            .OrderBy(classe => classe.NomeSimples, StringComparer.OrdinalIgnoreCase)
            .ThenBy(classe => classe.Modulo, StringComparer.OrdinalIgnoreCase)];

    private static ClasseDeTeste? Interpretar(string arquivo)
    {
        var extensao = Path.GetExtension(arquivo);
        if (extensao is not (".java" or ".kt"))
        {
            return null;
        }

        foreach (var pasta in PastasDeTeste)
        {
            if (PosicaoDaPasta(arquivo, pasta) is not { } posicao)
            {
                continue;
            }

            var nome = arquivo[(posicao + pasta.Length)..^extensao.Length].Replace('/', '.');
            var simples = nome[(nome.LastIndexOf('.') + 1)..];
            if (!NomeDeClasseValido().IsMatch(nome) ||
                !SufixosDeTeste.Any(sufixo => simples.EndsWith(sufixo, StringComparison.Ordinal)))
            {
                return null;
            }

            return new ClasseDeTeste(nome, arquivo[..posicao].TrimEnd('/'));
        }

        return null;
    }

    [GeneratedRegex(@"\A(?:[\p{L}\p{Nl}_$][\p{L}\p{Nl}\p{Nd}\p{M}_$]*\.)*[\p{L}\p{Nl}_$][\p{L}\p{Nl}\p{Nd}\p{M}_$]*\z")]
    private static partial Regex NomeDeClasseValido();

    private static int? PosicaoDaPasta(string arquivo, string pasta)
    {
        if (arquivo.StartsWith(pasta, StringComparison.Ordinal))
        {
            return 0;
        }

        var indice = arquivo.IndexOf("/" + pasta, StringComparison.Ordinal);
        return indice < 0 ? null : indice + 1;
    }
}
