using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao;

public interface IRepositorioStore
{
    Task<CadastroCarregado> CarregarAsync(CancellationToken cancelamento = default);

    Task SalvarAsync(IReadOnlyList<Repositorio> repositorios, CancellationToken cancelamento = default);
}

public interface IGitRepositoryInfo
{
    Task<InformacoesDoGit?> ObterAsync(string pasta, CancellationToken cancelamento = default);

    Task<IReadOnlyList<string>> ListarArquivosAsync(string raiz, CancellationToken cancelamento = default);
}

public interface IProtecaoDeSegredos
{
    string Proteger(string valor);

    string? Revelar(string protegido);
}

public interface ICaminhosFisicos
{
    string? Resolver(string caminho);
}

public sealed record CadastroCarregado(IReadOnlyList<Repositorio> Repositorios, bool RecuperadoDaCopia);

public sealed record InformacoesDoGit(string Raiz, string? UrlDoOrigin, int TamanhoDoHash);
