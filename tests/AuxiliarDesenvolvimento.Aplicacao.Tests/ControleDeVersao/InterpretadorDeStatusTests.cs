using AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.ControleDeVersao;

public class InterpretadorDeStatusTests
{
    private static string Saida(params string[] registros) => string.Join('\0', registros) + '\0';

    [Fact]
    public void SeparaAlteracoesPreparadasENaoPreparadasDoMesmoArquivo()
    {
        var situacao = InterpretadorDeStatus.Interpretar(Saida(
            "# branch.oid 1234567890abcdef",
            "# branch.head main",
            "# branch.upstream origin/main",
            "# branch.ab +2 -1",
            "1 MM N... 100644 100644 100644 aaa bbb src/Pedido Service.java",
            "1 .D N... 100644 100644 000000 aaa aaa README.md",
            "? docs/Configuração nova.md"));

        Assert.Equal("main", situacao.Branch);
        Assert.Equal("1234567890abcdef", situacao.Commit);
        Assert.Equal("1234567", situacao.CommitAbreviado);
        Assert.Equal("origin/main", situacao.Upstream);
        Assert.Equal(2, situacao.Adiante);
        Assert.Equal(1, situacao.Atras);
        var preparada = Assert.Single(situacao.Preparadas);
        Assert.Equal(new AlteracaoNoGit("src/Pedido Service.java", TipoDeAlteracao.Modificado, AreaDaAlteracao.Preparada), preparada);
        Assert.Equal(
            ["docs/Configuração nova.md", "README.md", "src/Pedido Service.java"],
            situacao.NaoPreparadas.Select(alteracao => alteracao.Caminho));
        Assert.Equal(TipoDeAlteracao.NaoRastreado, situacao.NaoPreparadas[0].Tipo);
        Assert.Equal(TipoDeAlteracao.Excluido, situacao.NaoPreparadas[1].Tipo);
        Assert.Equal("Branch main, 2 commits a enviar e 1 commit a receber de origin/main.", situacao.DescricaoDaBranch);
        Assert.Equal("3 alterações e 1 preparada para o commit.", situacao.ResumoDasAlteracoes);
    }

    [Fact]
    public void LeRenomeacaoComCaminhoAnteriorNoRegistroSeguinte()
    {
        var situacao = InterpretadorDeStatus.Interpretar(Saida(
            "# branch.oid abcdef1234",
            "# branch.head feature/x",
            "2 R. N... 100644 100644 100644 aaa aaa R100 src/Novo.java",
            "src/Velho.java"));

        var renomeado = Assert.Single(situacao.Preparadas);
        Assert.Equal(TipoDeAlteracao.Renomeado, renomeado.Tipo);
        Assert.Equal("src/Velho.java", renomeado.CaminhoAnterior);
        Assert.Equal("Novo.java, renomeado de src/Velho.java, em src", renomeado.DescricaoAcessivel);
        Assert.Empty(situacao.NaoPreparadas);
        Assert.Equal("Branch feature/x, sem branch remota. Enviar publica a branch em origin.", situacao.DescricaoDaBranch);
    }

    [Fact]
    public void ColocaConflitosNoInicioDasAlteracoes()
    {
        var situacao = InterpretadorDeStatus.Interpretar(Saida(
            "# branch.oid abcdef1234",
            "# branch.head main",
            "? a.txt",
            "u UU N... 100644 100644 100644 100644 aaa bbb ccc z/Conflito.java"));

        Assert.Equal(TipoDeAlteracao.EmConflito, situacao.NaoPreparadas[0].Tipo);
        Assert.Equal("Conflito.java, em conflito, em z", situacao.NaoPreparadas[0].DescricaoAcessivel);
        Assert.True(situacao.TemConflitos);
    }

    [Fact]
    public void ReconheceRepositorioSemCommitsEHeadDestacado()
    {
        var semCommits = InterpretadorDeStatus.Interpretar(Saida("# branch.oid (initial)", "# branch.head main", "1 A. N... 000000 100644 100644 000 aaa App.java"));
        var destacado = InterpretadorDeStatus.Interpretar(Saida("# branch.oid 9876543210", "# branch.head (detached)"));

        Assert.True(semCommits.SemCommits);
        Assert.Equal("Branch main, ainda sem commits.", semCommits.DescricaoDaBranch);
        Assert.Equal("1 alteração preparada para o commit.", semCommits.ResumoDasAlteracoes);
        Assert.Equal("App.java, adicionado, na raiz", semCommits.Preparadas[0].DescricaoAcessivel);
        Assert.Null(destacado.Branch);
        Assert.Equal("Nenhuma branch ativa: HEAD destacado no commit 9876543.", destacado.DescricaoDaBranch);
        Assert.Equal("Nenhuma alteração.", destacado.ResumoDasAlteracoes);
    }

    [Fact]
    public void DescreveBranchSincronizada()
    {
        var situacao = InterpretadorDeStatus.Interpretar(Saida("# branch.oid abc1234567", "# branch.head main", "# branch.upstream origin/main", "# branch.ab +0 -0"));

        Assert.Equal("Branch main, sincronizada com origin/main.", situacao.DescricaoDaBranch);
    }

    [Fact]
    public void IgnoraRepositorioInternoListadoComoPastaNaoRastreada()
    {
        var situacao = InterpretadorDeStatus.Interpretar(Saida(
            "# branch.oid 1234567890abcdef",
            "# branch.head main",
            "? modulo/",
            "? novo.txt"));

        Assert.Equal(["novo.txt"], situacao.NaoPreparadas.Select(alteracao => alteracao.Caminho));
    }
}
