using AuxiliarDesenvolvimento.Aplicacao.Aplicacoes;
using System.Text.Json;
using System.Text.Json.Serialization;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Builds;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Infraestrutura.Persistencia;

public sealed class RepositorioStoreJson(string pastaDeDados, CaminhosPortateis caminhosPortateis) : IRepositorioStore
{
    public const int VersaoDoFormato = 2;
    public const string NomeDaCopiaDoFormato1 = "repositorios.v1.json";

    private readonly ArquivoJsonAtomico<ArquivoDeRepositorios> arquivo = new(
        Path.Combine(pastaDeDados, "repositorios.json"), ValidarArquivo);

    private string? arquivoDoFormato1;

    public async Task<CadastroCarregado> CarregarAsync(CancellationToken cancelamento = default)
    {
        var leitura = await arquivo.LerAsync(cancelamento);
        if (leitura.Dados is null)
        {
            return new CadastroCarregado([], false);
        }

        arquivoDoFormato1 = leitura.Dados.Versao == 1
            ? leitura.RecuperadoDaCopia ? arquivo.CaminhoDaCopia : arquivo.Caminho
            : null;
        var repositorios = leitura.Dados.Repositorios.Select(ParaDominio).ToList();
        return new CadastroCarregado(repositorios, leitura.RecuperadoDaCopia);
    }

    public async Task SalvarAsync(IReadOnlyList<Repositorio> repositorios, CancellationToken cancelamento = default)
    {
        GuardarCopiaDoFormato1();
        await arquivo.GravarAsync(new ArquivoDeRepositorios(VersaoDoFormato, [.. repositorios.Select(ParaArquivo)]), cancelamento);
    }

    private void GuardarCopiaDoFormato1()
    {
        if (arquivoDoFormato1 is not { } origem)
        {
            return;
        }

        var copia = Path.Combine(pastaDeDados, NomeDaCopiaDoFormato1);
        var temporario = $"{copia}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.Copy(origem, temporario);
            File.Move(temporario, copia, overwrite: true);
        }
        catch (Exception excecao) when (excecao is IOException or UnauthorizedAccessException)
        {
            throw new FalhaDeOperacaoException(
                $"Não foi possível guardar a cópia {NomeDaCopiaDoFormato1} do cadastro anterior, e nada foi gravado: {excecao.Message}", excecao);
        }
        finally
        {
            try
            {
                File.Delete(temporario);
            }
            catch (Exception excecao) when (excecao is IOException or UnauthorizedAccessException)
            {
            }
        }

        arquivoDoFormato1 = null;
    }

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
                string.IsNullOrWhiteSpace(repositorio.CaminhoLocal) ||
                repositorio.CaminhoDoContextPath is { } contextPath && !Path.IsPathFullyQualified(contextPath) ||
                repositorio.PastaDeLogs is { } pastaDeLogs && !Path.IsPathFullyQualified(pastaDeLogs)))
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
        new ConfiguracaoDeDebug(salvo.ConfiguracaoDeDebug?.Porta ?? ConfiguracaoDeDebug.Padrao.Porta),
        salvo.CaminhoDoContextPath,
        salvo.PastaDeLogs,
        salvo.PerfilDoSpring is { } perfil && DetectorDePerfis.NomeValido(perfil) ? perfil : null);

    private RepositorioNoArquivo ParaArquivo(Repositorio repositorio) => new(
        repositorio.Id,
        repositorio.NomeOriginal,
        caminhosPortateis.ParaArquivo(repositorio.CaminhoLocal),
        repositorio.FerramentaDeBuild?.ToString(),
        new ConfiguracaoDeDebugNoArquivo(repositorio.ConfiguracaoDeDebug.Porta),
        repositorio.CaminhoDoContextPath,
        repositorio.PastaDeLogs,
        repositorio.PerfilDoSpring);

    public sealed record ArquivoDeRepositorios(
        [property: JsonRequired] int Versao,
        [property: JsonRequired] List<RepositorioNoArquivo> Repositorios);

    public sealed record RepositorioNoArquivo(
        [property: JsonRequired] Guid Id,
        [property: JsonRequired] string NomeOriginal,
        [property: JsonRequired] string CaminhoLocal,
        string? FerramentaDeBuild,
        ConfiguracaoDeDebugNoArquivo? ConfiguracaoDeDebug,
        string? CaminhoDoContextPath = null,
        string? PastaDeLogs = null,
        string? PerfilDoSpring = null);

    public sealed record ConfiguracaoDeDebugNoArquivo(int Porta);
}
