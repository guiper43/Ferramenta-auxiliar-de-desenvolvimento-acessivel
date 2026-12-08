using AuxiliarDesenvolvimento.Aplicacao.Execucoes;
using AuxiliarDesenvolvimento.Aplicacao.Tests.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Execucoes;

public sealed class LogDeBuildTests : IDisposable
{
    private readonly string pasta = Directory.CreateTempSubdirectory("log-de-build").FullName;
    private readonly CaminhosFisicosSimulados caminhosFisicos = new();

    public void Dispose() => Directory.Delete(pasta, recursive: true);

    private string RaizDoServico => Path.Combine(pasta, "servico");

    [Fact]
    public async Task SubstituiOUltimoLogNoRepositorio()
    {
        var raiz = Path.Combine(pasta, "servico");
        Directory.CreateDirectory(raiz);
        var execucao = new Execucao(Guid.NewGuid(), "servico", TipoDeExecucao.Build, "build de servico", "gradlew.bat build");
        execucao.Concluir(new ResumoDaExecucao(SituacaoDaExecucao.Concluida, "Sucesso: build de servico."));
        var conteudo = LogDeBuild.ConteudoNoRepositorio(execucao, raiz);

        await LogDeBuild.GravarNoRepositorioAsync(raiz, "build anterior", caminhosFisicos);
        var mensagem = await LogDeBuild.GravarNoRepositorioAsync(raiz, conteudo, caminhosFisicos);

        Assert.Equal($"Log gravado em {LogDeBuild.UltimoNoRepositorio}.", mensagem);
        Assert.Equal(conteudo, File.ReadAllText(Path.Combine(raiz, LogDeBuild.UltimoNoRepositorio)));
        Assert.Single(Directory.GetFiles(Path.Combine(raiz, "copilot-build-evidence")));
    }

    [Fact]
    public void LimitaOConteudoNoRepositorioMantendoOFinalDaSaida()
    {
        var execucao = new Execucao(Guid.NewGuid(), "servico", TipoDeExecucao.Build, "build de servico", "gradlew.bat build");
        for (var numero = 1; numero <= 100; numero++)
        {
            execucao.Report(new LinhaDeSaida($"linha {numero:000} " + new string('x', 90), false));
        }

        execucao.Report(new LinhaDeSaida("BUILD FAILED", true));
        execucao.Concluir(new ResumoDaExecucao(SituacaoDaExecucao.Falhou, "Falha: build de servico."));
        var completo = LogDeBuild.ConteudoNoRepositorio(execucao, RaizDoServico);

        var limitado = LogDeBuild.ConteudoNoRepositorio(execucao, RaizDoServico, 4096);

        Assert.Equal(completo, LogDeBuild.ConteudoNoRepositorio(execucao, RaizDoServico, System.Text.Encoding.UTF8.GetByteCount(completo)));
        Assert.True(System.Text.Encoding.UTF8.GetByteCount(limitado) <= 4096);
        Assert.Contains("Resultado: Falha: build de servico.", limitado);
        Assert.Contains("linha(s) inicial(is) omitida(s)", limitado);
        Assert.DoesNotContain("linha 001", limitado);
        Assert.Contains("linha 100", limitado);
        Assert.EndsWith($"[erro] BUILD FAILED{Environment.NewLine}", limitado);
        Assert.Contains("linha 001", completo);
    }

    [Fact]
    public void MantemInteiraAUltimaLinhaQueCabeComOAviso()
    {
        var execucao = new Execucao(Guid.NewGuid(), "servico", TipoDeExecucao.Build, "build de servico", "gradlew.bat build");
        execucao.Report(new LinhaDeSaida(new string('a', 3000), false));
        execucao.Report(new LinhaDeSaida(new string('b', 3000) + "FIM", false));
        execucao.Concluir(new ResumoDaExecucao(SituacaoDaExecucao.Falhou, "Falha: build de servico."));

        var limitado = LogDeBuild.ConteudoNoRepositorio(execucao, RaizDoServico, 3600);

        Assert.True(System.Text.Encoding.UTF8.GetByteCount(limitado) <= 3600);
        Assert.Contains("[1 linha(s) inicial(is) omitida(s)", limitado);
        Assert.DoesNotContain("[início da linha omitido]", limitado);
        Assert.EndsWith(new string('b', 3000) + "FIM" + Environment.NewLine, limitado);
    }

    [Fact]
    public void GuardaOFinalDeUmaUltimaLinhaMaiorQueOLimite()
    {
        var execucao = new Execucao(Guid.NewGuid(), "servico", TipoDeExecucao.Build, "build de servico", "gradlew.bat build");
        execucao.Report(new LinhaDeSaida("inicio", false));
        execucao.Report(new LinhaDeSaida(new string('z', 20_000) + "FIM", true));
        execucao.Concluir(new ResumoDaExecucao(SituacaoDaExecucao.Falhou, "Falha: build de servico."));

        var limitado = LogDeBuild.ConteudoNoRepositorio(execucao, RaizDoServico, 4096);

        Assert.True(System.Text.Encoding.UTF8.GetByteCount(limitado) <= 4096);
        Assert.Contains("[1 linha(s) inicial(is) omitida(s)", limitado);
        Assert.Contains("[erro] [início da linha omitido] zzz", limitado);
        Assert.EndsWith($"FIM{Environment.NewLine}", limitado);
        Assert.True(limitado.Count(caractere => caractere == 'z') > 3500);
    }

    [Fact]
    public void EncurtaUmResultadoLongoSoNoConteudoDoRepositorio()
    {
        var execucao = new Execucao(Guid.NewGuid(), "servico", TipoDeExecucao.Build, "build de servico", "gradlew.bat build");
        var causa = new string('j', 50_000);
        execucao.Concluir(new ResumoDaExecucao(SituacaoDaExecucao.Falhou, causa));

        var limitado = LogDeBuild.ConteudoNoRepositorio(execucao, RaizDoServico, 16_384);

        Assert.True(System.Text.Encoding.UTF8.GetByteCount(limitado) <= 16_384);
        Assert.Contains("[resultado encurtado]", limitado);
        Assert.Contains(causa, LogDeBuild.ConteudoNoRepositorio(execucao, RaizDoServico));
    }

    [Fact]
    public async Task InformaAFalhaNoRepositorio()
    {
        var raiz = Path.Combine(pasta, "servico");
        Directory.CreateDirectory(raiz);
        File.WriteAllText(Path.Combine(raiz, "copilot-build-evidence"), string.Empty);

        var mensagem = await LogDeBuild.GravarNoRepositorioAsync(raiz, "log", caminhosFisicos);

        Assert.StartsWith($"Não foi possível gravar o log em {LogDeBuild.UltimoNoRepositorio}:", mensagem);
    }

    [Fact]
    public async Task RecusaOUltimoLogComCaminhoQueOScriptNaoLe()
    {
        var raiz = Path.Combine(pasta, new string('r', 250 - pasta.Length));

        var mensagem = await LogDeBuild.GravarNoRepositorioAsync(raiz, "log", caminhosFisicos);

        Assert.Contains("passa de 259 caracteres", mensagem);
        Assert.False(Directory.Exists(raiz));
    }

    [Fact]
    public async Task RecusaAPastaDeEvidenciasQueEhUmaJuncao()
    {
        var raiz = Path.Combine(pasta, "servico");
        var real = Path.Combine(raiz, "real");
        var juncao = Path.Combine(raiz, "copilot-build-evidence");
        Directory.CreateDirectory(real);
        using (var mklink = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{juncao}\" \"{real}\"") { CreateNoWindow = true, UseShellExecute = false })!)
        {
            mklink.WaitForExit();
        }

        try
        {
            var mensagem = await LogDeBuild.GravarNoRepositorioAsync(raiz, "log", caminhosFisicos);

            Assert.Contains("é uma junção ou um link", mensagem);
            Assert.Empty(Directory.GetFiles(real));
        }
        finally
        {
            Directory.Delete(juncao);
        }
    }

    [Fact]
    public void SoEncurtaOResultadoQuandoOLogNaoCabe()
    {
        var execucao = new Execucao(Guid.NewGuid(), "servico", TipoDeExecucao.Build, "build de servico", "gradlew.bat build");
        var causa = new string('j', 4100);
        execucao.Report(new LinhaDeSaida("BUILD FAILED", true));
        execucao.Concluir(new ResumoDaExecucao(SituacaoDaExecucao.Falhou, causa));

        var conteudo = LogDeBuild.ConteudoNoRepositorio(execucao, RaizDoServico);

        Assert.Contains($"Resultado: {causa}{Environment.NewLine}", conteudo);
        Assert.DoesNotContain("[resultado encurtado]", conteudo);
    }

    [Fact]
    public async Task RecusaOUltimoLogQuandoAPastaDeEvidenciasLevaParaForaDoRepositorio()
    {
        var raiz = Path.Combine(pasta, "servico");
        var fora = Path.Combine(pasta, "fora");
        Directory.CreateDirectory(Path.Combine(raiz, "copilot-build-evidence"));
        Directory.CreateDirectory(fora);
        caminhosFisicos.Apelidar(Path.Combine(raiz, "copilot-build-evidence"), fora);

        var mensagem = await LogDeBuild.GravarNoRepositorioAsync(raiz, "log", caminhosFisicos);

        Assert.Equal($"Não foi possível gravar o log em {LogDeBuild.UltimoNoRepositorio}: a pasta copilot-build-evidence não fica dentro do repositório.", mensagem);
        Assert.Empty(Directory.GetFiles(Path.Combine(raiz, "copilot-build-evidence")));
    }

    [Fact]
    public async Task RecusaOUltimoLogQuandoAPastaDeEvidenciasEAPropriaRaiz()
    {
        var raiz = Path.Combine(pasta, "servico");
        Directory.CreateDirectory(Path.Combine(raiz, "copilot-build-evidence"));
        caminhosFisicos.Apelidar(Path.Combine(raiz, "copilot-build-evidence"), raiz);

        var mensagem = await LogDeBuild.GravarNoRepositorioAsync(raiz, "log", caminhosFisicos);

        Assert.EndsWith("a pasta copilot-build-evidence não fica dentro do repositório.", mensagem);
        Assert.Empty(Directory.GetFiles(raiz));
    }
}
