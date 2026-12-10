using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Repositorios;

public class CadastroDeRepositoriosTests
{
    private const string OneDrive = @"C:\ctx";
    private const string Raiz = @"C:\repos\seguros-auto-simulacao";
    private const string Origin = "https://github.com/empresa/seguros-auto-simulacao.git";

    private readonly RepositorioStoreEmMemoria repositorioStore = new();
    private readonly GitSimulado git = new();
    private readonly CaminhosFisicosSimulados caminhosFisicos = new();

    private async Task<CadastroDeRepositorios> CriarAsync(string? pastaDoOneDrive = OneDrive)
    {
        var cadastro = new CadastroDeRepositorios(repositorioStore, git, new PublicacaoDoContextPath(pastaDoOneDrive));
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
    public async Task SalvaAPortaDeDebugERecusaPortaForaDaFaixa()
    {
        var cadastro = await CriarAsync();
        var repositorio = await CadastrarAsync(cadastro);

        var alterada = await cadastro.AlterarPortaDeDebugAsync(repositorio.Id, 8000);
        var recusada = await cadastro.AlterarPortaDeDebugAsync(repositorio.Id, 70000);

        Assert.True(alterada.Sucesso);
        Assert.False(recusada.Sucesso);
        Assert.Equal(8000, repositorioStore.Salvos.Single().ConfiguracaoDeDebug.Porta);
        Assert.Equal(8000, cadastro.Buscar(repositorio.Id)!.ConfiguracaoDeDebug.Porta);
    }

    [Fact]
    public async Task AlteraOPerfilDoSpringERecusaNomeInvalido()
    {
        var cadastro = await CriarAsync();
        var repositorio = await CadastrarAsync(cadastro);

        var alterado = await cadastro.AlterarPerfilDoSpringAsync(repositorio.Id, "local");
        var recusado = await cadastro.AlterarPerfilDoSpringAsync(repositorio.Id, "a b");

        Assert.Equal("seguros-auto-simulacao vai executar com o perfil local.", alterado.Mensagem);
        Assert.False(recusado.Sucesso);
        Assert.Equal("local", repositorioStore.Salvos.Single().PerfilDoSpring);

        var padrao = await cadastro.AlterarPerfilDoSpringAsync(repositorio.Id, null);

        Assert.Equal("seguros-auto-simulacao vai executar com o perfil padrão do projeto.", padrao.Mensagem);
        Assert.Null(cadastro.Buscar(repositorio.Id)!.PerfilDoSpring);
    }

    [Fact]
    public async Task DefineAsVariaveisDeAmbienteERecusaListaInvalida()
    {
        var cadastro = await CriarAsync();
        var repositorio = await CadastrarAsync(cadastro);
        List<AuxiliarDesenvolvimento.Aplicacao.Aplicacoes.VariavelDeAmbiente> variaveis = [new("CPF_HASH_PEPPER", "abc"), new("SERVER_PORT", "9090")];

        var definidas = await cadastro.DefinirVariaveisDeAmbienteAsync(repositorio.Id, variaveis);
        var repetida = await cadastro.DefinirVariaveisDeAmbienteAsync(repositorio.Id, [new("PORTA", "1"), new("porta", "2")]);
        var nomeInvalido = await cadastro.DefinirVariaveisDeAmbienteAsync(repositorio.Id, [new("1PORTA", "1")]);
        var ilegivel = await cadastro.DefinirVariaveisDeAmbienteAsync(repositorio.Id, [new("PORTA", null)]);

        Assert.Equal("seguros-auto-simulacao vai executar com 2 variáveis de ambiente.", definidas.Mensagem);
        Assert.Equal("A variável PORTA aparece mais de uma vez.", repetida.Mensagem);
        Assert.False(nomeInvalido.Sucesso);
        Assert.False(ilegivel.Sucesso);
        Assert.Equal(variaveis, repositorioStore.Salvos.Single().VariaveisDeAmbiente);

        var vazias = await cadastro.DefinirVariaveisDeAmbienteAsync(repositorio.Id, []);

        Assert.Equal("seguros-auto-simulacao não tem mais variáveis de ambiente.", vazias.Mensagem);
        Assert.Null(cadastro.Buscar(repositorio.Id)!.VariaveisDeAmbiente);
    }

    [Fact]
    public async Task CalculaODestinoNoOneDriveDoUsuario()
    {
        var cadastro = await CriarAsync(@"C:\Users\ana\OneDrive");
        git.Adicionar(Raiz, Raiz, Origin);
        var proposta = await cadastro.AnalisarPastaAsync(Raiz);

        var destino = cadastro.CalcularDestino(proposta.Valor!, "seguros-auto-simulacao");

        Assert.True(destino.Sucesso);
        Assert.Equal(@"C:\Users\ana\OneDrive\seguros-auto-simulacao-context-path", destino.Valor);
    }

    [Fact]
    public async Task SemOneDriveSoCadastraComContextPathExistente()
    {
        var existente = Directory.CreateTempSubdirectory("ctx-existente").FullName;
        try
        {
            var cadastro = await CriarAsync(pastaDoOneDrive: null);
            git.Adicionar(Raiz, Raiz, Origin);
            var proposta = (await cadastro.AnalisarPastaAsync(Raiz)).Valor!;

            var automatico = cadastro.CalcularDestino(proposta, "seguros-auto-simulacao");
            var adicionado = await cadastro.AdicionarAsync(proposta, "seguros-auto-simulacao", existente);

            Assert.False(automatico.Sucesso);
            Assert.Contains("OneDrive", automatico.Mensagem);
            Assert.True(adicionado.Sucesso);
            Assert.Equal(existente, repositorioStore.Salvos.Single().CaminhoDoContextPath);
        }
        finally
        {
            Directory.Delete(existente);
        }
    }

    [Fact]
    public async Task RecusaContextPathDentroDoDestinoDeOutroCadastro()
    {
        var oneDrive = Directory.CreateTempSubdirectory("onedrive").FullName;
        try
        {
            var cadastro = await CriarAsync(oneDrive);
            await CadastrarAsync(cadastro);
            var aninhado = Directory.CreateDirectory(Path.Combine(oneDrive, "seguros-auto-simulacao-context-path", "outro")).FullName;
            git.Adicionar(@"C:\repos\outro", @"C:\repos\outro", "https://github.com/empresa/outro.git");
            var proposta = (await cadastro.AnalisarPastaAsync(@"C:\repos\outro")).Valor!;

            var resultado = await cadastro.AdicionarAsync(proposta, "outro", aninhado);

            Assert.False(resultado.Sucesso);
            Assert.Contains("se sobrepõe ao destino", resultado.Mensagem);
            Assert.Single(repositorioStore.Salvos);
        }
        finally
        {
            Directory.Delete(oneDrive, recursive: true);
        }
    }

    [Fact]
    public async Task SemOneDriveRecusaAPastaAutomaticaDeOutroCadastro()
    {
        var pasta = Directory.CreateTempSubdirectory("ctx-base").FullName;
        try
        {
            var comOneDrive = await CriarAsync(pasta);
            await CadastrarAsync(comOneDrive);
            var automaticaDoOutro = Directory.CreateDirectory(Path.Combine(pasta, "SEGUROS-AUTO-SIMULACAO-context-path")).FullName;
            var cadastro = await CriarAsync(pastaDoOneDrive: null);
            git.Adicionar(@"C:\repos\outro", @"C:\repos\outro", "https://github.com/empresa/outro.git");
            var proposta = (await cadastro.AnalisarPastaAsync(@"C:\repos\outro")).Valor!;

            var resultado = await cadastro.AdicionarAsync(proposta, "outro", automaticaDoOutro);

            Assert.False(resultado.Sucesso);
            Assert.Contains("usa a pasta automática", resultado.Mensagem);
            Assert.Single(repositorioStore.Salvos);
        }
        finally
        {
            Directory.Delete(pasta, recursive: true);
        }
    }

    [Fact]
    public async Task ConfiguraContextPathExistenteEVoltaAoAutomatico()
    {
        var existente = Directory.CreateTempSubdirectory("ctx-existente").FullName;
        try
        {
            var cadastro = await CriarAsync();
            var repositorio = await CadastrarAsync(cadastro);
            var preparacao = (await cadastro.PrepararContextPathAsync(repositorio.Id)).Valor!;

            var existenteSalvo = await cadastro.ConfigurarContextPathAsync(preparacao, existente);
            var caminhoSalvo = repositorioStore.Salvos.Single().CaminhoDoContextPath;
            var automatico = await cadastro.ConfigurarContextPathAsync(preparacao, null);

            Assert.True(existenteSalvo.Sucesso);
            Assert.Equal(existente, caminhoSalvo);
            Assert.True(automatico.Sucesso);
            Assert.Contains("destino automático", automatico.Mensagem);
            Assert.Null(repositorioStore.Salvos.Single().CaminhoDoContextPath);
        }
        finally
        {
            Directory.Delete(existente);
        }
    }

    [Fact]
    public async Task NaoConfiguraContextPathDeOutroRepositorio()
    {
        var existente = Directory.CreateTempSubdirectory("ctx-de-outro").FullName;
        try
        {
            File.WriteAllText(Path.Combine(existente, "owner.json"), """{"repository":"D:\\outro\\repositorio"}""");
            var cadastro = await CriarAsync();
            var repositorio = await CadastrarAsync(cadastro);
            var preparacao = (await cadastro.PrepararContextPathAsync(repositorio.Id)).Valor!;

            var resultado = await cadastro.ConfigurarContextPathAsync(preparacao, existente);

            Assert.False(resultado.Sucesso);
            Assert.Contains(@"pertence ao repositório em D:\outro\repositorio", resultado.Mensagem);
            Assert.Null(cadastro.Buscar(repositorio.Id)!.CaminhoDoContextPath);
        }
        finally
        {
            Directory.Delete(existente, recursive: true);
        }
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
    public async Task CadastraEPersiste()
    {
        var cadastro = await CriarAsync();

        var repositorio = await CadastrarAsync(cadastro);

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
        Assert.EndsWith("seguros-auto-simulacao-context-path", destino.Valor);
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
    public async Task RestauraOCadastroRemovido()
    {
        var cadastro = await CriarAsync();
        var repositorio = await CadastrarAsync(cadastro);
        var removidos = cadastro.CadastrosRemovidosJunto(repositorio.Id);
        await cadastro.RemoverAsync(repositorio.Id);

        var resultado = await cadastro.RestaurarAsync(removidos);

        Assert.True(resultado.Sucesso);
        Assert.Equal(repositorio, Assert.Single(cadastro.Repositorios));
        Assert.Equal(repositorio, Assert.Single(repositorioStore.Salvos));
    }

    [Fact]
    public async Task NaoRestauraQuandoORepositorioFoiCadastradoDeNovo()
    {
        var cadastro = await CriarAsync();
        var repositorio = await CadastrarAsync(cadastro);
        var removidos = cadastro.CadastrosRemovidosJunto(repositorio.Id);
        await cadastro.RemoverAsync(repositorio.Id);
        var novo = await CadastrarAsync(cadastro);

        var resultado = await cadastro.RestaurarAsync(removidos);

        Assert.False(resultado.Sucesso);
        Assert.Equal(novo, Assert.Single(cadastro.Repositorios));
    }

    [Fact]
    public async Task LocalizaRepositorioMovidoPreservandoIdentificador()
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
}
