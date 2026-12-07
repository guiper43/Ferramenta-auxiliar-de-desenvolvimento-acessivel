using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Builds;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.Infraestrutura.Persistencia;

namespace AuxiliarDesenvolvimento.Infraestrutura.Tests.Persistencia;

public sealed class RepositorioStoreJsonTests : IDisposable
{
    private readonly PastaTemporaria pasta = new();

    public void Dispose() => pasta.Dispose();

    private RepositorioStoreJson CriarStore(string pastaDoAplicativo) =>
        new(Path.Combine(pastaDoAplicativo, "dados"), new CaminhosPortateis(pastaDoAplicativo));

    [Fact]
    public async Task ConservaOCadastroAoReabrir()
    {
        var aplicativo = pasta.Combinar("app");
        var repositorio = new Repositorio(
            Guid.NewGuid(),
            "seguros-auto-simulacao",
            @"C:\repos\seguros-auto-simulacao",
            FerramentaDeBuild.Gradle,
            new ConfiguracaoDeDebug(5006),
            PerfilDoSpring: "local");

        await CriarStore(aplicativo).SalvarAsync([repositorio]);
        var carregado = await CriarStore(aplicativo).CarregarAsync();

        Assert.Equal(repositorio, carregado.Repositorios.Single());
        Assert.False(carregado.RecuperadoDaCopia);
    }

    [Fact]
    public async Task GravaCaminhosInternosComoRelativosEContinuaValidoAposCopiarAPasta()
    {
        var aplicativo = pasta.Combinar("app");
        var repositorio = new Repositorio(
            Guid.NewGuid(),
            "interno",
            Path.Combine(aplicativo, "repos", "interno"),
            null,
            ConfiguracaoDeDebug.Padrao);
        await CriarStore(aplicativo).SalvarAsync([repositorio]);

        var conteudo = await File.ReadAllTextAsync(Path.Combine(aplicativo, "dados", "repositorios.json"));
        var copia = pasta.Combinar("copia-do-app");
        Directory.CreateDirectory(Path.Combine(copia, "dados"));
        File.Copy(Path.Combine(aplicativo, "dados", "repositorios.json"), Path.Combine(copia, "dados", "repositorios.json"));
        var carregado = (await CriarStore(copia).CarregarAsync()).Repositorios.Single();

        Assert.Contains("\"versao\": 2", conteudo);
        Assert.Contains(@"repos\\interno", conteudo);
        Assert.DoesNotContain(aplicativo.Replace(@"\", @"\\"), conteudo);
        Assert.Equal(Path.Combine(copia, "repos", "interno"), carregado.CaminhoLocal);
    }

    [Fact]
    public async Task RecusaFormatoMaisNovo()
    {
        var aplicativo = pasta.Combinar("app");
        Directory.CreateDirectory(Path.Combine(aplicativo, "dados"));
        await File.WriteAllTextAsync(Path.Combine(aplicativo, "dados", "repositorios.json"), """{ "versao": 3, "repositorios": [] }""");

        var falha = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => CriarStore(aplicativo).CarregarAsync());

        Assert.Contains("versão 3", falha.Message);
        await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => CriarStore(aplicativo).SalvarAsync([]));
        Assert.Contains("\"versao\": 3", await File.ReadAllTextAsync(Path.Combine(aplicativo, "dados", "repositorios.json")));
    }

    [Fact]
    public async Task ConservaOContextPathExistenteEAPastaDeLogs()
    {
        var aplicativo = pasta.Combinar("app");
        var repositorio = new Repositorio(
            Guid.NewGuid(),
            "servico",
            @"C:\repos\servico",
            null,
            ConfiguracaoDeDebug.Padrao,
            @"D:\ctx\servico",
            @"D:\logs\servico");

        await CriarStore(aplicativo).SalvarAsync([repositorio]);
        var carregado = await CriarStore(aplicativo).CarregarAsync();

        Assert.Equal(repositorio, carregado.Repositorios.Single());
    }

    [Theory]
    [InlineData("logs", false)]
    [InlineData(@"D:\\logs", true)]
    public async Task AceitaSoPastaDeLogsComCaminhoCompleto(string pastaNoJson, bool aceita)
    {
        var aplicativo = pasta.Combinar("app");
        Directory.CreateDirectory(Path.Combine(aplicativo, "dados"));
        await File.WriteAllTextAsync(
            Path.Combine(aplicativo, "dados", "repositorios.json"),
            $$"""{ "versao": 2, "repositorios": [ { "id": "6f1c3a52-6a7e-4d0e-9d7b-1c2d3e4f5a6b", "nomeOriginal": "x", "caminhoLocal": "C:\\r\\x", "pastaDeLogs": "{{pastaNoJson}}" } ] }""");

        if (aceita)
        {
            Assert.Equal(@"D:\logs", (await CriarStore(aplicativo).CarregarAsync()).Repositorios.Single().PastaDeLogs);
        }
        else
        {
            var falha = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => CriarStore(aplicativo).CarregarAsync());
            Assert.Contains("incompleto", falha.InnerException!.Message);
        }
    }

    [Fact]
    public async Task MigraDoFormato1GuardandoUmaCopiaPermanente()
    {
        var aplicativo = pasta.Combinar("app");
        var dados = Path.Combine(aplicativo, "dados");
        Directory.CreateDirectory(dados);
        const string formato1 = """{ "versao": 1, "repositorios": [ { "id": "6f1c3a52-6a7e-4d0e-9d7b-1c2d3e4f5a6b", "nomeOriginal": "x", "caminhoLocal": "C:\\r\\x" } ] }""";
        await File.WriteAllTextAsync(Path.Combine(dados, "repositorios.json"), formato1);
        await File.WriteAllTextAsync(Path.Combine(dados, RepositorioStoreJson.NomeDaCopiaDoFormato1), "cópia antiga");
        var store = CriarStore(aplicativo);
        var carregado = (await store.CarregarAsync()).Repositorios.Single();

        await store.SalvarAsync([carregado with { CaminhoDoContextPath = @"D:\ctx\x" }]);
        await store.SalvarAsync([carregado]);

        Assert.Equal(formato1, await File.ReadAllTextAsync(Path.Combine(dados, RepositorioStoreJson.NomeDaCopiaDoFormato1)));
        Assert.Contains("\"versao\": 2", await File.ReadAllTextAsync(Path.Combine(dados, "repositorios.json")));
        Assert.DoesNotContain("\"versao\": 1", await File.ReadAllTextAsync(Path.Combine(dados, "repositorios.json.bak")));
    }

    [Fact]
    public async Task NaoGravaSemConseguirGuardarACopiaDoFormato1()
    {
        var aplicativo = pasta.Combinar("app");
        var dados = Path.Combine(aplicativo, "dados");
        Directory.CreateDirectory(dados);
        const string formato1 = """{ "versao": 1, "repositorios": [] }""";
        await File.WriteAllTextAsync(Path.Combine(dados, "repositorios.json"), formato1);
        var store = CriarStore(aplicativo);
        await store.CarregarAsync();
        File.Delete(Path.Combine(dados, "repositorios.json"));
        Directory.CreateDirectory(Path.Combine(dados, "repositorios.json"));

        var falha = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => store.SalvarAsync([]));

        Assert.Contains(RepositorioStoreJson.NomeDaCopiaDoFormato1, falha.Message);
    }

    [Fact]
    public async Task CarregaCadastroAntigoIgnorandoCamposRemovidos()
    {
        var aplicativo = pasta.Combinar("app");
        Directory.CreateDirectory(Path.Combine(aplicativo, "dados"));
        await File.WriteAllTextAsync(
            Path.Combine(aplicativo, "dados", "repositorios.json"),
            """{ "versao": 1, "repositorios": [ { "id": "6f1c3a52-6a7e-4d0e-9d7b-1c2d3e4f5a6b", "nomeOriginal": "x", "caminhoLocal": "C:\\r\\x", "destinoContextPath": "C:\\c\\x-ContextPath", "comandoDeBuild": "mvn package" } ] }""");

        var carregado = (await CriarStore(aplicativo).CarregarAsync()).Repositorios.Single();

        Assert.Equal(ConfiguracaoDeDebug.Padrao, carregado.ConfiguracaoDeDebug);
        Assert.Null(carregado.FerramentaDeBuild);
    }
}
