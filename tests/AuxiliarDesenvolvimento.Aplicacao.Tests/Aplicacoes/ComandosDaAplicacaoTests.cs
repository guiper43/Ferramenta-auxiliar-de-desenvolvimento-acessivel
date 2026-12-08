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
    public void ExecutaNoGradleSemDaemonEComPreparacaoDoBootRun()
    {
        var montado = ComandosDaAplicacao.Montar(FerramentaDeBuild.Gradle, null, ModoDeExecucao.Normal, 5005);

        Assert.True(montado.Sucesso);
        Assert.Equal("gradlew.bat --init-script <temporário> --console=plain --no-daemon --no-configuration-cache bootRun", montado.Valor!.Texto);
        Assert.Equal(PreparacaoDoGradle.ExecucaoDaAplicacao, montado.Valor.Preparacao);
        Assert.Equal("execução da aplicação", montado.Valor.Descricao);
    }

    [Fact]
    public void DepuraNoGradleComPerfilEPortaDoCadastro()
    {
        var montado = ComandosDaAplicacao.Montar(FerramentaDeBuild.Gradle, "dev.local", ModoDeExecucao.Depuracao, 5006);

        Assert.Equal(
            "gradlew.bat --init-script <temporário> --console=plain --no-daemon --no-configuration-cache bootRun -PfaddaPerfilDoSpring=dev.local -PfaddaPortaDeDepuracao=5006",
            montado.Valor!.Texto);
        Assert.Equal("depuração da aplicação", montado.Valor.Descricao);
    }

    [Fact]
    public void ExecutaNoMavenSemPreparacaoDoGradle()
    {
        Assert.Equal(PreparacaoDoGradle.Nenhuma, ComandosDaAplicacao.Montar(FerramentaDeBuild.Maven, null, ModoDeExecucao.Normal, 5005).Valor!.Preparacao);
    }

    [Theory]
    [InlineData("local&calc")]
    [InlineData("a b")]
    public void RecusaPerfilComCaracteresNaoAceitos(string perfil)
    {
        Assert.False(ComandosDaAplicacao.Montar(FerramentaDeBuild.Maven, perfil, ModoDeExecucao.Normal, 5005).Sucesso);
        Assert.False(ComandosDaAplicacao.Montar(FerramentaDeBuild.Gradle, perfil, ModoDeExecucao.Normal, 5005).Sucesso);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(70000)]
    public void RecusaPortaDeDepuracaoInvalida(int porta)
    {
        Assert.False(ComandosDaAplicacao.Montar(FerramentaDeBuild.Maven, null, ModoDeExecucao.Depuracao, porta).Sucesso);
        Assert.False(ComandosDaAplicacao.Montar(FerramentaDeBuild.Gradle, null, ModoDeExecucao.Depuracao, porta).Sucesso);
    }
}
