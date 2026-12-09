using System.Collections.Concurrent;
using System.Diagnostics;
using AuxiliarDesenvolvimento.Aplicacao.Aplicacoes;
using AuxiliarDesenvolvimento.Aplicacao.Builds;
using AuxiliarDesenvolvimento.Aplicacao.Execucoes;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.Infraestrutura.Processos;

namespace AuxiliarDesenvolvimento.Infraestrutura.Tests.Processos;

public sealed class ProcessosTests : IDisposable
{
    private readonly PastaTemporaria pasta = new();
    private readonly ExecutorDeProcessos executor = new();
    private readonly SaidaColetada saida = new();

    public void Dispose() => pasta.Dispose();

    private static Repositorio CriarRepositorio(string raiz) =>
        new(Guid.NewGuid(), "servico", raiz, null, ConfiguracaoDeDebug.Padrao);

    [Fact]
    public async Task CapturaAsDuasSaidasComAcentosECodigoDeSaida()
    {
        var resultado = await executor.ExecutarLinhaDeComandoAsync(
            "cmd.exe",
            "/d /s /c \"echo sincronização & echo falhou 1>&2 & exit /b 3\"",
            pasta.Caminho,
            saida,
            CancellationToken.None);

        Assert.Equal(ResultadoDoProcesso.Encerrado(3), resultado);
        Assert.Contains(saida.Linhas, linha => !linha.DaSaidaDeErro && linha.Texto.Trim() == "sincronização");
        Assert.Contains(saida.Linhas, linha => linha.DaSaidaDeErro && linha.Texto.Trim() == "falhou");
    }

    [Fact]
    public async Task InformaFalhaAoIniciar()
    {
        var resultado = await executor.ExecutarAsync("programa-que-nao-existe-123.exe", [], pasta.Caminho, saida, CancellationToken.None);

        Assert.Equal(TerminoDoProcesso.FalhaAoIniciar, resultado.Termino);
        Assert.Contains("programa-que-nao-existe-123.exe", resultado.MotivoDaFalhaAoIniciar);
    }

    [Fact]
    public async Task CancelamentoPrevioNaoTentaIniciarProcesso()
    {
        var resultado = await executor.ExecutarAsync(
            "programa-que-nao-existe-123.exe",
            [],
            pasta.Caminho,
            saida,
            new CancellationToken(canceled: true));

        Assert.Equal(TerminoDoProcesso.Cancelado, resultado.Termino);
        Assert.Empty(saida.Linhas);
    }

    [Fact]
    public async Task CancelaEncerrandoAArvoreDeProcessos()
    {
        using var cancelamento = new CancellationTokenSource(TimeSpan.FromSeconds(1));
        var cronometro = Stopwatch.StartNew();

        var resultado = await executor.ExecutarLinhaDeComandoAsync(
            "cmd.exe",
            "/d /s /c \"ping -n 30 127.0.0.1 > nul\"",
            pasta.Caminho,
            saida,
            cancelamento.Token);

        Assert.Equal(TerminoDoProcesso.Cancelado, resultado.Termino);
        Assert.True(cronometro.Elapsed < TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task BuildRodaOWrapperComEspacoNoCaminhoNaRaizDoRepositorio()
    {
        var raiz = pasta.Combinar("repo com espaço %TEMP%");
        Directory.CreateDirectory(raiz);
        await File.WriteAllTextAsync(Path.Combine(raiz, ComandosDeBuild.WrapperDoGradle), "@echo pasta %CD%\r\n@echo argumentos %*\r\n@exit /b 2\r\n");
        var comando = ComandosDeBuild.Montar(FerramentaDeBuild.Gradle, AcaoDeBuild.TestarClasse, new ClasseDeTeste("br.empresa.CalculoTest", "app"));

        var resultado = await new BuildRunnerCmd(executor).ExecutarAsync(raiz, comando, saida, CancellationToken.None);

        Assert.Equal(ResultadoDoProcesso.Encerrado(2), resultado);
        Assert.Contains(new LinhaDeSaida($"pasta {raiz}", false), saida.Linhas);
        Assert.Contains(saida.Linhas, linha =>
            linha.Texto.StartsWith("argumentos --init-script ", StringComparison.Ordinal) &&
            linha.Texto.EndsWith("--console=plain -PauxiliarPastaDeTeste=app -PauxiliarClasseDeTeste=br.empresa.CalculoTest", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AplicacaoRecebeAsVariaveisDeAmbienteForaDaLinhaDeComando()
    {
        var raiz = pasta.Combinar("repo maven");
        Directory.CreateDirectory(raiz);
        await File.WriteAllTextAsync(Path.Combine(raiz, ComandosDeBuild.WrapperDoMaven), string.Join(Environment.NewLine, "@echo argumentos %*", "@echo pepper %CPF_HASH_PEPPER%", "@exit /b 0"));
        var comando = ComandosDaAplicacao.Montar(FerramentaDeBuild.Maven, null, ModoDeExecucao.Normal, 5005).Valor! with
        {
            Ambiente = new Dictionary<string, string> { ["CPF_HASH_PEPPER"] = "valor com espaço e acentuação" },
        };

        var resultado = await new BuildRunnerCmd(executor).ExecutarAsync(raiz, comando, saida, CancellationToken.None);

        Assert.Equal(ResultadoDoProcesso.Encerrado(0), resultado);
        Assert.Contains(new LinhaDeSaida("pepper valor com espaço e acentuação", false), saida.Linhas);
        Assert.DoesNotContain(saida.Linhas, linha => linha.Texto.StartsWith("argumentos", StringComparison.Ordinal) && linha.Texto.Contains("acentuação", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AplicacaoNoGradleRecebeVariaveisComCaracteresEspeciaisDoCmd()
    {
        const string valor = "a&b|c^d%TEMP%\"e=f";
        var raiz = pasta.Combinar("repo gradle com ambiente");
        Directory.CreateDirectory(raiz);
        await File.WriteAllTextAsync(Path.Combine(raiz, ComandosDeBuild.WrapperDoGradle), string.Join(Environment.NewLine, "@echo argumentos %*", "@set FADDA_SEGREDO", "@exit /b 0"));
        var comando = ComandosDaAplicacao.Montar(FerramentaDeBuild.Gradle, "local", ModoDeExecucao.Normal, 5005).Valor! with
        {
            Ambiente = new Dictionary<string, string> { ["FADDA_SEGREDO"] = valor },
        };

        var resultado = await new BuildRunnerCmd(executor).ExecutarAsync(raiz, comando, saida, CancellationToken.None);

        Assert.Equal(ResultadoDoProcesso.Encerrado(0), resultado);
        Assert.Contains(new LinhaDeSaida($"FADDA_SEGREDO={valor}", false), saida.Linhas);
        Assert.DoesNotContain(saida.Linhas, linha => linha.Texto.StartsWith("argumentos", StringComparison.Ordinal) && linha.Texto.Contains("a&b", StringComparison.Ordinal));
    }

    [Fact]
    public async Task BuildSemAmbienteNaoDefineVariaveisNoProcesso()
    {
        var raiz = pasta.Combinar("repo build sem ambiente");
        Directory.CreateDirectory(raiz);
        await File.WriteAllTextAsync(Path.Combine(raiz, ComandosDeBuild.WrapperDoMaven), string.Join(Environment.NewLine, "@echo segredo [%FADDA_SEGREDO_DO_BUILD%]", "@exit /b 0"));
        var comando = ComandosDeBuild.Montar(FerramentaDeBuild.Maven, AcaoDeBuild.Construir);

        var resultado = await new BuildRunnerCmd(executor).ExecutarAsync(raiz, comando, saida, CancellationToken.None);

        Assert.Equal(ResultadoDoProcesso.Encerrado(0), resultado);
        Assert.Contains(new LinhaDeSaida("segredo []", false), saida.Linhas);
    }

    [Fact]
    public async Task AplicacaoNoGradlePassaOScriptDoBootRunEORemoveAoTerminar()
    {
        var raiz = pasta.Combinar("repo gradle");
        Directory.CreateDirectory(raiz);
        await File.WriteAllTextAsync(Path.Combine(raiz, ComandosDeBuild.WrapperDoGradle), string.Join(Environment.NewLine, "@echo argumentos %*", "@type \"%~2\"", "@exit /b 0"));
        var comando = ComandosDaAplicacao.Montar(FerramentaDeBuild.Gradle, "local", ModoDeExecucao.Depuracao, 5006).Valor!;

        var resultado = await new BuildRunnerCmd(executor).ExecutarAsync(raiz, comando, saida, CancellationToken.None);

        Assert.Equal(ResultadoDoProcesso.Encerrado(0), resultado);
        var argumentos = Assert.Single(saida.Linhas, linha => linha.Texto.StartsWith("argumentos --init-script ", StringComparison.Ordinal)).Texto;
        Assert.EndsWith("--console=plain --no-daemon --no-configuration-cache bootRun -PfaddaPerfilDoSpring=local -PfaddaPortaDeDepuracao=5006", argumentos);
        Assert.Contains(saida.Linhas, linha => linha.Texto.Contains("tarefa.name != 'bootRun'", StringComparison.Ordinal));
        Assert.Contains(saida.Linhas, linha => linha.Texto.Contains("it.name == 'bootRun' && it instanceof JavaExec", StringComparison.Ordinal));
        Assert.Contains(saida.Linhas, linha => linha.Texto.Contains("tasks.withType(JavaExec)", StringComparison.Ordinal));
        Assert.Contains(saida.Linhas, linha => linha.Texto.Contains("!it.startsWith('--spring.profiles.active=')", StringComparison.Ordinal));
        Assert.Contains(saida.Linhas, linha => linha.Texto.Contains("!(it.startsWith('-agentlib:jdwp')", StringComparison.Ordinal));
        Assert.Contains(saida.Linhas, linha => linha.Texto.Contains("execucao.jvmArgumentProviders.clear()", StringComparison.Ordinal));
        Assert.Contains(saida.Linhas, linha => linha.Texto.Contains("gradle.taskGraph.whenReady", StringComparison.Ordinal));
        Assert.Contains(saida.Linhas, linha => linha.Texto.Contains("execucao.argumentProviders.clear()", StringComparison.Ordinal));
        Assert.Contains(saida.Linhas, linha => linha.Texto.Contains("suspend=y,address=127.0.0.1:' + porta", StringComparison.Ordinal));
        var script = argumentos["argumentos --init-script ".Length..argumentos.IndexOf(" --console=plain", StringComparison.Ordinal)].Trim('"');
        Assert.False(File.Exists(script));
    }

    [Fact]
    public async Task BuildTrataModuloComEspacoComoUmArgumento()
    {
        var raiz = pasta.Combinar("repo");
        Directory.CreateDirectory(raiz);
        await File.WriteAllTextAsync(Path.Combine(raiz, ComandosDeBuild.WrapperDoMaven),
            "@echo %~3\r\n@exit /b 0\r\n");
        var comando = ComandosDeBuild.Montar(FerramentaDeBuild.Maven, AcaoDeBuild.TestarClasse,
            new ClasseDeTeste("br.empresa.CalculoTest", "meu modulo"));

        var resultado = await new BuildRunnerCmd(executor).ExecutarAsync(raiz, comando, saida, CancellationToken.None);

        Assert.Equal(ResultadoDoProcesso.Encerrado(0), resultado);
        Assert.Contains(new LinhaDeSaida("./meu modulo", false), saida.Linhas);
    }

    [Fact]
    public async Task BuildPassaOMetodoDeTesteDoMaven()
    {
        var raiz = pasta.Combinar("repo");
        Directory.CreateDirectory(raiz);
        await File.WriteAllTextAsync(Path.Combine(raiz, ComandosDeBuild.WrapperDoMaven),
            "@echo argumentos %*\r\n@exit /b 0\r\n");
        var comando = ComandosDeBuild.Montar(FerramentaDeBuild.Maven, AcaoDeBuild.TestarClasse,
            new ClasseDeTeste("br.empresa.CalculoTest", "", "deve_somar"));

        var resultado = await new BuildRunnerCmd(executor).ExecutarAsync(raiz, comando, saida, CancellationToken.None);

        Assert.Equal(ResultadoDoProcesso.Encerrado(0), resultado);
        Assert.Contains(saida.Linhas, linha => linha.Texto.Contains(" -Dtest=br.empresa.CalculoTest#deve_somar ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task BuildRecusaArgumentoQueOInterpretadorAlteraria()
    {
        var comando = ComandosDeBuild.Montar(FerramentaDeBuild.Gradle, AcaoDeBuild.TestarClasse,
            new ClasseDeTeste("br.empresa.CalculoTest", "app%TEMP%"));

        var resultado = await new BuildRunnerCmd(executor).ExecutarAsync(pasta.Caminho, comando, saida, CancellationToken.None);

        Assert.Equal(TerminoDoProcesso.FalhaAoIniciar, resultado.Termino);
        Assert.Contains("argumentos incompatíveis", resultado.MotivoDaFalhaAoIniciar);
        Assert.Empty(saida.Linhas);
    }

    [Fact]
    public async Task SincronizacaoChamaOScriptDiretamenteComRepositorioEDestino()
    {
        var raiz = pasta.Combinar("repo");
        Directory.CreateDirectory(raiz);
        var script = pasta.Combinar("build-copilot-context.ps1");
        await File.WriteAllTextAsync(
            script,
            "param([string]$Repository, [string]$Output)\r\nWrite-Host \"repo=$Repository\"\r\nWrite-Host \"saida=$Output\"\r\nWrite-Host 'Published files: 1; source mirrors updated: 1; unchanged: 0'\r\n");
        var repositorio = CriarRepositorio(raiz);
        var destino = pasta.Combinar("servico-context-path");

        var resultado = await new ContextPathSynchronizerPowerShell(executor).SincronizarAsync(repositorio, script, destino, saida, CancellationToken.None);

        Assert.Equal(ResultadoDoProcesso.Encerrado(0), resultado);
        Assert.Contains(new LinhaDeSaida($"repo={raiz}", false), saida.Linhas);
        Assert.Contains(new LinhaDeSaida($"saida={destino}", false), saida.Linhas);
    }

    [Fact]
    public async Task SincronizacaoRepassaFalhaDoScript()
    {
        var raiz = pasta.Combinar("repo");
        Directory.CreateDirectory(raiz);
        var script = pasta.Combinar("falha.ps1");
        await File.WriteAllTextAsync(script, "$ErrorActionPreference = 'Stop'\r\nthrow 'Output belongs to another repository.'\r\n");

        var resultado = await new ContextPathSynchronizerPowerShell(executor).SincronizarAsync(CriarRepositorio(raiz), script, pasta.Combinar("ctx"), saida, CancellationToken.None);

        Assert.Equal(ResultadoDoProcesso.Encerrado(1), resultado);
        Assert.Contains(saida.Linhas, linha => linha.DaSaidaDeErro && linha.Texto.Contains("Output belongs to another repository."));
    }

    private sealed class SaidaColetada : IProgress<LinhaDeSaida>
    {
        private readonly ConcurrentQueue<LinhaDeSaida> linhas = new();

        public IReadOnlyList<LinhaDeSaida> Linhas => [.. linhas];

        public void Report(LinhaDeSaida value) => linhas.Enqueue(value);
    }
}
