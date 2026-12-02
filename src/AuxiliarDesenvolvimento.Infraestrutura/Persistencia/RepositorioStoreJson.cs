using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Infraestrutura.Persistencia;

public sealed class RepositorioStoreJson(string pastaDeDados, CaminhosPortateis caminhosPortateis) : IRepositorioStore
{
    public const int VersaoDoFormato = 1;

    private readonly ArquivoJsonAtomico<ArquivoDeRepositorios> arquivo = new(Path.Combine(pastaDeDados, "repositorios.json"));

    public async Task<CadastroCarregado> CarregarAsync(CancellationToken cancelamento = default)
    {
        var leitura = await arquivo.LerAsync(cancelamento);
        if (leitura.Dados is null)
        {
            return new CadastroCarregado([], false);
        }

        if (leitura.Dados.Versao > VersaoDoFormato)
        {
            throw new FalhaDeOperacaoException(
                $"O arquivo repositorios.json usa a versão {leitura.Dados.Versao} do formato, mais nova que a suportada por este aplicativo.");
        }

        var repositorios = leitura.Dados.Repositorios.Select(ParaDominio).ToList();
        return new CadastroCarregado(repositorios, leitura.RecuperadoDaCopia);
    }

    public Task SalvarAsync(IReadOnlyList<Repositorio> repositorios, CancellationToken cancelamento = default) =>
        arquivo.GravarAsync(new ArquivoDeRepositorios(VersaoDoFormato, [.. repositorios.Select(ParaArquivo)]), cancelamento);

    private Repositorio ParaDominio(RepositorioNoArquivo salvo) => new(
        salvo.Id,
        salvo.NomeOriginal,
        caminhosPortateis.DoArquivo(salvo.CaminhoLocal),
        caminhosPortateis.DoArquivo(salvo.DestinoContextPath),
        salvo.ComandoDeBuild,
        new ConfiguracaoDeDebug(salvo.ConfiguracaoDeDebug?.Porta ?? ConfiguracaoDeDebug.Padrao.Porta));

    private RepositorioNoArquivo ParaArquivo(Repositorio repositorio) => new(
        repositorio.Id,
        repositorio.NomeOriginal,
        caminhosPortateis.ParaArquivo(repositorio.CaminhoLocal),
        caminhosPortateis.ParaArquivo(repositorio.DestinoContextPath),
        repositorio.ComandoDeBuild,
        new ConfiguracaoDeDebugNoArquivo(repositorio.ConfiguracaoDeDebug.Porta));

    public sealed record ArquivoDeRepositorios(int Versao, List<RepositorioNoArquivo> Repositorios);

    public sealed record RepositorioNoArquivo(
        Guid Id,
        string NomeOriginal,
        string CaminhoLocal,
        string DestinoContextPath,
        string? ComandoDeBuild,
        ConfiguracaoDeDebugNoArquivo? ConfiguracaoDeDebug);

    public sealed record ConfiguracaoDeDebugNoArquivo(int Porta);
}
