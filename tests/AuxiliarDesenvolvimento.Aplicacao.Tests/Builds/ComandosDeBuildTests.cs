using AuxiliarDesenvolvimento.Aplicacao.Builds;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Builds;

public class ComandosDeBuildTests
{
    private static readonly ClasseDeTeste ClasseNaRaiz = new("br.empresa.CalculoTest", "");
    private static readonly ClasseDeTeste ClasseEmModulo = new("br.empresa.CalculoTest", "servicos/calculo");

    [Theory]
    [InlineData(AcaoDeBuild.CleanInstall, "mvnw.cmd -B clean install")]
    [InlineData(AcaoDeBuild.Install, "mvnw.cmd -B install")]
    [InlineData(AcaoDeBuild.BuildDetalhado, "mvnw.cmd -B -e -X install")]
    [InlineData(AcaoDeBuild.Testes, "mvnw.cmd -B test")]
    [InlineData(AcaoDeBuild.TestesDetalhados, "mvnw.cmd -B -e -DtrimStackTrace=false -Dsurefire.useFile=false test")]
    public void MontaOsComandosDoMaven(AcaoDeBuild acao, string esperado)
    {
        Assert.Equal(esperado, ComandosDeBuild.Montar(FerramentaDeBuild.Maven, acao).Texto);
    }

    [Theory]
    [InlineData(AcaoDeBuild.CleanInstall, "gradlew.bat --console=plain clean build")]
    [InlineData(AcaoDeBuild.Install, "gradlew.bat --console=plain build")]
    [InlineData(AcaoDeBuild.BuildDetalhado, "gradlew.bat --console=plain --info --stacktrace build")]
    [InlineData(AcaoDeBuild.Testes, "gradlew.bat --console=plain test")]
    [InlineData(AcaoDeBuild.TestesDetalhados, "gradlew.bat --console=plain --info --stacktrace test")]
    public void MontaOsComandosEquivalentesDoGradle(AcaoDeBuild acao, string esperado)
    {
        Assert.Equal(esperado, ComandosDeBuild.Montar(FerramentaDeBuild.Gradle, acao).Texto);
    }

    [Fact]
    public void TestaUmaClasseNoMaven()
    {
        var comando = ComandosDeBuild.Montar(FerramentaDeBuild.Maven, AcaoDeBuild.TesteDeClasse, ClasseEmModulo);

        Assert.Equal("mvnw.cmd -B -pl ./servicos/calculo -Dtest=br.empresa.CalculoTest -Dsurefire.failIfNoSpecifiedTests=true test", comando.Texto);
        Assert.Equal("teste da classe CalculoTest", comando.Descricao);
    }

    [Fact]
    public void TestaUmaClasseNoGradlePelaPastaDoProjeto()
    {
        Assert.Equal(
            "gradlew.bat --init-script <temporário> --console=plain -PauxiliarPastaDeTeste=. -PauxiliarClasseDeTeste=br.empresa.CalculoTest",
            ComandosDeBuild.Montar(FerramentaDeBuild.Gradle, AcaoDeBuild.TesteDeClasse, ClasseNaRaiz).Texto);
        Assert.Equal(
            "gradlew.bat --init-script <temporário> --console=plain -PauxiliarPastaDeTeste=servicos/calculo -PauxiliarClasseDeTeste=br.empresa.CalculoTest",
            ComandosDeBuild.Montar(FerramentaDeBuild.Gradle, AcaoDeBuild.TesteDeClasse, ClasseEmModulo).Texto);
    }

    [Fact]
    public void TesteDeClasseExigeAClasse()
    {
        Assert.Throws<ArgumentException>(() => ComandosDeBuild.Montar(FerramentaDeBuild.Maven, AcaoDeBuild.TesteDeClasse));
    }

    [Fact]
    public void DetectaPeloWrapperPresenteNaRaiz()
    {
        var raiz = Directory.CreateTempSubdirectory().FullName;
        try
        {
            Assert.Null(ComandosDeBuild.Detectar(raiz));
            File.WriteAllText(Path.Combine(raiz, "gradlew.bat"), string.Empty);
            Assert.Equal(FerramentaDeBuild.Gradle, ComandosDeBuild.Detectar(raiz));
            File.WriteAllText(Path.Combine(raiz, "mvnw.cmd"), string.Empty);
            Assert.Equal(FerramentaDeBuild.Maven, ComandosDeBuild.Detectar(raiz));
        }
        finally
        {
            Directory.Delete(raiz, recursive: true);
        }
    }

    [Fact]
    public void ExtraiClassesDeTesteDosArquivosDoRepositorio()
    {
        var classes = ClasseDeTeste.Extrair(
        [
            "src/test/java/br/empresa/CalculoTest.java",
            "servicos/calculo/src/test/kotlin/br/empresa/RegraTests.kt",
            "src/test/java/br/empresa/ApiIT.java",
            "src/test/java/br/empresa/Fixtures.java",
            "src/test/java/br/empresa/Invalid NameTest.java",
            "src/main/java/br/empresa/Calculo.java",
            "src/test/resources/dados.json",
        ]);

        Assert.Equal(
        [
            new ClasseDeTeste("br.empresa.ApiIT", ""),
            new ClasseDeTeste("br.empresa.CalculoTest", ""),
            new ClasseDeTeste("br.empresa.RegraTests", "servicos/calculo"),
        ],
            classes);
        Assert.Equal("br.empresa.RegraTests, módulo servicos/calculo", classes[2].Descricao);
    }
}
