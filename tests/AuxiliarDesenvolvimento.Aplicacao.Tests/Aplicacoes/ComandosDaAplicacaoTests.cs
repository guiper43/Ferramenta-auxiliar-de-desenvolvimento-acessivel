using AuxiliarDesenvolvimento.Aplicacao.Aplicacoes;
using AuxiliarDesenvolvimento.Aplicacao.Builds;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Aplicacoes;

public sealed class ComandosDaAplicacaoTests
{
    [Fact]
    public void ExecutaComOPerfilPadraoDoProjeto()
    {
        var montado = ComandosDaAplicacao.Montar(FerramentaDeBuild.Maven, null, ModoDeExecucao.Normal, 5005);

        Assert.True(montado.Sucesso);
        Assert.Equal("mvnw.cmd spring-boot:run", montado.Valor!.Texto);
        Assert.Equal("execução da aplicação", montado.Valor.Descricao);
    }

    [Fact]
    public void DepuraComPerfilEAgenteNaPortaDoCadastro()
    {
        var montado = ComandosDaAplicacao.Montar(FerramentaDeBuild.Maven, "local", ModoDeExecucao.Depuracao, 5006);

        Assert.Equal(
            "mvnw.cmd spring-boot:run -Dspring-boot.run.profiles=local -Dspring-boot.run.jvmArguments=-agentlib:jdwp=transport=dt_socket,server=y,suspend=y,address=127.0.0.1:5006",
            montado.Valor!.Texto);
        Assert.Equal("depuração da aplicação", montado.Valor.Descricao);
    }

    [Fact]
    public void RecusaGradleNesteIncremento()
    {
        var montado = ComandosDaAplicacao.Montar(FerramentaDeBuild.Gradle, null, ModoDeExecucao.Normal, 5005);

        Assert.False(montado.Sucesso);
        Assert.Contains("só atende repositórios Maven", montado.Mensagem);
    }

    [Theory]
    [InlineData("local&calc")]
    [InlineData("a b")]
    public void RecusaPerfilComCaracteresNaoAceitos(string perfil)
    {
        Assert.False(ComandosDaAplicacao.Montar(FerramentaDeBuild.Maven, perfil, ModoDeExecucao.Normal, 5005).Sucesso);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(70000)]
    public void RecusaPortaDeDepuracaoInvalida(int porta)
    {
        Assert.False(ComandosDaAplicacao.Montar(FerramentaDeBuild.Maven, null, ModoDeExecucao.Depuracao, porta).Sucesso);
    }
}
