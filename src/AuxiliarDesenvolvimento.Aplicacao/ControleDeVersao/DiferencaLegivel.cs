using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;

public sealed record TrechoDaDiferenca(int Linha, string Descricao);

public sealed partial record DiferencaLegivel(string Resumo, string Texto, IReadOnlyList<TrechoDaDiferenca> Trechos)
{
    public const string AvisoDeArquivoBinario = "Arquivo binário: as diferenças não podem ser exibidas como texto.";

    public static DiferencaLegivel DeDiffUnificado(string diff)
    {
        var linhas = Linhas(diff);
        if (linhas.Any(linha => linha.StartsWith("Binary files ", StringComparison.Ordinal) || linha == "GIT binary patch"))
        {
            return Binario();
        }

        var trechos = new List<TrechoBruto>();
        TrechoBruto? atual = null;
        foreach (var linha in linhas)
        {
            if (CabecalhoDoTrecho().Match(linha) is { Success: true } cabecalho)
            {
                atual = new TrechoBruto(Numero(cabecalho.Groups["antiga"].Value), Numero(cabecalho.Groups["nova"].Value));
                trechos.Add(atual);
                continue;
            }

            if (linha.StartsWith("diff --git ", StringComparison.Ordinal))
            {
                atual = null;
                continue;
            }

            atual?.Linhas.Add(linha.Length == 0 ? " " : linha);
        }

        return Montar(trechos);
    }

    public static DiferencaLegivel DeArquivoNovo(string conteudo)
    {
        if (conteudo.Contains('\0'))
        {
            return Binario();
        }

        var trecho = new TrechoBruto(0, 1);
        trecho.Linhas.AddRange(Linhas(conteudo).Select(linha => "+" + linha));
        return Montar(trecho.Linhas.Count == 0 ? [] : [trecho]);
    }

    public static DiferencaLegivel DeArquivoEmConflito(string conteudo)
    {
        if (conteudo.Contains('\0'))
        {
            return Binario();
        }

        var texto = new StringBuilder();
        var inicios = new List<int>();
        var numero = 0;
        foreach (var linha in Linhas(conteudo))
        {
            numero++;
            if (linha.StartsWith("<<<<<<<", StringComparison.Ordinal))
            {
                inicios.Add(numero);
            }

            texto.AppendLine($"Linha {numero}: {linha}");
        }

        var resumo = inicios.Count switch
        {
            0 => "Arquivo em conflito, sem marcadores de conflito no conteúdo.",
            1 => "Arquivo em conflito, 1 conflito marcado.",
            var total => $"Arquivo em conflito, {total} conflitos marcados.",
        };
        var trechos = inicios.Select((inicio, indice) => new TrechoDaDiferenca(inicio, $"Conflito {indice + 1} de {inicios.Count}, linha {inicio}.")).ToList();
        return new DiferencaLegivel(resumo, texto.ToString().TrimEnd(), trechos);
    }

    private static DiferencaLegivel Montar(IReadOnlyList<TrechoBruto> trechos)
    {
        var adicionadas = trechos.Sum(trecho => trecho.Linhas.Count(linha => linha[0] == '+'));
        var removidas = trechos.Sum(trecho => trecho.Linhas.Count(linha => linha[0] == '-'));
        if (trechos.Count == 0)
        {
            return new DiferencaLegivel("Sem diferenças de conteúdo.", "Sem diferenças de conteúdo.", []);
        }

        var texto = new StringBuilder();
        var marcadores = new List<TrechoDaDiferenca>();
        var linhaDoTexto = 0;
        for (var indice = 0; indice < trechos.Count; indice++)
        {
            var trecho = trechos[indice];
            var adicionadasNoTrecho = trecho.Linhas.Count(linha => linha[0] == '+');
            var removidasNoTrecho = trecho.Linhas.Count(linha => linha[0] == '-');
            var descricao = $"Trecho {indice + 1} de {trechos.Count}, a partir da linha {Math.Max(trecho.InicioNovo, 1)}: {Contagem(adicionadasNoTrecho, removidasNoTrecho)}.";
            linhaDoTexto++;
            marcadores.Add(new TrechoDaDiferenca(linhaDoTexto, descricao));
            texto.AppendLine(descricao);

            var antiga = trecho.InicioAntigo;
            var nova = trecho.InicioNovo;
            foreach (var linha in trecho.Linhas)
            {
                var conteudo = linha[1..];
                var descrita = linha[0] switch
                {
                    '+' => $"Adicionada {nova++}: {conteudo}",
                    '-' => $"Removida {antiga++}: {conteudo}",
                    '\\' => "Sem quebra de linha no fim do arquivo.",
                    _ => $"Linha {AvancarContexto(ref antiga, ref nova)}: {conteudo}",
                };
                linhaDoTexto++;
                texto.AppendLine(descrita);
            }
        }

        var resumo = $"{Contagem(adicionadas, removidas)}, em {(trechos.Count == 1 ? "1 trecho" : $"{trechos.Count} trechos")}.";
        return new DiferencaLegivel(resumo, texto.ToString().TrimEnd(), marcadores);
    }

    private static int AvancarContexto(ref int antiga, ref int nova)
    {
        antiga++;
        return nova++;
    }

    private static string Contagem(int adicionadas, int removidas) => (adicionadas, removidas) switch
    {
        (0, 0) => "sem linhas alteradas",
        (_, 0) => Linhas(adicionadas, "adicionada"),
        (0, _) => Linhas(removidas, "removida"),
        _ => $"{Linhas(adicionadas, "adicionada")} e {Linhas(removidas, "removida")}",
    };

    private static string Linhas(int quantidade, string acao) => quantidade == 1 ? $"1 linha {acao}" : $"{quantidade} linhas {acao}s";

    private static DiferencaLegivel Binario() => new(AvisoDeArquivoBinario, AvisoDeArquivoBinario, []);

    private static List<string> Linhas(string texto)
    {
        var linhas = texto.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').ToList();
        if (linhas.Count > 0 && linhas[^1].Length == 0)
        {
            linhas.RemoveAt(linhas.Count - 1);
        }

        return linhas;
    }

    private static int Numero(string valor) => int.Parse(valor, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^@@ -(?<antiga>\d+)(?:,\d+)? \+(?<nova>\d+)(?:,\d+)? @@")]
    private static partial Regex CabecalhoDoTrecho();

    private sealed class TrechoBruto(int inicioAntigo, int inicioNovo)
    {
        public int InicioAntigo { get; } = inicioAntigo;

        public int InicioNovo { get; } = inicioNovo;

        public List<string> Linhas { get; } = [];
    }
}
