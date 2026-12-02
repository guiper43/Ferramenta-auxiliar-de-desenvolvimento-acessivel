using System.Text.Json;
using System.Text.Json.Serialization;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Builds;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Infraestrutura.Persistencia;

public sealed class RepositorioStoreJson(string pastaDeDados, CaminhosPortateis caminhosPortateis) : IRepositorioStore
{
    public const int VersaoDoFormato = 1;

    private readonly ArquivoJsonAtomico<ArquivoDeRepositorios> arquivo = new(
        Path.Combine(pastaDeDados, "repositorios.json"), ValidarArquivo);

    public async Task<CadastroCarregado> CarregarAsync(CancellationToken cancelamento = default)
    {
        var leitura = await arquivo.LerAsync(cancelamento);
        if (leitura.Dados is null)
        {
            return new CadastroCarregado([], false);
        }

        var repositorios = leitura.Dados.Repositorios.Select(ParaDominio).ToList();
        return new CadastroCarregado(repositorios, leitura.RecuperadoDaCopia);
    }

    public Task SalvarAsync(IReadOnlyList<Repositorio> repositorios, CancellationToken cancelamento = default) =>
        arquivo.GravarAsync(new ArquivoDeRepositorios(VersaoDoFormato, [.. repositorios.Select(ParaArquivo)]), cancelamento);

    private static void ValidarArquivo(ArquivoDeRepositorios dados)
    {
        if (dados.Versao > VersaoDoFormato)
        {
            throw new FalhaDeOperacaoException(
                $"O arquivo repositorios.json usa a versão {dados.Versao} do formato, mais nova que a suportada por este aplicativo.");
        }

        if (dados.Versao < 1 ||
            dados.Repositorios.Any(repositorio => repositorio is null ||
                repositorio.Id == Guid.Empty ||
                !NomeOriginal.EhValido(repositorio.NomeOriginal) ||
                string.IsNullOrWhiteSpace(repositorio.CaminhoLocal)))
        {
            throw new JsonException("O cadastro está incompleto.");
        }
    }

    private Repositorio ParaDominio(RepositorioNoArquivo salvo) => new(
        salvo.Id,
        salvo.NomeOriginal,
        caminhosPortateis.DoArquivo(salvo.CaminhoLocal),
        Enum.TryParse<FerramentaDeBuild>(salvo.FerramentaDeBuild, out var ferramenta) && Enum.IsDefined(ferramenta)
            ? ferramenta
            : null,
        new ConfiguracaoDeDebug(salvo.ConfiguracaoDeDebug?.Porta ?? ConfiguracaoDeDebug.Padrao.Porta));

    private RepositorioNoArquivo ParaArquivo(Repositorio repositorio) => new(
        repositorio.Id,
        repositorio.NomeOriginal,
        caminhosPortateis.ParaArquivo(repositorio.CaminhoLocal),
        repositorio.FerramentaDeBuild?.ToString(),
        new ConfiguracaoDeDebugNoArquivo(repositorio.ConfiguracaoDeDebug.Porta));

    public sealed record ArquivoDeRepositorios(
        [property: JsonRequired] int Versao,
        [property: JsonRequired] List<RepositorioNoArquivo> Repositorios);

    public sealed record RepositorioNoArquivo(
        [property: JsonRequired] Guid Id,
        [property: JsonRequired] string NomeOriginal,
        [property: JsonRequired] string CaminhoLocal,
        string? FerramentaDeBuild,
        ConfiguracaoDeDebugNoArquivo? ConfiguracaoDeDebug);

    public sealed record ConfiguracaoDeDebugNoArquivo(int Porta);
}
