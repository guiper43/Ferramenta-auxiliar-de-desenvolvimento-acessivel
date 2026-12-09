using System.Text.RegularExpressions;

namespace AuxiliarDesenvolvimento.Aplicacao.Aplicacoes;

public sealed partial record VariavelDeAmbiente(string Nome, string? Valor)
{
    public bool Disponivel => Valor is not null;

    public override string ToString() => Disponivel ? Nome : $"{Nome} (valor indisponível)";

    public static bool NomeValido(string nome) => NomePermitido().IsMatch(nome);

    public static string Descrever(int quantidade) =>
        quantidade == 1 ? "1 variável de ambiente" : $"{quantidade} variáveis de ambiente";

    public static string? Validar(IReadOnlyList<VariavelDeAmbiente> variaveis)
    {
        foreach (var variavel in variaveis)
        {
            if (!NomeValido(variavel.Nome))
            {
                return $"O nome {variavel.Nome} não é aceito. Use letras sem acento, dígitos e sublinhado, sem começar por dígito.";
            }

            if (variavel.Valor is null)
            {
                return $"O valor de {variavel.Nome} não pôde ser lido neste usuário do Windows. Informe o valor de novo ou remova a variável.";
            }

            if (variavel.Valor.Contains('\0'))
            {
                return $"O valor de {variavel.Nome} tem um caractere nulo, que o Windows não aceita.";
            }
        }

        var repetida = variaveis
            .GroupBy(variavel => variavel.Nome, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(grupo => grupo.Count() > 1);
        return repetida is null ? null : $"A variável {repetida.Key} aparece mais de uma vez.";
    }

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z0-9_]{0,254}\z")]
    private static partial Regex NomePermitido();
}
