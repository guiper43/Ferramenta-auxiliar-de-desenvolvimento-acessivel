namespace AuxiliarDesenvolvimento.Aplicacao.Builds;

public enum FerramentaDeBuild
{
    Maven,
    Gradle,
}

public enum AcaoDeBuild
{
    CleanInstall,
    Install,
    BuildDetalhado,
    Testes,
    TestesDetalhados,
    TesteDeClasse,
}

public sealed record ComandoDeBuild(
    string Wrapper,
    IReadOnlyList<string> Argumentos,
    string Descricao,
    bool SelecionaProjetoGradle = false)
{
    public string Texto
    {
        get
        {
            var preparacao = SelecionaProjetoGradle ? " --init-script <temporário>" : string.Empty;
            var argumentos = string.Join(' ', Argumentos.Select(argumento =>
                argumento.Contains(' ') ? $"\"{argumento}\"" : argumento));
            return $"{Wrapper}{preparacao} {argumentos}";
        }
    }
}

public static class ComandosDeBuild
{
    public const string WrapperDoMaven = "mvnw.cmd";
    public const string WrapperDoGradle = "gradlew.bat";

    public static string Wrapper(FerramentaDeBuild ferramenta) =>
        ferramenta == FerramentaDeBuild.Maven ? WrapperDoMaven : WrapperDoGradle;

    public static FerramentaDeBuild? Detectar(string raiz)
    {
        if (File.Exists(Path.Combine(raiz, WrapperDoMaven)))
        {
            return FerramentaDeBuild.Maven;
        }

        return File.Exists(Path.Combine(raiz, WrapperDoGradle)) ? FerramentaDeBuild.Gradle : null;
    }

    public static ComandoDeBuild Montar(FerramentaDeBuild ferramenta, AcaoDeBuild acao, ClasseDeTeste? classe = null)
    {
        if (acao == AcaoDeBuild.TesteDeClasse && classe is null)
        {
            throw new ArgumentException("O teste de uma classe exige a classe escolhida.", nameof(classe));
        }

        var argumentos = ferramenta == FerramentaDeBuild.Maven
            ? ArgumentosDoMaven(acao, classe)
            : ArgumentosDoGradle(acao, classe);
        return new ComandoDeBuild(
            Wrapper(ferramenta), argumentos, Descrever(acao, classe),
            ferramenta == FerramentaDeBuild.Gradle && acao == AcaoDeBuild.TesteDeClasse);
    }

    public static string Descrever(AcaoDeBuild acao, ClasseDeTeste? classe = null) => acao switch
    {
        AcaoDeBuild.CleanInstall => "clean install",
        AcaoDeBuild.Install => "install",
        AcaoDeBuild.BuildDetalhado => "build detalhado",
        AcaoDeBuild.Testes => "testes",
        AcaoDeBuild.TestesDetalhados => "testes detalhados",
        _ => $"teste da classe {classe?.NomeSimples}",
    };

    private static string[] ArgumentosDoMaven(AcaoDeBuild acao, ClasseDeTeste? classe) => acao switch
    {
        AcaoDeBuild.CleanInstall => ["-B", "clean", "install"],
        AcaoDeBuild.Install => ["-B", "install"],
        AcaoDeBuild.BuildDetalhado => ["-B", "-e", "-X", "install"],
        AcaoDeBuild.Testes => ["-B", "test"],
        AcaoDeBuild.TestesDetalhados => ["-B", "-e", "-DtrimStackTrace=false", "-Dsurefire.useFile=false", "test"],
        _ => ArgumentosDeTesteDoMaven(classe!),
    };

    private static string[] ArgumentosDeTesteDoMaven(ClasseDeTeste classe)
    {
        string[] projeto = classe.Modulo.Length == 0 ? [] : ["-pl", $"./{classe.Modulo}"];
        return ["-B", .. projeto, $"-Dtest={classe.NomeQualificado}", "-Dsurefire.failIfNoSpecifiedTests=true", "test"];
    }

    private static string[] ArgumentosDoGradle(AcaoDeBuild acao, ClasseDeTeste? classe) => acao switch
    {
        AcaoDeBuild.CleanInstall => ["--console=plain", "clean", "build"],
        AcaoDeBuild.Install => ["--console=plain", "build"],
        AcaoDeBuild.BuildDetalhado => ["--console=plain", "--info", "--stacktrace", "build"],
        AcaoDeBuild.Testes => ["--console=plain", "test"],
        AcaoDeBuild.TestesDetalhados => ["--console=plain", "--info", "--stacktrace", "test"],
        _ =>
        [
            "--console=plain",
            $"-PauxiliarPastaDeTeste={(classe!.Modulo.Length == 0 ? "." : classe.Modulo)}",
            $"-PauxiliarClasseDeTeste={classe.NomeQualificado}",
        ],
    };
}
