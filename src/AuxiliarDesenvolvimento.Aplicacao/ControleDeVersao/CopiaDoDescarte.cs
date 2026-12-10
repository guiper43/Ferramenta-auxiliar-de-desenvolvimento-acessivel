namespace AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;

public sealed record CopiaDeArquivo(string Caminho, byte[]? Conteudo, string? EntradaNoIndice, bool IntencaoDeAdicionar);

public sealed record CopiaDoDescarte(IReadOnlyList<CopiaDeArquivo> Arquivos)
{
    public string? Cabeca { get; init; }
    public AlteracaoNoGit? Alteracao { get; init; }
    public string? PastaDeRecuperacao { get; init; }
}

public sealed class RestauracaoParcialException(string mensagem, string impressao, Exception causa) : FalhaDeOperacaoException(mensagem, causa)
{
    public string Impressao { get; } = impressao;
}
