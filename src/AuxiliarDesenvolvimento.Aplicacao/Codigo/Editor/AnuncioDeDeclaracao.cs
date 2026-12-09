namespace AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

public static class AnuncioDeDeclaracao
{
    public const int LimiteDoNome = 200;

    public static string Descrever(string situacao, string? tipoDeclaracao = null, string? nomeDeclaracao = null, int? linha = null) =>
        situacao switch
        {
            "encontrada" when !string.IsNullOrWhiteSpace(tipoDeclaracao) && !string.IsNullOrWhiteSpace(nomeDeclaracao) && linha is >= 1 =>
                $"{tipoDeclaracao} {Limitar(nomeDeclaracao)}, linha {linha}.",
            "semAnterior" => "Não há declaração anterior.",
            "semProxima" => "Não há próxima declaração.",
            "semDeclaracoes" => "Nenhuma declaração encontrada neste arquivo.",
            "semDeclaracoesComErro" => "Nenhuma declaração Java reconhecida; o arquivo contém trechos incompletos.",
            "analisando" => "Analisando a estrutura Java do arquivo. Aguarde.",
            "linguagemNaoSuportada" => "Navegação entre declarações disponível apenas para arquivos Java.",
            _ => "A análise estrutural Java está indisponível no momento.",
        };

    private static string Limitar(string texto)
    {
        var limpo = texto.ReplaceLineEndings(" ").Trim();
        return limpo.Length <= LimiteDoNome ? limpo : limpo[..(LimiteDoNome - 1)] + "…";
    }
}
