namespace AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

public enum SituacaoDoSalvamento
{
    Gravado,
    SemAlteracoes,
    EmAndamento,
    ForaDoRepositorio,
    LocalAlterado,
    FormatoNaoEditavel,
    AlteradoExternamente,
    Removido,
    SomenteLeitura,
    SemPermissao,
    AcimaDoLimite,
    CaractereNaoRepresentavel,
    CaractereNulo,
    GravacaoNaoConfirmada,
    Falha,
}

public sealed record ResultadoDaGravacao(SituacaoDoSalvamento Situacao, ImpressaoDoConteudo? NovaImpressao = null, string? Detalhe = null, string? Aviso = null)
{
    public static ResultadoDaGravacao Gravado(ImpressaoDoConteudo impressao) => new(SituacaoDoSalvamento.Gravado, impressao);
}

public interface IArquivoDeTexto
{
    Task<ConteudoEmDisco> LerAsync(string caminho, CancellationToken cancelamento = default);

    Task<ResultadoDaGravacao> GravarAsync(
        string caminho,
        string localEsperado,
        string texto,
        FormatoDoArquivo formato,
        ImpressaoDoConteudo? impressaoEsperada,
        CancellationToken cancelamento = default);
}
