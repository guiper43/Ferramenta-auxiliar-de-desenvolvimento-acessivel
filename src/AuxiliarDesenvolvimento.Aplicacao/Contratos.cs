using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao;

public interface IRepositorioStore
{
    Task<CadastroCarregado> CarregarAsync(CancellationToken cancelamento = default);

    Task SalvarAsync(IReadOnlyList<Repositorio> repositorios, CancellationToken cancelamento = default);
}

public interface IConfiguracoesStore
{
    Task<ConfiguracoesDaAplicacao> CarregarAsync(CancellationToken cancelamento = default);

    Task SalvarAsync(ConfiguracoesDaAplicacao configuracoes, CancellationToken cancelamento = default);
}

public interface IGitRepositoryInfo
{
    Task<InformacoesDoGit?> ObterAsync(string pasta, CancellationToken cancelamento = default);

    Task<IReadOnlyList<string>> ListarArquivosAsync(string raiz, CancellationToken cancelamento = default);
}

public sealed record CadastroCarregado(IReadOnlyList<Repositorio> Repositorios, bool RecuperadoDaCopia);

public sealed record ConfiguracoesDaAplicacao(string? CaminhoDoScriptDeSincronizacao)
{
    public static ConfiguracoesDaAplicacao Vazia { get; } = new(CaminhoDoScriptDeSincronizacao: null);
}

public sealed record InformacoesDoGit(string Raiz, string? UrlDoOrigin, int TamanhoDoHash);
