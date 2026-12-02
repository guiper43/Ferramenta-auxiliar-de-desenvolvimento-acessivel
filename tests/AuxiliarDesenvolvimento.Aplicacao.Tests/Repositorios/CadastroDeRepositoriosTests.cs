using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Repositorios;

public class CadastroDeRepositoriosTests
{
    private const string PastaDePublicacao = @"C:\ctx";
    private const string Raiz = @"C:\repos\seguros-auto-simulacao";
    private const string Origin = "https://github.com/empresa/seguros-auto-simulacao.git";

    private readonly RepositorioStoreEmMemoria repositorioStore = new();
    private readonly ConfiguracoesStoreEmMemoria configuracoesStore = new();
    private readonly GitSimulado git = new();

    private async Task<CadastroDeRepositorios> CriarAsync(string? pastaDePublicacao = PastaDePublicacao)
    {
        configuracoesStore.Salvas = new ConfiguracoesDaAplicacao(pastaDePublicacao);
        var cadastro = new CadastroDeRepositorios(repositorioStore, configuracoesStore, git);
        await cadastro.CarregarAsync();
        return cadastro;
    }

    private async Task<Repositorio> CadastrarAsync(CadastroDeRepositorios cadastro, string raiz = Raiz, string origin = Origin)
    {
        git.Adicionar(raiz, raiz, origin);
        var proposta = await cadastro.AnalisarPastaAsync(raiz);
        var adicionado = await cadastro.AdicionarAsync(proposta.Valor!, proposta.Valor!.NomeDetectado!);
        return adicionado.Valor!;
    }

    [Fact]
    public async Task ExigePastaDePublicacaoAntesDeAnalisar()
    {
        var cadastro = await CriarAsync(pastaDePublicacao: null);

        var resultado = await cadastro.AnalisarPastaAsync(Raiz);

        Assert.False(resultado.Sucesso);
        Assert.Contains("pasta de publicação", resultado.Mensagem);
    }

    [Fact]
    public async Task RecusaPastaForaDeRepositorioGit()
    {
        var cadastro = await CriarAsync();

        var resultado = await cadastro.AnalisarPastaAsync(@"C:\qualquer");

        Assert.False(resultado.Sucesso);
        Assert.Contains("não pertence a um repositório Git", resultado.Mensagem);
    }

    [Fact]
    public async Task DetectaRaizENomePeloOriginAPartirDeUmaSubpasta()
    {
        var cadastro = await CriarAsync();
        git.Adicionar(Raiz + @"\src", Raiz, Origin);

        var resultado = await cadastro.AnalisarPastaAsync(Raiz + @"\src");

        Assert.True(resultado.Sucesso);
        Assert.Equal(Raiz, resultado.Valor!.Raiz);
        Assert.Equal("seguros-auto-simulacao", resultado.Valor.NomeDetectado);
    }

    [Fact]
    public async Task PedeConfirmacaoDoNomeQuandoNaoHaOrigin()
    {
        var cadastro = await CriarAsync();
        git.Adicionar(Raiz, Raiz, origin: null);

        var resultado = await cadastro.AnalisarPastaAsync(Raiz);

        Assert.True(resultado.Sucesso);
        Assert.Null(resultado.Valor!.NomeDetectado);
        Assert.Contains("Confirme o nome", resultado.Mensagem);
    }

    [Fact]
    public async Task CadastraComDestinoNaPastaDePublicacaoEPersiste()
    {
        var cadastro = await CriarAsync();

        var repositorio = await CadastrarAsync(cadastro);

        Assert.Equal(@"C:\ctx\seguros-auto-simulacao-ContextPath", repositorio.DestinoContextPath);
        Assert.Equal(Raiz, repositorio.CaminhoLocal);
        Assert.Equal(ConfiguracaoDeDebug.Padrao, repositorio.ConfiguracaoDeDebug);
        Assert.Single(repositorioStore.Salvos);
        Assert.NotEqual(Guid.Empty, repositorioStore.Salvos[0].Id);
    }

    [Fact]
    public async Task DetectaCadastroRepetidoDaMesmaPasta()
    {
        var cadastro = await CriarAsync();
        await CadastrarAsync(cadastro);
        git.Adicionar(Raiz + @"\docs", Raiz, Origin);

        var resultado = await cadastro.AnalisarPastaAsync(Raiz + @"\docs");

        Assert.False(resultado.Sucesso);
        Assert.Contains("já está cadastrado como seguros-auto-simulacao", resultado.Mensagem);
    }

    [Fact]
    public async Task SinalizaOutroRepositorioComOMesmoDestino()
    {
        var cadastro = await CriarAsync();
        await CadastrarAsync(cadastro);
        const string copia = @"D:\copia\seguros-auto-simulacao";
        git.Adicionar(copia, copia, Origin);
        var proposta = await cadastro.AnalisarPastaAsync(copia);

        var resultado = await cadastro.AdicionarAsync(proposta.Valor!, "seguros-auto-simulacao");

        Assert.False(resultado.Sucesso);
        Assert.Contains("já usa o destino", resultado.Mensagem);
        Assert.Single(repositorioStore.Salvos);
    }

    [Fact]
    public async Task RecusaDestinoAcimaDoLimiteEMostraODestinoCalculado()
    {
        var pastaLonga = @"C:\" + new string('p', 120);
        var cadastro = await CriarAsync(pastaLonga);
        git.Adicionar(Raiz, Raiz, Origin);
        var proposta = await cadastro.AnalisarPastaAsync(Raiz);

        var destino = cadastro.CalcularDestino(proposta.Valor!, "seguros-auto-simulacao");
        var adicionado = await cadastro.AdicionarAsync(proposta.Valor!, "seguros-auto-simulacao");

        Assert.False(destino.Sucesso);
        Assert.EndsWith("seguros-auto-simulacao-ContextPath", destino.Valor);
        Assert.Contains("o máximo é 137", destino.Mensagem);
        Assert.False(adicionado.Sucesso);
        Assert.Empty(repositorioStore.Salvos);
    }

    [Fact]
    public async Task UsaLimiteMenorEmRepositorioSha256()
    {
        var pasta = @"C:\" + new string('p', 80);
        var cadastro = await CriarAsync(pasta);
        git.Adicionar(Raiz, Raiz, Origin, tamanhoDoHash: 64);
        var proposta = await cadastro.AnalisarPastaAsync(Raiz);

        var destino = cadastro.CalcularDestino(proposta.Valor!, "seguros-auto-simulacao");

        Assert.False(destino.Sucesso);
        Assert.Contains("o máximo é 113", destino.Mensagem);
    }

    [Fact]
    public async Task RecusaNomeQueNaoServeComoNomeDePasta()
    {
        var cadastro = await CriarAsync();
        git.Adicionar(Raiz, Raiz, origin: null);
        var proposta = await cadastro.AnalisarPastaAsync(Raiz);

        var resultado = await cadastro.AdicionarAsync(proposta.Valor!, "nome:invalido");

        Assert.False(resultado.Sucesso);
        Assert.Empty(repositorioStore.Salvos);
    }

    [Fact]
    public async Task CadastraComAvisoQuandoHaArquivosDeCaminhoLongo()
    {
        var cadastro = await CriarAsync();
        git.Adicionar(Raiz, Raiz, Origin, 40, "src/" + new string('a', 250) + ".java", "pom.xml");
        var proposta = await cadastro.AnalisarPastaAsync(Raiz);

        var resultado = await cadastro.AdicionarAsync(proposta.Valor!, "seguros-auto-simulacao");

        Assert.True(resultado.Sucesso);
        Assert.Equal(1, proposta.Valor!.Origem.QuantidadeAcimaDoLimite);
        Assert.Contains("não serão sincronizados", resultado.Mensagem);
    }

    [Fact]
    public async Task NaoAlteraOCadastroEmMemoriaQuandoAGravacaoFalha()
    {
        var cadastro = await CriarAsync();
        git.Adicionar(Raiz, Raiz, Origin);
        var proposta = await cadastro.AnalisarPastaAsync(Raiz);
        repositorioStore.FalharAoSalvar = true;

        await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => cadastro.AdicionarAsync(proposta.Valor!, "seguros-auto-simulacao"));

        Assert.Empty(cadastro.Repositorios);
    }

    [Fact]
    public async Task RemoveApenasOCadastro()
    {
        var cadastro = await CriarAsync();
        var repositorio = await CadastrarAsync(cadastro);

        var resultado = await cadastro.RemoverAsync(repositorio.Id);

        Assert.True(resultado.Sucesso);
        Assert.Contains("Nenhum arquivo foi apagado", resultado.Mensagem);
        Assert.Empty(repositorioStore.Salvos);
    }

    [Fact]
    public async Task LocalizaRepositorioMovidoPreservandoIdentificadorEDestino()
    {
        var cadastro = await CriarAsync();
        var original = await CadastrarAsync(cadastro);
        const string novaRaiz = @"D:\novo\seguros-auto-simulacao";
        git.Adicionar(novaRaiz, novaRaiz, Origin);

        var resultado = await cadastro.LocalizarAsync(original.Id, novaRaiz);

        Assert.True(resultado.Sucesso);
        Assert.Equal(original with { CaminhoLocal = novaRaiz }, repositorioStore.Salvos.Single());
    }

    [Fact]
    public async Task RecusaLocalizarEmPastaDeOutroRepositorio()
    {
        var cadastro = await CriarAsync();
        var original = await CadastrarAsync(cadastro);
        const string outraRaiz = @"D:\outro";
        git.Adicionar(outraRaiz, outraRaiz, "https://github.com/empresa/outro-servico.git");

        var resultado = await cadastro.LocalizarAsync(original.Id, outraRaiz);

        Assert.False(resultado.Sucesso);
        Assert.Contains("é do repositório outro-servico", resultado.Mensagem);
        Assert.Equal(Raiz, repositorioStore.Salvos.Single().CaminhoLocal);
    }

    [Fact]
    public async Task RecusaLocalizarEmPastaJaCadastradaPorOutro()
    {
        var cadastro = await CriarAsync();
        var primeiro = await CadastrarAsync(cadastro);
        const string outraRaiz = @"D:\outro-servico";
        await CadastrarAsync(cadastro, outraRaiz, "https://github.com/empresa/outro-servico.git");

        var resultado = await cadastro.LocalizarAsync(primeiro.Id, outraRaiz);

        Assert.False(resultado.Sucesso);
        Assert.Contains("já está cadastrada como outro-servico", resultado.Mensagem);
    }

    [Fact]
    public async Task AlteraPastaDePublicacaoERecalculaOsDestinos()
    {
        var cadastro = await CriarAsync();
        await CadastrarAsync(cadastro);

        var resultado = await cadastro.AlterarPastaDePublicacaoAsync(@"E:\publicacao");

        Assert.True(resultado.Sucesso);
        Assert.Equal(@"E:\publicacao", configuracoesStore.Salvas.PastaDePublicacao);
        Assert.Equal(@"E:\publicacao\seguros-auto-simulacao-ContextPath", repositorioStore.Salvos.Single().DestinoContextPath);
    }

    [Fact]
    public async Task RecusaPastaDePublicacaoQueDeixaUmDestinoAcimaDoLimite()
    {
        var cadastro = await CriarAsync();
        await CadastrarAsync(cadastro);

        var resultado = await cadastro.AlterarPastaDePublicacaoAsync(@"E:\" + new string('p', 120));

        Assert.False(resultado.Sucesso);
        Assert.Contains("seguros-auto-simulacao:", resultado.Mensagem);
        Assert.Equal(PastaDePublicacao, configuracoesStore.Salvas.PastaDePublicacao);
        Assert.Equal(@"C:\ctx\seguros-auto-simulacao-ContextPath", repositorioStore.Salvos.Single().DestinoContextPath);
    }

    [Fact]
    public async Task DefinePrimeiraPastaDePublicacaoSemRepositorios()
    {
        var cadastro = await CriarAsync(pastaDePublicacao: null);

        var resultado = await cadastro.AlterarPastaDePublicacaoAsync(@"C:\ctx");

        Assert.True(resultado.Sucesso);
        Assert.Equal(@"C:\ctx", cadastro.PastaDePublicacao);
    }
}
