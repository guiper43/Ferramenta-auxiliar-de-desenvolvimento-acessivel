using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Aplicacoes;
using AuxiliarDesenvolvimento.Aplicacao.Builds;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.Infraestrutura.Persistencia;

namespace AuxiliarDesenvolvimento.Infraestrutura.Tests.Persistencia;

public sealed class RepositorioStoreJsonTests : IDisposable
{
    private readonly PastaTemporaria pasta = new();

    public void Dispose() => pasta.Dispose();

    private RepositorioStoreJson CriarStore(string pastaDoAplicativo) =>
        new(Path.Combine(pastaDoAplicativo, "dados"), new CaminhosPortateis(pastaDoAplicativo), new ProtecaoSimulada());

    [Fact]
    public async Task GuardaAsVariaveisCifradasEDevolveOsValoresAoReabrir()
    {
        var aplicativo = pasta.Combinar("app");
        var repositorio = new Repositorio(
            Guid.NewGuid(), "api", @"C:\repos\api", FerramentaDeBuild.Maven, ConfiguracaoDeDebug.Padrao,
            VariaveisDeAmbiente: [new VariavelDeAmbiente("CPF_HASH_PEPPER", "segredo-de-teste-123"), new VariavelDeAmbiente("SERVER_PORT", "9090")]);

        await CriarStore(aplicativo).SalvarAsync([repositorio]);
        var conteudo = await File.ReadAllTextAsync(Path.Combine(aplicativo, "dados", "repositorios.json"));
        var carregado = (await CriarStore(aplicativo).CarregarAsync()).Repositorios.Single();

        Assert.Contains("CPF_HASH_PEPPER", conteudo);
        Assert.DoesNotContain("segredo-de-teste-123", conteudo);
        Assert.Equal(repositorio.VariaveisDeAmbiente, carregado.VariaveisDeAmbiente);
    }

    [Fact]
    public async Task ValorQueNaoPodeSerDecifradoFicaIndisponivelEContinuaGuardado()
    {
        var aplicativo = pasta.Combinar("app");
        var repositorio = new Repositorio(
            Guid.NewGuid(), "api", @"C:\repos\api", null, ConfiguracaoDeDebug.Padrao,
            VariaveisDeAmbiente: [new VariavelDeAmbiente("CPF_HASH_PEPPER", "segredo")]);
        await CriarStore(aplicativo).SalvarAsync([repositorio]);
        var arquivo = Path.Combine(aplicativo, "dados", "repositorios.json");
        var protegido = ProtecaoSimulada.Cifrar("segredo");
        await File.WriteAllTextAsync(arquivo, (await File.ReadAllTextAsync(arquivo)).Replace(protegido, "de-outro-usuario"));

        var store = CriarStore(aplicativo);
        var carregado = (await store.CarregarAsync()).Repositorios.Single();
        await store.SalvarAsync([carregado with { PerfilDoSpring = "local" }]);

        Assert.Equal([new VariavelDeAmbiente("CPF_HASH_PEPPER", null)], carregado.VariaveisDeAmbiente);
        Assert.Contains("de-outro-usuario", await File.ReadAllTextAsync(arquivo));
    }

    [Fact]
    public async Task VariavelNulaNoArquivoContaComoCadastroCorrompido()
    {
        var aplicativo = pasta.Combinar("app");
        var repositorio = new Repositorio(
            Guid.NewGuid(), "api", @"C:\repos\api", null, ConfiguracaoDeDebug.Padrao,
            VariaveisDeAmbiente: [new VariavelDeAmbiente("CPF_HASH_PEPPER", "segredo")]);
        await CriarStore(aplicativo).SalvarAsync([repositorio]);
        var arquivo = Path.Combine(aplicativo, "dados", "repositorios.json");
        var documento = System.Text.Json.Nodes.JsonNode.Parse(await File.ReadAllTextAsync(arquivo))!;
        documento["repositorios"]![0]!["variaveisDeAmbiente"] = new System.Text.Json.Nodes.JsonArray((System.Text.Json.Nodes.JsonNode?)null);
        await File.WriteAllTextAsync(arquivo, documento.ToJsonString());

        var falha = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => CriarStore(aplicativo).CarregarAsync());

        Assert.Contains("corrompido", falha.Message);
    }

    private sealed class ProtecaoSimulada : IProtecaoDeSegredos
    {
        public static string Cifrar(string valor) => "cifrado:" + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(valor));

        public string Proteger(string valor) => Cifrar(valor);

        public string? Revelar(string protegido) => protegido.StartsWith("cifrado:", StringComparison.Ordinal)
            ? System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(protegido["cifrado:".Length..]))
            : null;
    }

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
        await File.WriteAllTextAsync(Path.Combine(aplicativo, "dados", "repositorios.json"), """{ "versao": 4, "repositorios": [] }""");

        var falha = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => CriarStore(aplicativo).CarregarAsync());

        Assert.Contains("versão 4", falha.Message);
        await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => CriarStore(aplicativo).SalvarAsync([]));
        Assert.Contains("\"versao\": 4", await File.ReadAllTextAsync(Path.Combine(aplicativo, "dados", "repositorios.json")));
    }

    [Fact]
    public async Task ConservaOContextPathExistente()
    {
        var aplicativo = pasta.Combinar("app");
        var repositorio = new Repositorio(
            Guid.NewGuid(),
            "servico",
            @"C:\repos\servico",
            null,
            ConfiguracaoDeDebug.Padrao,
            @"D:\ctx\servico");

        await CriarStore(aplicativo).SalvarAsync([repositorio]);
        var carregado = await CriarStore(aplicativo).CarregarAsync();

        Assert.Equal(repositorio, carregado.Repositorios.Single());
    }

    [Fact]
    public async Task IgnoraAPastaDeLogsGravadaPorVersoesAnteriores()
    {
        var aplicativo = pasta.Combinar("app");
        Directory.CreateDirectory(Path.Combine(aplicativo, "dados"));
        await File.WriteAllTextAsync(
            Path.Combine(aplicativo, "dados", "repositorios.json"),
            """{ "versao": 2, "repositorios": [ { "id": "6f1c3a52-6a7e-4d0e-9d7b-1c2d3e4f5a6b", "nomeOriginal": "x", "caminhoLocal": "C:\\r\\x", "pastaDeLogs": "logs" } ] }""");

        var carregado = await CriarStore(aplicativo).CarregarAsync();

        Assert.Equal("x", carregado.Repositorios.Single().NomeOriginal);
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

    [Fact]
    public async Task GuardaOPacoteNoFormato3EMantemOFormato2SemPacotes()
    {
        var aplicativo = pasta.Combinar("app");
        var arquivo = Path.Combine(aplicativo, "dados", "repositorios.json");
        var membro = new Repositorio(Guid.NewGuid(), "api", @"C:\pacotepi", null, ConfiguracaoDeDebug.Padrao, IdDoPacote: Guid.NewGuid());
        var pacote = new Repositorio(membro.IdDoPacote!.Value, "pacote", @"C:\pacote", null, ConfiguracaoDeDebug.Padrao, Membros: [membro.Id], IdDoAtivo: membro.Id);

        await CriarStore(aplicativo).SalvarAsync([pacote, membro]);
        var comPacote = await File.ReadAllTextAsync(arquivo);
        var carregados = (await CriarStore(aplicativo).CarregarAsync()).Repositorios;
        await CriarStore(aplicativo).SalvarAsync([membro with { IdDoPacote = null }]);
        var semPacote = await File.ReadAllTextAsync(arquivo);

        Assert.Contains("\"versao\": 3", comPacote);
        Assert.Equal([membro.Id], carregados.Single(repositorio => repositorio.Id == pacote.Id).Membros!);
        Assert.Equal(membro.Id, carregados.Single(repositorio => repositorio.Id == pacote.Id).IdDoAtivo);
        Assert.Equal(pacote.Id, carregados.Single(repositorio => repositorio.Id == membro.Id).IdDoPacote);
        Assert.Contains("\"versao\": 2", semPacote);
    }
}
