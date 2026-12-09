using AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.ControleDeVersao;

public class InterpretadorDeHistoricoTests
{
    private const char Campo = InterpretadorDeHistorico.SeparadorDeCampos;
    private const char Registro = InterpretadorDeHistorico.SeparadorDeRegistros;

    [Fact]
    public void LeCommitsComReferenciasEMerge()
    {
        var saida = string.Join(Campo, "a1b2c3d4e5", "p1 p2", "Ana", "2026-12-01T10:30:00-03:00", "HEAD -> main, origin/main, tag: v1", "merge: integra a outra") + Registro + "\n"
            + string.Join(Campo, "f6e5d4c3b2", string.Empty, "Bia", "2026-11-30T09:00:00-03:00", string.Empty, "inicial") + Registro;

        var commits = InterpretadorDeHistorico.Commits(saida);

        Assert.Equal(2, commits.Count);
        Assert.True(commits[0].EhMerge);
        Assert.Equal(["atual, main", "origin/main", "tag v1"], commits[0].Referencias);
        Assert.Equal("a1b2c3d", commits[0].HashAbreviado);
        Assert.StartsWith("merge: integra a outra, Ana, ", commits[0].Descricao);
        Assert.EndsWith(", a1b2c3d, merge, atual, main, origin/main, tag v1", commits[0].Descricao);
        Assert.False(commits[1].EhMerge);
        Assert.Empty(commits[1].Referencias);
        Assert.EndsWith(", f6e5d4c", commits[1].Descricao);
    }

    [Fact]
    public void ListaBranchesLocaisAntesDasRemotasComAAtualPrimeiro()
    {
        var saida = string.Join('\n',
            string.Join(Campo, "refs/remotes/origin/HEAD", "origin", string.Empty, " "),
            string.Join(Campo, "refs/remotes/origin/main", "origin/main", string.Empty, " "),
            string.Join(Campo, "refs/heads/feature/x", "feature/x", string.Empty, " "),
            string.Join(Campo, "refs/heads/main", "main", "origin/main", "*"));

        var branches = InterpretadorDeHistorico.Branches(saida);

        Assert.Equal(["main", "feature/x", "origin/main"], branches.Select(branch => branch.Nome));
        Assert.Equal("main, atual, segue origin/main", branches[0].Descricao);
        Assert.Equal("feature/x, sem branch remota", branches[1].Descricao);
        Assert.Equal("origin/main, remota", branches[2].Descricao);
        Assert.Equal("main", branches[2].NomeLocal);
    }

    [Fact]
    public void LeArquivosDoCommitComRenomeacao()
    {
        var saida = string.Join('\0', "M", "src/A.java", "R087", "antigo/B.java", "novo/B.java", "D", "C.java", "A", "D.java") + '\0';

        var arquivos = InterpretadorDeHistorico.Arquivos(saida);

        Assert.Equal(
            [
                new AlteracaoNoGit("src/A.java", TipoDeAlteracao.Modificado, AreaDaAlteracao.Preparada),
                new AlteracaoNoGit("novo/B.java", TipoDeAlteracao.Renomeado, AreaDaAlteracao.Preparada, "antigo/B.java"),
                new AlteracaoNoGit("C.java", TipoDeAlteracao.Excluido, AreaDaAlteracao.Preparada),
                new AlteracaoNoGit("D.java", TipoDeAlteracao.Adicionado, AreaDaAlteracao.Preparada),
            ],
            arquivos);
    }

    [Theory]
    [InlineData("feature/tela-de-git", null)]
    [InlineData("fix/foco_1", null)]
    [InlineData("", "Escreva o nome da branch.")]
    [InlineData("MAIN", "Já existe uma branch chamada MAIN.")]
    [InlineData("com espaço", "inválido")]
    [InlineData("-x", "inválido")]
    [InlineData("a..b", "inválido")]
    [InlineData("a/", "inválido")]
    [InlineData("a/.oculta", "inválido")]
    [InlineData("a.lock", "inválido")]
    [InlineData("a:b", "inválido")]
    [InlineData("a@{b", "inválido")]
    public void ValidaNomesDeBranch(string nome, string? esperado)
    {
        var resultado = NomeDeBranch.Validar(nome, ["main"]);

        if (esperado is null)
        {
            Assert.Null(resultado);
        }
        else if (esperado == "inválido")
        {
            Assert.Contains("não é um nome válido de branch", resultado);
        }
        else
        {
            Assert.Equal(esperado, resultado);
        }
    }
}
