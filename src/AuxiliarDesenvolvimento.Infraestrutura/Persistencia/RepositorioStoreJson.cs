using AuxiliarDesenvolvimento.Aplicacao.Aplicacoes;
using System.Text.Json;
using System.Text.Json.Serialization;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Builds;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Infraestrutura.Persistencia;

public sealed class RepositorioStoreJson(string pastaDeDados, CaminhosPortateis caminhosPortateis, IProtecaoDeSegredos protecao) : IRepositorioStore
{
    public const int VersaoDoFormato = 3;
    public const int VersaoSemPacotes = 2;
    public const string NomeDaCopiaDoFormato1 = "repositorios.v1.json";

    private readonly ArquivoJsonAtomico<ArquivoDeRepositorios> arquivo = new(
        Path.Combine(pastaDeDados, "repositorios.json"), ValidarArquivo);

    private readonly Dictionary<(Guid, string), string> valoresIlegiveis = [];

    private string? arquivoDoFormato1;

    public async Task<CadastroCarregado> CarregarAsync(CancellationToken cancelamento = default)
    {
        var leitura = await arquivo.LerAsync(cancelamento);
        valoresIlegiveis.Clear();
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
        var versao = repositorios.Any(repositorio => repositorio.EhPacote || repositorio.IdDoPacote is not null) ? VersaoDoFormato : VersaoSemPacotes;
        await arquivo.GravarAsync(new ArquivoDeRepositorios(versao, [.. repositorios.Select(ParaArquivo)]), cancelamento);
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
                repositorio.VariaveisDeAmbiente is { } variaveis && variaveis.Any(variavel => variavel is null)))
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
        salvo.PerfilDoSpring is { } perfil && DetectorDePerfis.NomeValido(perfil) ? perfil : null,
        VariaveisParaDominio(salvo),
        salvo.IdDoPacote,
        salvo.Membros is { Count: > 0 } membros ? [.. membros.Distinct()] : null,
        salvo.IdDoAtivo);

    private List<VariavelDeAmbiente>? VariaveisParaDominio(RepositorioNoArquivo salvo)
    {
        var variaveis = (salvo.VariaveisDeAmbiente ?? [])
            .Where(variavel => VariavelDeAmbiente.NomeValido(variavel.Nome))
            .DistinctBy(variavel => variavel.Nome, StringComparer.OrdinalIgnoreCase)
            .Select(variavel =>
            {
                var valor = protecao.Revelar(variavel.ValorProtegido);
                if (valor is null)
                {
                    valoresIlegiveis[ChaveDoValor(salvo.Id, variavel.Nome)] = variavel.ValorProtegido;
                }

                return new VariavelDeAmbiente(variavel.Nome, valor);
            })
            .ToList();
        return variaveis.Count == 0 ? null : variaveis;
    }

    private static (Guid, string) ChaveDoValor(Guid id, string nome) => (id, nome.ToUpperInvariant());

    private List<VariavelNoArquivo>? VariaveisParaArquivo(Repositorio repositorio)
    {
        var variaveis = (repositorio.VariaveisDeAmbiente ?? [])
            .Select(variavel => variavel.Valor is { } valor
                ? new VariavelNoArquivo(variavel.Nome, protecao.Proteger(valor))
                : valoresIlegiveis.TryGetValue(ChaveDoValor(repositorio.Id, variavel.Nome), out var protegido)
                    ? new VariavelNoArquivo(variavel.Nome, protegido)
                    : null)
            .OfType<VariavelNoArquivo>()
            .ToList();
        return variaveis.Count == 0 ? null : variaveis;
    }

    private RepositorioNoArquivo ParaArquivo(Repositorio repositorio) => new(
        repositorio.Id,
        repositorio.NomeOriginal,
        caminhosPortateis.ParaArquivo(repositorio.CaminhoLocal),
        repositorio.FerramentaDeBuild?.ToString(),
        new ConfiguracaoDeDebugNoArquivo(repositorio.ConfiguracaoDeDebug.Porta),
        repositorio.CaminhoDoContextPath,
        repositorio.PerfilDoSpring,
        VariaveisParaArquivo(repositorio),
        repositorio.IdDoPacote,
        repositorio.Membros is { Count: > 0 } membros ? [.. membros] : null,
        repositorio.IdDoAtivo);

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
        string? PerfilDoSpring = null,
        List<VariavelNoArquivo>? VariaveisDeAmbiente = null,
        Guid? IdDoPacote = null,
        List<Guid>? Membros = null,
        Guid? IdDoAtivo = null);

    public sealed record ConfiguracaoDeDebugNoArquivo(int Porta);

    public sealed record VariavelNoArquivo(
        [property: JsonRequired] string Nome,
        [property: JsonRequired] string ValorProtegido);
}
