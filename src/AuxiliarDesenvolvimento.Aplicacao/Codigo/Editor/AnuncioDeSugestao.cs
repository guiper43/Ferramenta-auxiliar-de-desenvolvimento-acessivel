namespace AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

public static class AnuncioDeSugestao
{
    public const string Instrucao = "Tab aceita, setas percorrem, Escape fecha.";
    public const int LimiteDaDescricao = 200;

    public static string DescreverFocada(string texto, string? detalhe, int posicao, int total, bool comInstrucao)
    {
        var conteudo = string.IsNullOrWhiteSpace(detalhe) ? texto : $"{texto}, {detalhe}";
        var descricao = $"{Limitar(conteudo)}, {posicao} de {total}.";
        return comInstrucao ? $"Sugestão: {descricao} {Instrucao}" : descricao;
    }

    public static string DescreverAceita(string texto) => $"Sugestão aceita: {Limitar(texto)}.";

    private static string Limitar(string texto)
    {
        var limpo = texto.ReplaceLineEndings(" ").Trim();
        return limpo.Length <= LimiteDaDescricao ? limpo : limpo[..(LimiteDaDescricao - 1)] + "…";
    }
}
