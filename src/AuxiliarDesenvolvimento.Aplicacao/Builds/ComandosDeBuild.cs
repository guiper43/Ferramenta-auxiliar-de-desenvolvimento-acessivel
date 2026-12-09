namespace AuxiliarDesenvolvimento.Aplicacao.Builds;

public enum FerramentaDeBuild
{
    Maven,
    Gradle,
}

public enum PreparacaoDoGradle
{
    Nenhuma,
    SelecaoDeTeste,
    ExecucaoDaAplicacao,
}

public enum AcaoDeBuild
{
    LimparEConstruir,
    Construir,
    ConstruirComDetalhes,
    Testar,
    TestarComDetalhes,
    TestarClasse,
}

public sealed record ComandoDeBuild(
    string Wrapper,
    IReadOnlyList<string> Argumentos,
    string Descricao,
    PreparacaoDoGradle Preparacao = PreparacaoDoGradle.Nenhuma,
    IReadOnlyDictionary<string, string>? Ambiente = null)
{
    public string Texto
    {
        get
        {
            var preparacao = Preparacao == PreparacaoDoGradle.Nenhuma ? string.Empty : " --init-script <temporário>";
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

    public static IReadOnlyList<AcaoDeBuild> Acoes { get; } = Enum.GetValues<AcaoDeBuild>();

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
        if (acao == AcaoDeBuild.TestarClasse && classe is null)
        {
            throw new ArgumentException("O teste de uma classe exige a classe escolhida.", nameof(classe));
        }

        var argumentos = ferramenta == FerramentaDeBuild.Maven
            ? ArgumentosDoMaven(acao, classe)
            : ArgumentosDoGradle(acao, classe);
        return new ComandoDeBuild(
            Wrapper(ferramenta), argumentos, Descrever(ferramenta, acao, classe),
            ferramenta == FerramentaDeBuild.Gradle && acao == AcaoDeBuild.TestarClasse ? PreparacaoDoGradle.SelecaoDeTeste : PreparacaoDoGradle.Nenhuma);
    }

    public static string NomeDoComando(FerramentaDeBuild ferramenta, AcaoDeBuild acao) => (ferramenta, acao) switch
    {
        (FerramentaDeBuild.Maven, AcaoDeBuild.LimparEConstruir) => "clean install",
        (FerramentaDeBuild.Maven, AcaoDeBuild.Construir) => "install",
        (FerramentaDeBuild.Maven, AcaoDeBuild.ConstruirComDetalhes) => "install -e -X",
        (FerramentaDeBuild.Maven, AcaoDeBuild.TestarComDetalhes) => "test -e -DtrimStackTrace=false -Dsurefire.useFile=false",
        (_, AcaoDeBuild.LimparEConstruir) => "clean build",
        (_, AcaoDeBuild.Construir) => "build",
        (_, AcaoDeBuild.ConstruirComDetalhes) => "build --info --stacktrace",
        (_, AcaoDeBuild.TestarComDetalhes) => "test --info --stacktrace",
        (_, AcaoDeBuild.Testar) => "test",
        _ => "test de uma classe",
    };

    public static string Explicar(FerramentaDeBuild ferramenta, AcaoDeBuild acao) => (ferramenta, acao) switch
    {
        (FerramentaDeBuild.Maven, AcaoDeBuild.LimparEConstruir) => "Apaga o resultado do build anterior, compila, testa e instala o projeto no repositório Maven local.",
        (FerramentaDeBuild.Maven, AcaoDeBuild.Construir) => "Compila, testa e instala o projeto no repositório Maven local, sem apagar o build anterior.",
        (FerramentaDeBuild.Maven, AcaoDeBuild.ConstruirComDetalhes) => "Executa o install com log de depuração e a pilha completa dos erros.",
        (FerramentaDeBuild.Maven, AcaoDeBuild.TestarComDetalhes) => "Executa os testes mostrando no log a pilha completa das falhas.",
        (_, AcaoDeBuild.LimparEConstruir) => "Apaga o resultado do build anterior, compila e testa o projeto.",
        (_, AcaoDeBuild.Construir) => "Compila e testa o projeto, aproveitando o build anterior.",
        (_, AcaoDeBuild.ConstruirComDetalhes) => "Executa o build com log detalhado e a pilha completa dos erros.",
        (_, AcaoDeBuild.TestarComDetalhes) => "Executa os testes com log detalhado e a pilha completa dos erros.",
        (_, AcaoDeBuild.Testar) => "Compila e executa os testes.",
        _ => "Abre a lista de classes de teste e executa só a escolhida.",
    };

    public static string Descrever(FerramentaDeBuild ferramenta, AcaoDeBuild acao, ClasseDeTeste? classe = null) =>
        acao == AcaoDeBuild.TestarClasse
            ? classe?.Metodo is { } metodo ? $"test do método {metodo} da classe {classe.NomeSimples}" : $"test da classe {classe?.NomeSimples}"
            : NomeDoComando(ferramenta, acao);

    private static string[] ArgumentosDoMaven(AcaoDeBuild acao, ClasseDeTeste? classe) => acao switch
    {
        AcaoDeBuild.LimparEConstruir => ["-B", "clean", "install"],
        AcaoDeBuild.Construir => ["-B", "install"],
        AcaoDeBuild.ConstruirComDetalhes => ["-B", "-e", "-X", "install"],
        AcaoDeBuild.Testar => ["-B", "test"],
        AcaoDeBuild.TestarComDetalhes => ["-B", "-e", "-DtrimStackTrace=false", "-Dsurefire.useFile=false", "test"],
        _ => ArgumentosDeTesteDoMaven(classe!),
    };

    private static string[] ArgumentosDeTesteDoMaven(ClasseDeTeste classe)
    {
        string[] projeto = classe.Modulo.Length == 0 ? [] : ["-pl", $"./{classe.Modulo}"];
        return ["-B", .. projeto, $"-Dtest={classe.FiltroDoMaven}", "-Dsurefire.failIfNoSpecifiedTests=true", "test"];
    }

    private static string[] ArgumentosDoGradle(AcaoDeBuild acao, ClasseDeTeste? classe) => acao switch
    {
        AcaoDeBuild.LimparEConstruir => ["--console=plain", "clean", "build"],
        AcaoDeBuild.Construir => ["--console=plain", "build"],
        AcaoDeBuild.ConstruirComDetalhes => ["--console=plain", "--info", "--stacktrace", "build"],
        AcaoDeBuild.Testar => ["--console=plain", "test"],
        AcaoDeBuild.TestarComDetalhes => ["--console=plain", "--info", "--stacktrace", "test"],
        _ =>
        [
            "--console=plain",
            $"-PauxiliarPastaDeTeste={(classe!.Modulo.Length == 0 ? "." : classe.Modulo)}",
            $"-PauxiliarClasseDeTeste={classe.FiltroDoGradle}",
        ],
    };
}
