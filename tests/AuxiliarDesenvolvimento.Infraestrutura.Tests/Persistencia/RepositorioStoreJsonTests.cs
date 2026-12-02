using AuxiliarDesenvolvimento.Aplicacao;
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
            @"C:\ctx\seguros-auto-simulacao-ContextPath",
            "gradlew.bat build",
            new ConfiguracaoDeDebug(5006));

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
            Path.Combine(aplicativo, "ctx", "interno-ContextPath"),
            null,
            ConfiguracaoDeDebug.Padrao);
        await CriarStore(aplicativo).SalvarAsync([repositorio]);

        var conteudo = await File.ReadAllTextAsync(Path.Combine(aplicativo, "dados", "repositorios.json"));
        var copia = pasta.Combinar("copia-do-app");
        Directory.CreateDirectory(Path.Combine(copia, "dados"));
        File.Copy(Path.Combine(aplicativo, "dados", "repositorios.json"), Path.Combine(copia, "dados", "repositorios.json"));
        var carregado = (await CriarStore(copia).CarregarAsync()).Repositorios.Single();

        Assert.Contains("\"versao\": 1", conteudo);
        Assert.Contains(@"repos\\interno", conteudo);
        Assert.DoesNotContain(aplicativo.Replace(@"\", @"\\"), conteudo);
        Assert.Equal(Path.Combine(copia, "repos", "interno"), carregado.CaminhoLocal);
        Assert.Equal(Path.Combine(copia, "ctx", "interno-ContextPath"), carregado.DestinoContextPath);
    }

    [Fact]
    public async Task RecusaFormatoMaisNovo()
    {
        var aplicativo = pasta.Combinar("app");
        Directory.CreateDirectory(Path.Combine(aplicativo, "dados"));
        await File.WriteAllTextAsync(Path.Combine(aplicativo, "dados", "repositorios.json"), """{ "versao": 2, "repositorios": [] }""");

        var falha = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => CriarStore(aplicativo).CarregarAsync());

        Assert.Contains("versão 2", falha.Message);
    }

    [Fact]
    public async Task UsaDebugPadraoQuandoOCampoEstaAusente()
    {
        var aplicativo = pasta.Combinar("app");
        Directory.CreateDirectory(Path.Combine(aplicativo, "dados"));
        await File.WriteAllTextAsync(
            Path.Combine(aplicativo, "dados", "repositorios.json"),
            """{ "versao": 1, "repositorios": [ { "id": "6f1c3a52-6a7e-4d0e-9d7b-1c2d3e4f5a6b", "nomeOriginal": "x", "caminhoLocal": "C:\\r\\x", "destinoContextPath": "C:\\c\\x-ContextPath" } ] }""");

        var carregado = (await CriarStore(aplicativo).CarregarAsync()).Repositorios.Single();

        Assert.Equal(ConfiguracaoDeDebug.Padrao, carregado.ConfiguracaoDeDebug);
        Assert.Null(carregado.ComandoDeBuild);
    }

    [Fact]
    public async Task ConfiguracoesConservamAPastaDePublicacao()
    {
        var aplicativo = pasta.Combinar("app");
        var store = new ConfiguracoesStoreJson(Path.Combine(aplicativo, "dados"), new CaminhosPortateis(aplicativo));

        var vazia = await store.CarregarAsync();
        await store.SalvarAsync(new ConfiguracoesDaAplicacao(@"C:\ctx"));
        var salva = await store.CarregarAsync();

        Assert.Null(vazia.PastaDePublicacao);
        Assert.Equal(@"C:\ctx", salva.PastaDePublicacao);
    }
}
