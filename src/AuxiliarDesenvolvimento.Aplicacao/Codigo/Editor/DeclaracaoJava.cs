using System.Text.Json.Serialization;

namespace AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

public sealed record DeclaracaoJava(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("assinatura")] string Assinatura,
    [property: JsonPropertyName("tipo")] string Tipo,
    [property: JsonPropertyName("caminho")] string Caminho,
    [property: JsonPropertyName("linha")] int Linha,
    [property: JsonPropertyName("coluna")] int Coluna)
{
    public const int LimiteDoTrechoAnunciado = 200;

    public string Descricao =>
        $"{Tipo} {Limitar(Assinatura)}, linha {Linha}{(string.IsNullOrEmpty(Caminho) ? string.Empty : $", em {Limitar(Caminho)}")}";

    private static string Limitar(string texto)
    {
        if (texto.Length <= LimiteDoTrechoAnunciado)
        {
            return texto;
        }

        var corte = LimiteDoTrechoAnunciado - 1;
        if (char.IsHighSurrogate(texto[corte - 1]))
        {
            corte--;
        }

        return string.Concat(texto.AsSpan(0, corte), "…");
    }
}
