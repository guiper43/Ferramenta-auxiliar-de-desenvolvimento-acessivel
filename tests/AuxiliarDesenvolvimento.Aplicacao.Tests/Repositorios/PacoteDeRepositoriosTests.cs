using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Repositorios;

public sealed class PacoteDeRepositoriosTests : IDisposable
{
    private readonly string pacote = Path.Combine(Path.GetTempPath(), $"fadda-pacote-{Guid.NewGuid():N}");
    private readonly RepositorioStoreEmMemoria repositorioStore = new();
    private readonly GitSimulado git = new();

    public PacoteDeRepositoriosTests()
    {
        Directory.CreateDirectory(pacote);
    }

    public void Dispose() => Directory.Delete(pacote, recursive: true);

    private string CriarRepositorio(string nome, string? origin = null)
    {
        var raiz = Path.Combine(pacote, nome);
        Directory.CreateDirectory(Path.Combine(raiz, ".git"));
        git.Adicionar(raiz, raiz, origin);
        return raiz;
    }

    private async Task<CadastroDeRepositorios> CriarAsync()
    {
        var cadastro = new CadastroDeRepositorios(repositorioStore, git, new PublicacaoDoContextPath(null));
        await cadastro.CarregarAsync();
        return cadastro;
    }

    [Fact]
    public async Task CadastraAPastaComRepositoriosInternosComoPacote()
    {
        CriarRepositorio("api", "https://github.com/empresa/seguros-api.git");
        CriarRepositorio("web");
        Directory.CreateDirectory(Path.Combine(pacote, "documentos"));
        var cadastro = await CriarAsync();

        var analise = await cadastro.AnalisarPastaAsync(pacote);
        var adicionado = await cadastro.AdicionarPacoteAsync(analise.Valor!);

        Assert.Equal(2, analise.Valor!.Membros!.Count);
        var pacoteCadastrado = adicionado.Valor!;
        Assert.True(pacoteCadastrado.EhPacote);
        Assert.Equal(Path.GetFileName(pacote), pacoteCadastrado.NomeOriginal);
        Assert.Single(cadastro.Principais);
        var espaco = cadastro.EspacoDe(pacoteCadastrado.Id)!;
        Assert.Equal(["api", "web"], espaco.Repositorios.Select(membro => membro.Prefixo));
        Assert.Equal("seguros-api", espaco.Repositorios[0].Repositorio.NomeOriginal);
        Assert.Equal(espaco.Repositorios[0].Repositorio.Id, pacoteCadastrado.IdDoAtivo);
    }

    [Fact]
    public async Task NaoSobeParaUmRepositorioAcimaQuandoAPastaTemRepositoriosInternos()
    {
        var acima = Path.GetDirectoryName(pacote)!;
        git.Adicionar(pacote, acima, null);
        CriarRepositorio("api");
        var cadastro = await CriarAsync();

        var analise = await cadastro.AnalisarPastaAsync(pacote);

        Assert.Equal(pacote, analise.Valor!.Raiz);
        Assert.Equal([Path.Combine(pacote, "api")], analise.Valor.Membros!.Select(membro => membro.Raiz));
    }

    [Fact]
    public async Task IncluiAPropriaPastaQuandoElaTambemEUmRepositorio()
    {
        git.Adicionar(pacote, pacote, null);
        CriarRepositorio("modulo");
        var cadastro = await CriarAsync();

        var analise = await cadastro.AnalisarPastaAsync(pacote);
        var adicionado = await cadastro.AdicionarPacoteAsync(analise.Valor!);
        var espaco = cadastro.EspacoDe(adicionado.Valor!.Id)!;

        Assert.Equal([string.Empty, "modulo"], espaco.Repositorios.Select(membro => membro.Prefixo));
        Assert.Equal("modulo", espaco.Localizar("modulo/src/A.java")!.Repositorio.Prefixo);
        Assert.Equal("src/A.java", espaco.Localizar("modulo/src/A.java")!.CaminhoRelativo);
        Assert.Equal(string.Empty, espaco.Localizar("README.md")!.Repositorio.Prefixo);
    }

    [Fact]
    public async Task DefineORepositorioAtivoSoEntreOsMembros()
    {
        CriarRepositorio("api");
        CriarRepositorio("web");
        var cadastro = await CriarAsync();
        var pacoteCadastrado = (await cadastro.AdicionarPacoteAsync((await cadastro.AnalisarPastaAsync(pacote)).Valor!)).Valor!;
        var web = cadastro.EspacoDe(pacoteCadastrado.Id)!.Repositorios[1].Repositorio;

        var definido = await cadastro.DefinirAtivoAsync(pacoteCadastrado.Id, web.Id);
        var recusado = await cadastro.DefinirAtivoAsync(pacoteCadastrado.Id, Guid.NewGuid());

        Assert.True(definido.Sucesso);
        Assert.False(recusado.Sucesso);
        Assert.Equal(web.Id, cadastro.Buscar(pacoteCadastrado.Id)!.IdDoAtivo);
    }

    [Fact]
    public async Task RemoverOPacoteRemoveOsMembrosSemApagarArquivos()
    {
        var api = CriarRepositorio("api");
        var cadastro = await CriarAsync();
        var pacoteCadastrado = (await cadastro.AdicionarPacoteAsync((await cadastro.AnalisarPastaAsync(pacote)).Valor!)).Valor!;

        var removido = await cadastro.RemoverAsync(pacoteCadastrado.Id);

        Assert.True(removido.Sucesso);
        Assert.Empty(repositorioStore.Salvos);
        Assert.True(Directory.Exists(api));
    }

    [Fact]
    public async Task AcrescentaRepositoriosNovosAoSincronizar()
    {
        CriarRepositorio("api");
        var cadastro = await CriarAsync();
        var pacoteCadastrado = (await cadastro.AdicionarPacoteAsync((await cadastro.AnalisarPastaAsync(pacote)).Valor!)).Valor!;
        CriarRepositorio("web");

        var sincronizado = await cadastro.SincronizarPacoteAsync(pacoteCadastrado.Id);
        var repetido = await cadastro.SincronizarPacoteAsync(pacoteCadastrado.Id);

        Assert.Contains("web", sincronizado.Mensagem);
        Assert.Equal(string.Empty, repetido.Mensagem);
        Assert.Equal(2, cadastro.Buscar(pacoteCadastrado.Id)!.Membros!.Count);
        Assert.Single(cadastro.Principais);
    }

    [Fact]
    public async Task RecusaCadastrarOMesmoPacoteDuasVezes()
    {
        CriarRepositorio("api");
        var cadastro = await CriarAsync();
        await cadastro.AdicionarPacoteAsync((await cadastro.AnalisarPastaAsync(pacote)).Valor!);

        var repetido = await cadastro.AnalisarPastaAsync(pacote);

        Assert.False(repetido.Sucesso);
    }

    [Fact]
    public async Task IncorporaUmRepositorioJaCadastradoSozinho()
    {
        var api = CriarRepositorio("api");
        var sozinho = new Repositorio(Guid.NewGuid(), "api", api, null, ConfiguracaoDeDebug.Padrao);
        await repositorioStore.SalvarAsync([sozinho]);
        var cadastro = await CriarAsync();

        var pacoteCadastrado = (await cadastro.AdicionarPacoteAsync((await cadastro.AnalisarPastaAsync(pacote)).Valor!)).Valor!;

        Assert.Equal([sozinho.Id], pacoteCadastrado.Membros!);
        Assert.Equal(pacoteCadastrado.Id, cadastro.Buscar(sozinho.Id)!.IdDoPacote);
        Assert.Equal([pacoteCadastrado.Id], cadastro.Principais.Select(repositorio => repositorio.Id));
    }

    [Fact]
    public async Task DescartaMembrosQueNaoExistemMaisAoCarregar()
    {
        var api = new Repositorio(Guid.NewGuid(), "api", Path.Combine(pacote, "api"), null, ConfiguracaoDeDebug.Padrao, IdDoPacote: Guid.NewGuid());
        var perdido = Guid.NewGuid();
        var pacoteSalvo = new Repositorio(api.IdDoPacote!.Value, "pacote", pacote, null, ConfiguracaoDeDebug.Padrao, Membros: [perdido, api.Id], IdDoAtivo: perdido);
        var orfao = new Repositorio(Guid.NewGuid(), "orfao", Path.Combine(pacote, "orfao"), null, ConfiguracaoDeDebug.Padrao, IdDoPacote: Guid.NewGuid());
        await repositorioStore.SalvarAsync([pacoteSalvo, api, orfao]);

        var cadastro = await CriarAsync();

        Assert.Equal([api.Id], cadastro.Buscar(pacoteSalvo.Id)!.Membros!);
        Assert.Equal(api.Id, cadastro.Buscar(pacoteSalvo.Id)!.IdDoAtivo);
        Assert.Null(cadastro.Buscar(orfao.Id)!.IdDoPacote);
        Assert.Equal([pacoteSalvo.Id, orfao.Id], cadastro.Principais.Select(repositorio => repositorio.Id));
    }

    [Fact]
    public async Task NaoAceitaComoMembroUmRepositorioSemVinculoComOPacote()
    {
        var avulso = new Repositorio(Guid.NewGuid(), "avulso", Path.Combine(pacote, "avulso"), null, ConfiguracaoDeDebug.Padrao);
        var api = new Repositorio(Guid.NewGuid(), "api", Path.Combine(pacote, "api"), null, ConfiguracaoDeDebug.Padrao, IdDoPacote: Guid.NewGuid());
        var fora = new Repositorio(Guid.NewGuid(), "fora", Path.Combine(Path.GetTempPath(), "fora"), null, ConfiguracaoDeDebug.Padrao, IdDoPacote: api.IdDoPacote);
        var pacoteSalvo = new Repositorio(api.IdDoPacote!.Value, "pacote", pacote, null, ConfiguracaoDeDebug.Padrao, Membros: [avulso.Id, fora.Id, api.Id], IdDoAtivo: avulso.Id);
        await repositorioStore.SalvarAsync([pacoteSalvo, avulso, api, fora]);

        var cadastro = await CriarAsync();
        await cadastro.RemoverAsync(pacoteSalvo.Id);

        Assert.Equal(["avulso", "fora"], repositorioStore.Salvos.Select(repositorio => repositorio.NomeOriginal));
        Assert.All(repositorioStore.Salvos, repositorio => Assert.Null(repositorio.IdDoPacote));
    }

    [Fact]
    public async Task CarregaCadastroComIdRepetido()
    {
        var repetido = new Repositorio(Guid.NewGuid(), "api", Path.Combine(pacote, "api"), null, ConfiguracaoDeDebug.Padrao);
        await repositorioStore.SalvarAsync([repetido, repetido with { NomeOriginal = "copia" }]);

        var cadastro = await CriarAsync();

        Assert.Equal("api", cadastro.Buscar(repetido.Id)!.NomeOriginal);
        Assert.Equal(["api"], cadastro.Principais.Select(repositorio => repositorio.NomeOriginal));
    }
}
