using System.Diagnostics;
using System.Text;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;
using AuxiliarDesenvolvimento.Infraestrutura.Git;

namespace AuxiliarDesenvolvimento.Infraestrutura.Tests.Git;

public sealed class GitCliControleDeVersaoTests : IDisposable
{
    private readonly PastaTemporaria pasta = new();
    private readonly GitCli git = new();

    public void Dispose() => pasta.Dispose();

    [Fact]
    public async Task ListaPreparaERemoveDaPreparacaoNoRepositorioSemCommits()
    {
        var raiz = CriarRepositorio("sem-commits");
        Escrever(raiz, "src/Configuração [teste].java", "class A {}\n");

        var inicial = await git.ObterSituacaoAsync(raiz);
        Assert.True(inicial.SemCommits);
        var novo = Assert.Single(inicial.NaoPreparadas);
        Assert.Equal("src/Configuração [teste].java", novo.Caminho);
        Assert.Equal(TipoDeAlteracao.NaoRastreado, novo.Tipo);

        await git.PrepararAsync(raiz, [novo]);
        var preparada = Assert.Single((await git.ObterSituacaoAsync(raiz)).Preparadas);
        Assert.Equal(TipoDeAlteracao.Adicionado, preparada.Tipo);

        await git.RemoverDaPreparacaoAsync(raiz, [preparada], semCommits: true);
        var depois = await git.ObterSituacaoAsync(raiz);
        Assert.Empty(depois.Preparadas);
        Assert.Single(depois.NaoPreparadas);
    }

    [Fact]
    public async Task FazCommitComAcentosEAlteraOUltimoCommit()
    {
        var raiz = CriarRepositorio("commit");
        Escrever(raiz, "App.java", "class App {}\n");
        await git.PrepararAsync(raiz, null);

        await git.FazerCommitAsync(raiz, "feat: adiciona a aplicação\n\n# não é comentário", alterarUltimo: false, semVerificacao: false);
        var primeiro = await git.LerUltimoCommitAsync(raiz);
        Assert.Equal("feat: adiciona a aplicação\n\n# não é comentário", primeiro?.Mensagem);
        Assert.Equal(Git(raiz, "rev-parse", "HEAD").Trim(), primeiro?.Hash);

        await git.FazerCommitAsync(raiz, "feat: corrige a descrição", alterarUltimo: true, semVerificacao: false);
        Assert.Equal("feat: corrige a descrição", (await git.LerUltimoCommitAsync(raiz))?.Mensagem);
        Assert.Equal("1", Git(raiz, "rev-list", "--count", "HEAD").Trim());
        var situacao = await git.ObterSituacaoAsync(raiz);
        Assert.False(situacao.SemCommits);
        Assert.Equal("Nenhuma alteração.", situacao.ResumoDasAlteracoes);
    }

    [Fact]
    public async Task RecusaCommitSemAlteracoesComMensagemDoGit()
    {
        var raiz = CriarRepositorioComCommit("vazio");

        var falha = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => git.FazerCommitAsync(raiz, "nada", alterarUltimo: false, semVerificacao: false));

        Assert.StartsWith("Não foi possível fazer o commit.", falha.Message);
    }

    [Fact]
    public async Task MostraDiferencasPreparadasENaoPreparadasEDescartaAlteracao()
    {
        var raiz = CriarRepositorioComCommit("diferencas");
        Escrever(raiz, "App.java", "linha 1\nlinha 2 alterada\nlinha 3\n");
        var naoPreparada = Assert.Single((await git.ObterSituacaoAsync(raiz)).NaoPreparadas);

        var diferenca = await git.ObterDiferencaAsync(raiz, naoPreparada);
        Assert.Contains("Removida 2: linha 2", diferenca.Texto);
        Assert.Contains("Adicionada 2: linha 2 alterada", diferenca.Texto);

        await git.PrepararAsync(raiz, [naoPreparada]);
        var preparada = Assert.Single((await git.ObterSituacaoAsync(raiz)).Preparadas);
        Assert.Contains("Adicionada 2: linha 2 alterada", (await git.ObterDiferencaAsync(raiz, preparada)).Texto);

        await git.RemoverDaPreparacaoAsync(raiz, [preparada], semCommits: false);
        await git.DescartarAsync(raiz, Assert.Single((await git.ObterSituacaoAsync(raiz)).NaoPreparadas));
        Assert.Equal("linha 1\nlinha 2\nlinha 3\n", File.ReadAllText(Path.Combine(raiz, "App.java")).Replace("\r\n", "\n"));
        Assert.Equal("Nenhuma alteração.", (await git.ObterSituacaoAsync(raiz)).ResumoDasAlteracoes);
    }

    [Fact]
    public async Task MostraRenomeacaoPreparadaEDesfazAsDuasPontas()
    {
        var raiz = CriarRepositorioComCommit("renomeacao");
        Git(raiz, "mv", "App.java", "Principal.java");

        var renomeada = Assert.Single((await git.ObterSituacaoAsync(raiz)).Preparadas);
        Assert.Equal(TipoDeAlteracao.Renomeado, renomeada.Tipo);
        Assert.Equal("App.java", renomeada.CaminhoAnterior);
        Assert.Equal("Sem diferenças de conteúdo.", (await git.ObterDiferencaAsync(raiz, renomeada)).Resumo);

        await git.RemoverDaPreparacaoAsync(raiz, [renomeada], semCommits: false);
        var depois = await git.ObterSituacaoAsync(raiz);
        Assert.Empty(depois.Preparadas);
        Assert.Contains(depois.NaoPreparadas, alteracao => alteracao.Caminho == "App.java" && alteracao.Tipo == TipoDeAlteracao.Excluido);
        Assert.Contains(depois.NaoPreparadas, alteracao => alteracao.Caminho == "Principal.java" && alteracao.Tipo == TipoDeAlteracao.NaoRastreado);
    }

    [Fact]
    public async Task DescartarCopiaPreservaAsAlteracoesDaOrigem()
    {
        var raiz = CriarRepositorioComCommit("copia");
        Escrever(raiz, "App.java", "class App { int alterado; }\n");
        Escrever(raiz, "Copia.java", "class App {}\n");
        Git(raiz, "add", "Copia.java");

        await git.DescartarAsync(raiz, new AlteracaoNoGit("Copia.java", TipoDeAlteracao.Copiado, AreaDaAlteracao.Preparada, "App.java"));

        Assert.False(File.Exists(Path.Combine(raiz, "Copia.java")));
        Assert.Equal("class App { int alterado; }\n", File.ReadAllText(Path.Combine(raiz, "App.java")));
        var depois = await git.ObterSituacaoAsync(raiz);
        Assert.Empty(depois.Preparadas);
        Assert.Equal("App.java", Assert.Single(depois.NaoPreparadas).Caminho);
    }

    [Fact]
    public async Task DescartarRenomeacaoDevolveAOrigem()
    {
        var raiz = CriarRepositorioComCommit("desfaz-renomeacao");
        Git(raiz, "mv", "App.java", "Principal.java");
        var renomeada = Assert.Single((await git.ObterSituacaoAsync(raiz)).Preparadas);

        await git.DescartarAsync(raiz, renomeada);

        Assert.True(File.Exists(Path.Combine(raiz, "App.java")));
        Assert.False(File.Exists(Path.Combine(raiz, "Principal.java")));
        var depois = await git.ObterSituacaoAsync(raiz);
        Assert.Empty(depois.Preparadas);
        Assert.Empty(depois.NaoPreparadas);
    }

    [Fact]
    public async Task ImpressaoMudaQuandoOConteudoMudaSemMudarASituacao()
    {
        var raiz = CriarRepositorioComCommit("impressao");
        Escrever(raiz, "App.java", "primeira edição\n");
        var alterado = Assert.Single((await git.ObterSituacaoAsync(raiz)).NaoPreparadas);
        var antes = await git.LerImpressaoAsync(raiz, alterado);

        Escrever(raiz, "App.java", "segunda edição\n");

        Assert.Equal(alterado, Assert.Single((await git.ObterSituacaoAsync(raiz)).NaoPreparadas));
        Assert.NotEqual(antes, await git.LerImpressaoAsync(raiz, alterado));
    }

    [Fact]
    public async Task DescartarSemCommitsArquivoEditadoDepoisDePreparado()
    {
        var raiz = CriarRepositorio("sem-commits-parcial");
        Escrever(raiz, "Novo.java", "preparado\n");
        Git(raiz, "add", "Novo.java");
        Escrever(raiz, "Novo.java", "editado depois\n");
        var preparado = Assert.Single((await git.ObterSituacaoAsync(raiz)).Preparadas);

        await git.DescartarAsync(raiz, preparado);

        Assert.False(File.Exists(Path.Combine(raiz, "Novo.java")));
        var depois = await git.ObterSituacaoAsync(raiz);
        Assert.Empty(depois.Preparadas);
        Assert.Empty(depois.NaoPreparadas);
    }

    [Fact]
    public async Task FalhaDaLixeiraDevolveAVersaoPreparada()
    {
        var raiz = CriarRepositorio("lixeira-travada");
        Escrever(raiz, "Novo.java", "somente na preparacao\n");
        Git(raiz, "add", "Novo.java");
        Escrever(raiz, "Novo.java", "editado depois\n");
        var preparado = Assert.Single((await git.ObterSituacaoAsync(raiz)).Preparadas);

        using (new FileStream(Path.Combine(raiz, "Novo.java"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => git.DescartarAsync(raiz, preparado));
        }

        Assert.Equal("somente na preparacao\n", Git(raiz, "show", ":Novo.java"));
        Assert.Equal("editado depois\n", File.ReadAllText(Path.Combine(raiz, "Novo.java")));
    }

    [Fact]
    public async Task FalhaDaLixeiraNaRenomeacaoDevolveOIndice()
    {
        var raiz = CriarRepositorioComCommit("lixeira-renomeacao");
        Git(raiz, "mv", "App.java", "Principal.java");
        var renomeada = Assert.Single((await git.ObterSituacaoAsync(raiz)).Preparadas);

        using (new FileStream(Path.Combine(raiz, "Principal.java"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => git.DescartarAsync(raiz, renomeada));
        }

        Assert.Equal(renomeada, Assert.Single((await git.ObterSituacaoAsync(raiz)).Preparadas));
    }

    [Fact]
    public async Task FalhaDaLixeiraMantemAIntencaoDeAdicionar()
    {
        var raiz = CriarRepositorioComCommit("lixeira-intencao");
        Escrever(raiz, "Novo.java", "class Novo {}\n");
        Git(raiz, "add", "-N", "Novo.java");
        var antes = await git.ObterSituacaoAsync(raiz);
        var novo = antes.NaoPreparadas.Single(alteracao => alteracao.Caminho == "Novo.java");

        using (new FileStream(Path.Combine(raiz, "Novo.java"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => git.DescartarAsync(raiz, novo));
        }

        var depois = await git.ObterSituacaoAsync(raiz);
        Assert.Equal(antes.Preparadas, depois.Preparadas);
        Assert.Equal(antes.NaoPreparadas, depois.NaoPreparadas);
    }

    [Fact]
    public async Task FalhaDoGitDepoisDaLixeiraMantemARenomeacaoPreparada()
    {
        var raiz = CriarRepositorioComCommit("origem-travada");
        Git(raiz, "mv", "App.java", "Principal.java");
        Escrever(raiz, "Principal.java", "linha 1\nlinha 2\nlinha 3\nversao preparada\n");
        Git(raiz, "add", "Principal.java");
        var renomeada = (await git.ObterSituacaoAsync(raiz)).Preparadas.Single(alteracao => alteracao.Caminho == "Principal.java");
        Assert.Equal(TipoDeAlteracao.Renomeado, renomeada.Tipo);
        Assert.Equal("App.java", renomeada.CaminhoAnterior);
        var trava = Path.Combine(raiz, ".git", "index.lock");
        File.WriteAllText(trava, string.Empty);

        var falha = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => git.DescartarAsync(raiz, renomeada));

        File.Delete(trava);
        Assert.StartsWith("Não foi possível concluir o descarte de Principal.java. Já feito: Principal.java foi para a Lixeira.", falha.Message);
        Assert.False(File.Exists(Path.Combine(raiz, "Principal.java")));
        Assert.Equal("linha 1\nlinha 2\nlinha 3\nversao preparada\n", Git(raiz, "show", ":Principal.java"));
    }

    [Fact]
    public async Task DescartarRenomeacaoParaDentroDeUmaPastaComONomeDaOrigem()
    {
        var raiz = CriarRepositorioComCommit("renomeacao-aninhada");
        Git(raiz, "mv", "App.java", "Temporario.java");
        Directory.CreateDirectory(Path.Combine(raiz, "App.java"));
        Git(raiz, "mv", "Temporario.java", "App.java/Interno.java");
        var renomeada = Assert.Single((await git.ObterSituacaoAsync(raiz)).Preparadas);
        Assert.Equal(TipoDeAlteracao.Renomeado, renomeada.Tipo);

        await git.DescartarAsync(raiz, renomeada);

        Assert.Equal("linha 1\nlinha 2\nlinha 3\n", File.ReadAllText(Path.Combine(raiz, "App.java")).Replace("\r\n", "\n"));
        var depois = await git.ObterSituacaoAsync(raiz);
        Assert.Empty(depois.Preparadas);
        Assert.Empty(depois.NaoPreparadas);
    }

    [Fact]
    public async Task DesfazerExclusaoEnviaParaALixeiraOArquivoNovoComOMesmoNome()
    {
        var raiz = CriarRepositorioComCommit("exclusao-recriada");
        Git(raiz, "rm", "-q", "App.java");
        Escrever(raiz, "App.java", "conteudo novo\n");
        var excluido = Assert.Single((await git.ObterSituacaoAsync(raiz)).Preparadas);
        Assert.Equal(TipoDeAlteracao.Excluido, excluido.Tipo);

        Assert.True(await git.DescartarAsync(raiz, excluido));

        Assert.Equal("linha 1\nlinha 2\nlinha 3\n", File.ReadAllText(Path.Combine(raiz, "App.java")).Replace("\r\n", "\n"));
        var depois = await git.ObterSituacaoAsync(raiz);
        Assert.Empty(depois.Preparadas);
        Assert.Empty(depois.NaoPreparadas);
    }

    [Fact]
    public async Task DescartarArquivoNovoJaApagadoDaPastaNaoUsaALixeira()
    {
        var raiz = CriarRepositorioComCommit("novo-apagado");
        Escrever(raiz, "Novo.java", "class Novo {}\n");
        Git(raiz, "add", "Novo.java");
        File.Delete(Path.Combine(raiz, "Novo.java"));
        var novo = Assert.Single((await git.ObterSituacaoAsync(raiz)).Preparadas);

        Assert.False(await git.DescartarAsync(raiz, novo));

        var depois = await git.ObterSituacaoAsync(raiz);
        Assert.Empty(depois.Preparadas);
        Assert.Empty(depois.NaoPreparadas);
    }

    [Fact]
    public async Task DescartarArquivoNoLugarDeUmaPastaNaoMexeNosOutrosArquivosDaPasta()
    {
        var raiz = CriarRepositorio("arquivo-no-lugar-da-pasta");
        Escrever(raiz, "dir/A.java", "class A {}\n");
        Escrever(raiz, "dir/B.java", "class B {}\n");
        Git(raiz, "add", "-A");
        Git(raiz, "commit", "-q", "-m", "inicial");
        Git(raiz, "rm", "-q", "-r", "dir");
        Escrever(raiz, "dir", "agora sou um arquivo\n");
        Git(raiz, "add", "dir");
        var arquivo = (await git.ObterSituacaoAsync(raiz)).Preparadas.Single(alteracao => alteracao.Caminho == "dir");

        await git.DescartarAsync(raiz, arquivo);

        var depois = await git.ObterSituacaoAsync(raiz);
        Assert.Equal(["dir/A.java", "dir/B.java"], depois.Preparadas.Select(alteracao => alteracao.Caminho).Order(StringComparer.Ordinal));
        Assert.All(depois.Preparadas, alteracao => Assert.Equal(TipoDeAlteracao.Excluido, alteracao.Tipo));
    }

    [Fact]
    public async Task DesfazerRenomeacaoEnviaParaALixeiraOArquivoNovoNaOrigem()
    {
        var raiz = CriarRepositorioComCommit("origem-ocupada");
        Git(raiz, "mv", "App.java", "Legado.java");
        Escrever(raiz, "App.java", "codigo novo na origem\n");
        var renomeada = (await git.ObterSituacaoAsync(raiz)).Preparadas.Single(alteracao => alteracao.Caminho == "Legado.java");
        Assert.Equal(TipoDeAlteracao.Renomeado, renomeada.Tipo);

        await git.DescartarAsync(raiz, renomeada);

        Assert.Equal("linha 1\nlinha 2\nlinha 3\n", File.ReadAllText(Path.Combine(raiz, "App.java")).Replace("\r\n", "\n"));
        Assert.False(File.Exists(Path.Combine(raiz, "Legado.java")));
    }

    [Fact]
    public async Task RecusaDesfazerRenomeacaoParaDentroDeUmaPastaComOutrosArquivos()
    {
        var raiz = CriarRepositorioComCommit("aninhada-com-outros");
        Git(raiz, "mv", "App.java", "Temporario.java");
        Directory.CreateDirectory(Path.Combine(raiz, "App.java"));
        Git(raiz, "mv", "Temporario.java", "App.java/Interno.java");
        Escrever(raiz, "App.java/Outro.java", "class Outro {}\n");
        var renomeada = (await git.ObterSituacaoAsync(raiz)).Preparadas.Single(alteracao => alteracao.Caminho == "App.java/Interno.java");

        var falha = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => git.DescartarAsync(raiz, renomeada));

        Assert.EndsWith("Nada foi alterado.", falha.Message);
        Assert.True(File.Exists(Path.Combine(raiz, "App.java", "Interno.java")));
        Assert.True(File.Exists(Path.Combine(raiz, "App.java", "Outro.java")));
    }

    [Fact]
    public async Task RecusaDesfazerExclusaoQuandoUmaPastaOcupaOLugar()
    {
        var raiz = CriarRepositorioComCommit("pasta-no-lugar");
        Git(raiz, "rm", "-q", "App.java");
        Escrever(raiz, "App.java/rascunho.txt", "rascunho\n");
        Git(raiz, "add", "-A");
        var excluido = (await git.ObterSituacaoAsync(raiz)).Preparadas.Single(alteracao => alteracao.Caminho == "App.java");
        Assert.Equal(TipoDeAlteracao.Excluido, excluido.Tipo);

        var falha = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => git.DescartarAsync(raiz, excluido));

        Assert.EndsWith("Nada foi alterado.", falha.Message);
        Assert.Equal("rascunho\n", File.ReadAllText(Path.Combine(raiz, "App.java", "rascunho.txt")));
        Assert.Equal("rascunho\n", Git(raiz, "show", ":App.java/rascunho.txt"));
    }

    [Fact]
    public async Task RecusaDesfazerExclusaoQuandoAPastaSoExisteNoIndice()
    {
        var raiz = CriarRepositorioComCommit("pasta-so-no-indice");
        Git(raiz, "rm", "-q", "App.java");
        Escrever(raiz, "App.java/rascunho.txt", "rascunho\n");
        Git(raiz, "add", "-A");
        Directory.Delete(Path.Combine(raiz, "App.java"), recursive: true);
        var excluido = (await git.ObterSituacaoAsync(raiz)).Preparadas.Single(alteracao => alteracao.Caminho == "App.java");

        var falha = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => git.DescartarAsync(raiz, excluido));

        Assert.EndsWith("Nada foi alterado.", falha.Message);
        Assert.Equal("rascunho\n", Git(raiz, "show", ":App.java/rascunho.txt"));
    }

    [Fact]
    public async Task RecusaDesfazerRenomeacaoAninhadaComOutroArquivoSoNoIndice()
    {
        var raiz = CriarRepositorioComCommit("aninhada-so-no-indice");
        Git(raiz, "mv", "App.java", "Temporario.java");
        Directory.CreateDirectory(Path.Combine(raiz, "App.java"));
        Git(raiz, "mv", "Temporario.java", "App.java/Interno.java");
        Escrever(raiz, "App.java/rascunho.txt", "rascunho\n");
        Git(raiz, "add", "App.java/rascunho.txt");
        File.Delete(Path.Combine(raiz, "App.java", "rascunho.txt"));
        var renomeada = (await git.ObterSituacaoAsync(raiz)).Preparadas.Single(alteracao => alteracao.Caminho == "App.java/Interno.java");

        var falha = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => git.DescartarAsync(raiz, renomeada));

        Assert.EndsWith("Nada foi alterado.", falha.Message);
        Assert.Equal("rascunho\n", Git(raiz, "show", ":App.java/rascunho.txt"));
        Assert.True(File.Exists(Path.Combine(raiz, "App.java", "Interno.java")));
    }

    [Fact]
    public async Task RecusaDesfazerRenomeacaoAninhadaComEntradaQueDifereSoNaCaixa()
    {
        var raiz = CriarRepositorioComCommit("aninhada-caixa");
        var objeto = Git(raiz, "rev-parse", "HEAD:App.java").Trim();
        Git(raiz, "mv", "App.java", "Temporario.java");
        Directory.CreateDirectory(Path.Combine(raiz, "App.java"));
        Git(raiz, "mv", "Temporario.java", "App.java/Interno.java");
        Git(raiz, "update-index", "--add", "--cacheinfo", $"100644,{objeto},App.java/interno.java");
        var renomeada = (await git.ObterSituacaoAsync(raiz)).Preparadas.Single(alteracao => alteracao.Caminho == "App.java/Interno.java");

        var falha = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => git.DescartarAsync(raiz, renomeada));

        Assert.EndsWith("Nada foi alterado.", falha.Message);
        Assert.Contains("App.java/interno.java", Git(raiz, "ls-files", "--", "App.java"));
    }

    [Fact]
    public async Task ImpressaoMudaQuandoOUltimoCommitMuda()
    {
        var raiz = CriarRepositorioComCommit("impressao-head");
        Escrever(raiz, "Outro.java", "class Outro {}\n");
        Git(raiz, "add", "Outro.java");
        Git(raiz, "commit", "-q", "-m", "segundo");
        Escrever(raiz, "App.java", "editado\n");
        var alterado = Assert.Single((await git.ObterSituacaoAsync(raiz)).NaoPreparadas);
        var antes = await git.LerImpressaoAsync(raiz, alterado);

        Git(raiz, "reset", "-q", "--soft", "HEAD~1");

        Assert.NotEqual(antes, await git.LerImpressaoAsync(raiz, alterado));
    }

    [Fact]
    public async Task MostraArquivoNaoRastreadoComoLinhasAdicionadas()
    {
        var raiz = CriarRepositorioComCommit("nao-rastreado");
        Escrever(raiz, "Novo.java", "a\nb\n");
        var novo = (await git.ObterSituacaoAsync(raiz)).NaoPreparadas.Single(alteracao => alteracao.Caminho == "Novo.java");

        var diferenca = await git.ObterDiferencaAsync(raiz, novo);

        Assert.Equal("2 linhas adicionadas, em 1 trecho.", diferenca.Resumo);
    }

    [Fact]
    public async Task RecusaDescartarCaminhoForaDoRepositorio()
    {
        var raiz = CriarRepositorioComCommit("fora");

        await Assert.ThrowsAsync<FalhaDeOperacaoException>(() =>
            git.DescartarAsync(raiz, new AlteracaoNoGit("../fora.txt", TipoDeAlteracao.NaoRastreado, AreaDaAlteracao.NaoPreparada)));
    }

    [Fact]
    public async Task PublicaEnviaBuscaERecebeComRemotoLocal()
    {
        var remoto = pasta.Combinar("remoto.git");
        Directory.CreateDirectory(remoto);
        Git(remoto, "init", "-q", "--bare", "-b", "main");
        var origem = CriarRepositorioComCommit("origem");
        Git(origem, "branch", "-M", "main");
        Git(origem, "remote", "add", "origin", remoto);

        await git.EnviarAsync(origem, "main", publicar: true, semVerificacao: false);
        var publicada = await git.ObterSituacaoAsync(origem);
        Assert.Equal("origin/main", publicada.Upstream);
        Assert.Equal(0, publicada.Adiante);

        var copia = pasta.Combinar("copia");
        Git(pasta.Caminho, "clone", "-q", remoto, copia);
        ConfigurarIdentidade(copia);
        Escrever(copia, "Outro.java", "class Outro {}\n");
        Git(copia, "add", "-A");
        Git(copia, "commit", "-q", "-m", "outro");
        Git(copia, "push", "-q");

        await git.BuscarAsync(origem);
        Assert.Equal(1, (await git.ObterSituacaoAsync(origem)).Atras);

        await git.ReceberAsync(origem, "main");
        var recebida = await git.ObterSituacaoAsync(origem);
        Assert.Equal(0, recebida.Atras);
        Assert.True(File.Exists(Path.Combine(origem, "Outro.java")));

        Escrever(origem, "Terceiro.java", "class Terceiro {}\n");
        await git.PrepararAsync(origem, null);
        await git.FazerCommitAsync(origem, "terceiro", alterarUltimo: false, semVerificacao: false);
        Assert.Equal(1, (await git.ObterSituacaoAsync(origem)).Adiante);
        Git(origem, "config", "push.followTags", "true");
        Git(origem, "tag", "-a", "v1", "-m", "versão 1");
        await git.EnviarAsync(origem, "main", publicar: false, semVerificacao: false);
        Assert.Equal(0, (await git.ObterSituacaoAsync(origem)).Adiante);
        Assert.Equal(string.Empty, Git(remoto, "tag", "--list").Trim());
    }

    [Fact]
    public async Task ReceberRecusaQuandoABranchAtivaNaoEAInformada()
    {
        var remoto = pasta.Combinar("trocada.git");
        Directory.CreateDirectory(remoto);
        Git(remoto, "init", "-q", "--bare", "-b", "main");
        var origem = CriarRepositorioComCommit("trocada");
        Git(origem, "branch", "-M", "main");
        Git(origem, "remote", "add", "origin", remoto);
        await git.EnviarAsync(origem, "main", publicar: true, semVerificacao: false);
        Git(origem, "checkout", "-q", "-b", "outra");
        await git.EnviarAsync(origem, "outra", publicar: true, semVerificacao: false);
        Git(origem, "checkout", "-q", "main");
        var commitDaMain = Git(origem, "rev-parse", "HEAD").Trim();

        var falha = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => git.ReceberAsync(origem, "outra"));

        Assert.Contains("deixou de ser outra", falha.Message);
        Assert.Equal(commitDaMain, Git(origem, "rev-parse", "HEAD").Trim());
    }

    [Fact]
    public async Task EnviarEReceberNaoForcamNemMesclamQuandoAsBranchesDivergem()
    {
        var remoto = pasta.Combinar("divergente.git");
        Directory.CreateDirectory(remoto);
        Git(remoto, "init", "-q", "--bare", "-b", "main");
        var origem = CriarRepositorioComCommit("local");
        Git(origem, "branch", "-M", "main");
        Git(origem, "remote", "add", "origin", remoto);
        await git.EnviarAsync(origem, "main", publicar: true, semVerificacao: false);
        Git(origem, "config", "remote.origin.push", "+refs/heads/*:refs/heads/*");

        var copia = pasta.Combinar("outra-copia");
        Git(pasta.Caminho, "clone", "-q", remoto, copia);
        ConfigurarIdentidade(copia);
        Escrever(copia, "Remoto.java", "class Remoto {}\n");
        Git(copia, "add", "-A");
        Git(copia, "commit", "-q", "-m", "remoto");
        Git(copia, "push", "-q");
        var commitRemoto = Git(remoto, "rev-parse", "main").Trim();

        Escrever(origem, "Local.java", "class Local {}\n");
        await git.PrepararAsync(origem, null);
        await git.FazerCommitAsync(origem, "local", alterarUltimo: false, semVerificacao: false);
        var commitLocal = Git(origem, "rev-parse", "HEAD").Trim();

        await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => git.EnviarAsync(origem, "main", publicar: false, semVerificacao: false));
        Assert.Equal(commitRemoto, Git(remoto, "rev-parse", "main").Trim());

        await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => git.ReceberAsync(origem, "main"));
        Assert.Equal(commitLocal, Git(origem, "rev-parse", "HEAD").Trim());
        var situacao = await git.ObterSituacaoAsync(origem);
        Assert.Equal((1, 1), (situacao.Adiante, situacao.Atras));
    }

    [Fact]
    public async Task PrepararTodasNaoIncluiUmRepositorioInterno()
    {
        var pai = CriarRepositorioComCommit("pai");
        var filho = CriarRepositorioComCommit(Path.Combine("pai", "filho"));
        Escrever(pai, "Novo.java", "class Novo {}\n");

        await git.PrepararAsync(pai, null);

        Assert.Equal(["Novo.java"], (await git.ObterSituacaoAsync(pai)).Preparadas.Select(alteracao => alteracao.Caminho));
        Assert.DoesNotContain("filho", Git(pai, "ls-files", "--stage"));
        Assert.True(Directory.Exists(Path.Combine(filho, ".git")));
    }

    [Fact]
    public async Task NaoOperaNoRepositorioAcimaQuandoAPastaDeixouDeSerRepositorio()
    {
        var pai = CriarRepositorioComCommit("acima");
        var antigo = Path.Combine(pai, "antigo");
        Escrever(antigo, "A.java", "class A {}\n");

        await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => git.ObterSituacaoAsync(antigo));
        await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => git.PrepararAsync(antigo, null));
        Assert.Empty(Git(pai, "diff", "--cached", "--name-only").Trim());
    }

    [Fact]
    public async Task ConfereARaizQuandoOCaminhoAcimaTemPontoEVirgula()
    {
        var pai = CriarRepositorioComCommit("com;ponto");
        var antigo = Path.Combine(pai, "antigo");
        Escrever(antigo, "A.java", "class A {}\n");
        var membro = CriarRepositorioComCommit(Path.Combine("com;ponto", "membro"));

        await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => git.ObterSituacaoAsync(antigo));
        Assert.False((await git.ObterSituacaoAsync(membro)).SemCommits);
    }

    [Fact]
    public async Task DescartaComoORollbackVoltandoAoUltimoCommitInclusiveOQueEstaPreparado()
    {
        var raiz = CriarRepositorioComCommit("rollback");
        Escrever(raiz, "App.java", "preparado\n");
        Git(raiz, "add", "App.java");
        Escrever(raiz, "App.java", "preparado e editado\n");

        await git.DescartarAsync(raiz, Assert.Single((await git.ObterSituacaoAsync(raiz)).Preparadas));

        Assert.Equal("linha 1\nlinha 2\nlinha 3\n", File.ReadAllText(Path.Combine(raiz, "App.java")).Replace("\r\n", "\n"));
        Assert.Equal("Nenhuma alteração.", (await git.ObterSituacaoAsync(raiz)).ResumoDasAlteracoes);
    }

    [Fact]
    public async Task DescartaUmaExclusaoPreparadaDevolvendoOArquivo()
    {
        var raiz = CriarRepositorioComCommit("rollback-exclusao");
        Git(raiz, "rm", "-q", "App.java");

        await git.DescartarAsync(raiz, Assert.Single((await git.ObterSituacaoAsync(raiz)).Preparadas));

        Assert.True(File.Exists(Path.Combine(raiz, "App.java")));
        Assert.Equal("Nenhuma alteração.", (await git.ObterSituacaoAsync(raiz)).ResumoDasAlteracoes);
    }

    [Fact]
    public async Task SemVerificacaoIgnoraOHookDeCommit()
    {
        var raiz = CriarRepositorioComCommit("sem-verificacao");
        Escrever(raiz, ".git/hooks/pre-commit", "#!/bin/sh\necho recusado pelo hook >&2\nexit 1\n");
        Escrever(raiz, "App.java", "alterado\n");
        Git(raiz, "add", "App.java");

        await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => git.FazerCommitAsync(raiz, "com hook", alterarUltimo: false, semVerificacao: false));
        await git.FazerCommitAsync(raiz, "sem hook", alterarUltimo: false, semVerificacao: true);

        Assert.Equal("sem hook", (await git.LerHistoricoAsync(raiz, 1))[0].Resumo);
    }

    [Fact]
    public async Task LeOHistoricoEOsArquivosDeCadaCommit()
    {
        var raiz = CriarRepositorioComCommit("historico");
        Git(raiz, "branch", "-M", "main");
        Assert.Empty(await git.LerHistoricoAsync(CriarRepositorio("historico-vazio"), 10));
        Escrever(raiz, "App.java", "segunda versão\n");
        Git(raiz, "commit", "-q", "-am", "segundo");

        var historico = await git.LerHistoricoAsync(raiz, 10);

        Assert.Equal(["segundo", "inicial"], historico.Select(commit => commit.Resumo));
        Assert.Equal("atual, main", Assert.Single(historico[0].Referencias));
        Assert.Contains("segundo, Teste,", historico[0].Descricao);
        var segundo = await git.LerCommitAsync(raiz, historico[0].Hash);
        Assert.Equal("segundo", segundo.Mensagem);
        Assert.Equal(TipoDeAlteracao.Modificado, Assert.Single(segundo.Arquivos).Tipo);
        var inicial = await git.LerCommitAsync(raiz, historico[1].Hash);
        Assert.Equal(("App.java", TipoDeAlteracao.Adicionado), (Assert.Single(inicial.Arquivos).Caminho, inicial.Arquivos[0].Tipo));
    }

    [Fact]
    public async Task CriaListaETrocaDeBranchEFazCheckoutDeUmCommit()
    {
        var raiz = CriarRepositorioComCommit("branches");
        Git(raiz, "branch", "-M", "main");
        var inicial = (await git.LerHistoricoAsync(raiz, 1))[0].Hash;
        Escrever(raiz, "App.java", "segunda versão\n");
        Git(raiz, "commit", "-q", "-am", "segundo");

        await git.CriarBranchAsync(raiz, "feature/nova", null);
        Assert.Equal("feature/nova", (await git.ObterSituacaoAsync(raiz)).Branch);
        Assert.Equal("Já existe uma branch chamada main.", await git.ValidarNomeDeBranchAsync(raiz, "main"));
        Assert.NotNull(await git.ValidarNomeDeBranchAsync(raiz, "nome com espaço"));
        Assert.Null(await git.ValidarNomeDeBranchAsync(raiz, "fix/outra"));

        var branches = await git.ListarBranchesAsync(raiz);
        Assert.Equal(["feature/nova", "main"], branches.Select(branch => branch.Nome));
        Assert.True(branches[0].Atual);

        await git.TrocarDeBranchAsync(raiz, branches[1]);
        Assert.Equal("main", (await git.ObterSituacaoAsync(raiz)).Branch);

        await git.IrAoCommitAsync(raiz, inicial);
        var destacado = await git.ObterSituacaoAsync(raiz);
        Assert.Null(destacado.Branch);
        Assert.Equal(inicial, destacado.Commit);

        await git.CriarBranchAsync(raiz, "a-partir-do-inicial", inicial);
        Assert.Equal("a-partir-do-inicial", (await git.ObterSituacaoAsync(raiz)).Branch);
    }

    [Fact]
    public async Task MesclaParaNoConflitoEAbortaOMerge()
    {
        var raiz = CriarRepositorioComCommit("merge");
        Git(raiz, "branch", "-M", "main");
        Git(raiz, "switch", "-q", "-c", "outra");
        Escrever(raiz, "Outra.java", "class Outra {}\n");
        Escrever(raiz, "App.java", "linha da outra\n");
        Git(raiz, "add", "-A");
        Git(raiz, "commit", "-q", "-m", "outra");
        Git(raiz, "switch", "-q", "main");
        Escrever(raiz, "App.java", "linha da main\n");
        Git(raiz, "commit", "-q", "-am", "main");

        Assert.False(await git.MesclarAsync(raiz, "outra"));
        Assert.True((await git.ObterSituacaoAsync(raiz)).TemConflitos);
        var recusa = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => git.MesclarAsync(raiz, "outra"));
        Assert.StartsWith("Há um merge em andamento.", recusa.Message);

        Assert.Equal(OperacaoInterrompida.Merge, await git.AbortarAsync(raiz));
        Assert.Equal("Nenhuma alteração.", (await git.ObterSituacaoAsync(raiz)).ResumoDasAlteracoes);
        Assert.Equal(OperacaoInterrompida.Nenhuma, await git.AbortarAsync(raiz));
    }

    [Fact]
    public async Task MesclaSemConflitoERevertUmCommit()
    {
        var raiz = CriarRepositorioComCommit("revert");
        Git(raiz, "branch", "-M", "main");
        Git(raiz, "switch", "-q", "-c", "outra");
        Escrever(raiz, "Outra.java", "class Outra {}\n");
        Git(raiz, "add", "-A");
        Git(raiz, "commit", "-q", "-m", "outra");
        Git(raiz, "switch", "-q", "main");

        Escrever(raiz, "App.java", "linha da main\n");
        Git(raiz, "commit", "-q", "-am", "main");
        Assert.True(await git.MesclarAsync(raiz, "outra"));
        Assert.True(File.Exists(Path.Combine(raiz, "Outra.java")));
        var merge = (await git.LerHistoricoAsync(raiz, 1))[0];
        Assert.True(merge.EhMerge);
        var arquivoDoMerge = Assert.Single((await git.LerCommitAsync(raiz, merge.Hash)).Arquivos);
        Assert.Equal("Outra.java", arquivoDoMerge.Caminho);
        Assert.Contains("Adicionada 1: class Outra {}", (await git.ObterDiferencaNoCommitAsync(raiz, merge.Hash, arquivoDoMerge)).Texto);
        Git(raiz, "commit", "-q", "--allow-empty", "-m", "depois do merge");
        Escrever(raiz, "Outra.java", "class Outra { int x; }\n");
        Git(raiz, "commit", "-q", "-am", "altera outra");

        Assert.True(await git.ReverterCommitAsync(raiz, (await git.LerHistoricoAsync(raiz, 1))[0].Hash));
        Assert.Equal("class Outra {}\n", File.ReadAllText(Path.Combine(raiz, "Outra.java")).Replace("\r\n", "\n"));
        Assert.StartsWith("Revert", (await git.LerHistoricoAsync(raiz, 1))[0].Resumo);
    }

    private string CriarRepositorio(string nome)
    {
        var raiz = pasta.Combinar(nome);
        Directory.CreateDirectory(raiz);
        Git(raiz, "init", "-q");
        ConfigurarIdentidade(raiz);
        Git(raiz, "config", "core.autocrlf", "false");
        return raiz;
    }

    private string CriarRepositorioComCommit(string nome)
    {
        var raiz = CriarRepositorio(nome);
        Escrever(raiz, "App.java", "linha 1\nlinha 2\nlinha 3\n");
        Git(raiz, "add", "-A");
        Git(raiz, "commit", "-q", "-m", "inicial");
        return raiz;
    }

    private static void ConfigurarIdentidade(string raiz)
    {
        Git(raiz, "config", "user.name", "Teste");
        Git(raiz, "config", "user.email", "teste@example.invalid");
        Git(raiz, "config", "commit.gpgsign", "false");
    }

    private static void Escrever(string raiz, string caminhoRelativo, string conteudo)
    {
        var caminho = Path.Combine(raiz, caminhoRelativo);
        Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
        File.WriteAllText(caminho, conteudo, new UTF8Encoding(false));
    }

    private static string Git(string pasta, params string[] argumentos)
    {
        var inicio = new ProcessStartInfo("git") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argumento in (string[])["-C", pasta, .. argumentos])
        {
            inicio.ArgumentList.Add(argumento);
        }

        using var processo = Process.Start(inicio)!;
        var saida = processo.StandardOutput.ReadToEnd();
        var erro = processo.StandardError.ReadToEnd();
        processo.WaitForExit();
        Assert.True(processo.ExitCode == 0, erro);
        return saida;
    }
}
