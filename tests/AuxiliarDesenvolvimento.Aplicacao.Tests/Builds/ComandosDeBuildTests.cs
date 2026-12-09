using AuxiliarDesenvolvimento.Aplicacao.Builds;
using AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Builds;

public class ComandosDeBuildTests
{
    private static readonly ClasseDeTeste ClasseNaRaiz = new("br.empresa.CalculoTest", "");
    private static readonly ClasseDeTeste ClasseEmModulo = new("br.empresa.CalculoTest", "servicos/calculo");

    [Theory]
    [InlineData(AcaoDeBuild.LimparEConstruir, "mvnw.cmd -B clean install")]
    [InlineData(AcaoDeBuild.Construir, "mvnw.cmd -B install")]
    [InlineData(AcaoDeBuild.ConstruirComDetalhes, "mvnw.cmd -B -e -X install")]
    [InlineData(AcaoDeBuild.Testar, "mvnw.cmd -B test")]
    [InlineData(AcaoDeBuild.TestarComDetalhes, "mvnw.cmd -B -e -DtrimStackTrace=false -Dsurefire.useFile=false test")]
    public void MontaOsComandosDoMaven(AcaoDeBuild acao, string esperado)
    {
        Assert.Equal(esperado, ComandosDeBuild.Montar(FerramentaDeBuild.Maven, acao).Texto);
    }

    [Theory]
    [InlineData(AcaoDeBuild.LimparEConstruir, "gradlew.bat --console=plain clean build")]
    [InlineData(AcaoDeBuild.Construir, "gradlew.bat --console=plain build")]
    [InlineData(AcaoDeBuild.ConstruirComDetalhes, "gradlew.bat --console=plain --info --stacktrace build")]
    [InlineData(AcaoDeBuild.Testar, "gradlew.bat --console=plain test")]
    [InlineData(AcaoDeBuild.TestarComDetalhes, "gradlew.bat --console=plain --info --stacktrace test")]
    public void MontaOsComandosEquivalentesDoGradle(AcaoDeBuild acao, string esperado)
    {
        Assert.Equal(esperado, ComandosDeBuild.Montar(FerramentaDeBuild.Gradle, acao).Texto);
    }

    [Fact]
    public void TestaUmaClasseNoMaven()
    {
        var comando = ComandosDeBuild.Montar(FerramentaDeBuild.Maven, AcaoDeBuild.TestarClasse, ClasseEmModulo);

        Assert.Equal("mvnw.cmd -B -pl ./servicos/calculo -Dtest=br.empresa.CalculoTest -Dsurefire.failIfNoSpecifiedTests=true test", comando.Texto);
        Assert.Equal("test da classe CalculoTest", comando.Descricao);
    }

    [Theory]
    [InlineData(FerramentaDeBuild.Maven, AcaoDeBuild.LimparEConstruir, "clean install")]
    [InlineData(FerramentaDeBuild.Maven, AcaoDeBuild.Construir, "install")]
    [InlineData(FerramentaDeBuild.Maven, AcaoDeBuild.ConstruirComDetalhes, "install -e -X")]
    [InlineData(FerramentaDeBuild.Maven, AcaoDeBuild.TestarComDetalhes, "test -e -DtrimStackTrace=false -Dsurefire.useFile=false")]
    [InlineData(FerramentaDeBuild.Gradle, AcaoDeBuild.LimparEConstruir, "clean build")]
    [InlineData(FerramentaDeBuild.Gradle, AcaoDeBuild.Construir, "build")]
    [InlineData(FerramentaDeBuild.Gradle, AcaoDeBuild.ConstruirComDetalhes, "build --info --stacktrace")]
    [InlineData(FerramentaDeBuild.Gradle, AcaoDeBuild.Testar, "test")]
    [InlineData(FerramentaDeBuild.Gradle, AcaoDeBuild.TestarComDetalhes, "test --info --stacktrace")]
    public void NomeiaCadaAcaoPeloComandoDaFerramenta(FerramentaDeBuild ferramenta, AcaoDeBuild acao, string esperado)
    {
        Assert.Equal(esperado, ComandosDeBuild.NomeDoComando(ferramenta, acao));
    }

    [Theory]
    [InlineData(FerramentaDeBuild.Maven)]
    [InlineData(FerramentaDeBuild.Gradle)]
    public void ONomeDoComandoUsaSoArgumentosQueSeraoExecutados(FerramentaDeBuild ferramenta)
    {
        foreach (var acao in ComandosDeBuild.Acoes.Where(acao => acao != AcaoDeBuild.TestarClasse))
        {
            var argumentos = ComandosDeBuild.Montar(ferramenta, acao).Argumentos;
            var nome = ComandosDeBuild.NomeDoComando(ferramenta, acao).Split(' ');
            Assert.All(nome, parte => Assert.Contains(parte, argumentos));
            Assert.All(argumentos.Where(argumento => argumento is not ("-B" or "--console=plain")), argumento => Assert.Contains(argumento, nome));
        }
    }

    [Fact]
    public void NenhumaAcaoDoGradleUsaNomeDoMaven()
    {
        foreach (var acao in ComandosDeBuild.Acoes)
        {
            Assert.DoesNotContain("install", ComandosDeBuild.NomeDoComando(FerramentaDeBuild.Gradle, acao), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ExplicaCadaAcaoSemCitarOWrapper()
    {
        foreach (var ferramenta in Enum.GetValues<FerramentaDeBuild>())
        {
            foreach (var acao in ComandosDeBuild.Acoes)
            {
                var explicacao = ComandosDeBuild.Explicar(ferramenta, acao);
                Assert.DoesNotContain("mvnw", explicacao, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("gradlew", explicacao, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Fact]
    public void DescreveAExecucaoPeloNomeDoComando()
    {
        Assert.Equal("clean build", ComandosDeBuild.Montar(FerramentaDeBuild.Gradle, AcaoDeBuild.LimparEConstruir).Descricao);
    }

    [Fact]
    public void TestaUmaClasseNoGradlePelaPastaDoProjeto()
    {
        Assert.Equal(
            "gradlew.bat --init-script <temporário> --console=plain -PauxiliarPastaDeTeste=. -PauxiliarClasseDeTeste=br.empresa.CalculoTest",
            ComandosDeBuild.Montar(FerramentaDeBuild.Gradle, AcaoDeBuild.TestarClasse, ClasseNaRaiz).Texto);
        Assert.Equal(
            "gradlew.bat --init-script <temporário> --console=plain -PauxiliarPastaDeTeste=servicos/calculo -PauxiliarClasseDeTeste=br.empresa.CalculoTest",
            ComandosDeBuild.Montar(FerramentaDeBuild.Gradle, AcaoDeBuild.TestarClasse, ClasseEmModulo).Texto);
    }

    [Fact]
    public void TestaUmMetodoNoMavenENoGradle()
    {
        var metodo = ClasseEmModulo with { Metodo = "deveSomar" };

        var maven = ComandosDeBuild.Montar(FerramentaDeBuild.Maven, AcaoDeBuild.TestarClasse, metodo);
        Assert.Equal("mvnw.cmd -B -pl ./servicos/calculo -Dtest=br.empresa.CalculoTest#deveSomar -Dsurefire.failIfNoSpecifiedTests=true test", maven.Texto);
        Assert.Equal("test do método deveSomar da classe CalculoTest", maven.Descricao);
        Assert.Equal(
            "gradlew.bat --init-script <temporário> --console=plain -PauxiliarPastaDeTeste=servicos/calculo -PauxiliarClasseDeTeste=br.empresa.CalculoTest.deveSomar",
            ComandosDeBuild.Montar(FerramentaDeBuild.Gradle, AcaoDeBuild.TestarClasse, metodo).Texto);
    }

    [Theory]
    [InlineData(@"servicos\calculo\src\test\java\br\empresa\CalculoTest.java", "br.empresa.CalculoTest", "servicos/calculo")]
    [InlineData("src/test/java/br/empresa/CalculoTest.java", "br.empresa.CalculoTest", "")]
    public void ReconheceAClasseDeTesteDoArquivoAberto(string arquivo, string nome, string modulo)
    {
        Assert.Equal(new ClasseDeTeste(nome, modulo), ClasseDeTeste.DoArquivo(arquivo));
    }

    [Theory]
    [InlineData("src/main/java/br/empresa/Calculo.java")]
    [InlineData("src/test/java/br/empresa/Apoio.java")]
    public void IgnoraArquivoQueNaoEClasseDeTeste(string arquivo)
    {
        Assert.Null(ClasseDeTeste.DoArquivo(arquivo));
    }

    [Fact]
    public void EscolheOMetodoDaClasseNoCursor()
    {
        var classe = new ClasseDeTeste("br.empresa.CalculoTest", "");

        Assert.Equal("deveSomar", classe.NoMetodo(new DeclaracaoJava(1, "deveSomar(int a, int b)", "Método", "CalculoTest", 10, 5))?.Metodo);
        Assert.Null(classe.NoMetodo(null));
        Assert.Null(classe.NoMetodo(new DeclaracaoJava(1, "CalculoTest()", "Construtor", "CalculoTest", 8, 5)));
        Assert.Null(classe.NoMetodo(new DeclaracaoJava(1, "deveSomar()", "Método", "CalculoTest > Interna", 12, 5)));
        Assert.Null(classe.NoMetodo(new DeclaracaoJava(1, "deve…Somar()", "Método", "CalculoTest", 12, 5)));
    }

    [Fact]
    public void TesteDeClasseExigeAClasse()
    {
        Assert.Throws<ArgumentException>(() => ComandosDeBuild.Montar(FerramentaDeBuild.Maven, AcaoDeBuild.TestarClasse));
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
