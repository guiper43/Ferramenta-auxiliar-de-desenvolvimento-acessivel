using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Repositorios;

internal sealed class RepositorioStoreEmMemoria : IRepositorioStore
{
    public List<Repositorio> Salvos { get; private set; } = [];

    public bool FalharAoSalvar { get; set; }

    public Task<CadastroCarregado> CarregarAsync(CancellationToken cancelamento = default) =>
        Task.FromResult(new CadastroCarregado([.. Salvos], false));

    public Task SalvarAsync(IReadOnlyList<Repositorio> repositorios, CancellationToken cancelamento = default)
    {
        if (FalharAoSalvar)
        {
            throw new FalhaDeOperacaoException("Falha simulada ao gravar.");
        }

        Salvos = [.. repositorios];
        return Task.CompletedTask;
    }
}

internal sealed class GitSimulado : IGitRepositoryInfo
{
    private readonly Dictionary<string, InformacoesDoGit> repositorios = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IReadOnlyList<string>> arquivos = new(StringComparer.OrdinalIgnoreCase);

    public void Adicionar(string pasta, string raiz, string? origin, int tamanhoDoHash = 40, params string[] arquivosRelativos)
    {
        repositorios[pasta] = new InformacoesDoGit(raiz, origin, tamanhoDoHash);
        repositorios[raiz] = new InformacoesDoGit(raiz, origin, tamanhoDoHash);
        arquivos[raiz] = arquivosRelativos;
    }

    public Func<CancellationToken, Task>? AntesDeObterAsync { get; set; }

    public async Task<InformacoesDoGit?> ObterAsync(string pasta, CancellationToken cancelamento = default)
    {
        if (AntesDeObterAsync is { } antes)
        {
            await antes(cancelamento);
        }

        return repositorios.GetValueOrDefault(pasta);
    }

    public Task<IReadOnlyList<string>> ListarArquivosAsync(string raiz, CancellationToken cancelamento = default) =>
        Task.FromResult(arquivos.GetValueOrDefault(raiz) ?? []);
}
