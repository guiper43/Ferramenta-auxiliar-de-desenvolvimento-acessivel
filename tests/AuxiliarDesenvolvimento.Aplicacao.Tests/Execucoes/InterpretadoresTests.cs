using AuxiliarDesenvolvimento.Aplicacao.Execucoes;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Execucoes;

public class InterpretadoresTests
{
    private static List<LinhaDeSaida> Saida(params string[] linhas) => [.. linhas.Select(linha => new LinhaDeSaida(linha, false))];

    [Fact]
    public void BuildComCodigoZeroEhSucesso()
    {
        var resumo = InterpretadorDeBuild.Interpretar("clean install de servico", ResultadoDoProcesso.Encerrado(0), Saida("BUILD SUCCESS"));

        Assert.Equal(SituacaoDaExecucao.Concluida, resumo.Situacao);
        Assert.Equal("Sucesso: clean install de servico.", resumo.MensagemFinal);
    }

    [Fact]
    public void LocalizaPrimeiroErroDoMavenIgnorandoRuido()
    {
        var linhas = Saida(
            "[INFO] Compiling 3 source files",
            "[ERROR] COMPILATION ERROR : ",
            "[ERROR] /repo/src/main/java/Calc.java:[12,5] cannot find symbol",
            "[ERROR] -> [Help 1]");

        var resumo = InterpretadorDeBuild.Interpretar("clean install de servico", ResultadoDoProcesso.Encerrado(1), linhas);

        Assert.Equal(SituacaoDaExecucao.Falhou, resumo.Situacao);
        Assert.Equal(2, resumo.LinhaDaCausa);
        Assert.Contains("código 1", resumo.MensagemFinal);
        Assert.Contains("COMPILATION ERROR", resumo.MensagemFinal);
    }

    [Fact]
    public void LocalizaErroDoJavacAntesDoResumoDoGradle()
    {
        var linhas = Saida(
            "> Task :compileJava",
            @"C:\repo\src\main\java\Calc.java:12: error: cannot find symbol",
            "FAILURE: Build failed with an exception.",
            "* What went wrong:",
            "Execution failed for task ':compileJava'.");

        var resumo = InterpretadorDeBuild.Interpretar("clean install de servico", ResultadoDoProcesso.Encerrado(1), linhas);

        Assert.Equal(2, resumo.LinhaDaCausa);
        Assert.Contains("Calc.java:12: error", resumo.MensagemFinal);
    }

    [Fact]
    public void UsaLinhaSeguinteAoWhatWentWrongDoGradle()
    {
        var linhas = Saida("FAILURE: Build failed with an exception.", "", "* What went wrong:", "Could not resolve all dependencies.");

        var resumo = InterpretadorDeBuild.Interpretar("clean install de servico", ResultadoDoProcesso.Encerrado(1), linhas);

        Assert.Equal(4, resumo.LinhaDaCausa);
        Assert.EndsWith("Could not resolve all dependencies.", resumo.MensagemFinal);
    }

    [Fact]
    public void SemCausaIdentificavelUsaAUltimaMensagem()
    {
        var resumo = InterpretadorDeBuild.Interpretar("clean install de servico", ResultadoDoProcesso.Encerrado(3), Saida("iniciando", "algo deu errado", ""));

        Assert.Null(resumo.LinhaDaCausa);
        Assert.EndsWith("Última mensagem: algo deu errado", resumo.MensagemFinal);
    }

    [Fact]
    public void DistingueFalhaAoIniciarECancelamento()
    {
        var naoIniciado = InterpretadorDeBuild.Interpretar("clean install de servico", ResultadoDoProcesso.NaoIniciado("cmd.exe: não encontrado"), []);
        var cancelado = InterpretadorDeBuild.Interpretar("clean install de servico", ResultadoDoProcesso.Cancelado(), []);

        Assert.Equal(SituacaoDaExecucao.FalhaAoIniciar, naoIniciado.Situacao);
        Assert.Contains("Não foi possível iniciar", naoIniciado.MensagemFinal);
        Assert.Equal(SituacaoDaExecucao.Cancelada, cancelado.Situacao);
        Assert.Equal("Cancelado: clean install de servico.", cancelado.MensagemFinal);
    }

    [Fact]
    public void ResumeSincronizacaoComPendenciasEIgnorados()
    {
        var linhas = Saida(
            "Snapshot: abc; Git records added/repaired: 200; pending: 35",
            @"Copilot context generated: C:\ctx\servico-ContextPath\published",
            "Configured maximum file size: 20971520 bytes",
            "Published files: 14; source mirrors updated: 3; unchanged: 11",
            "Sensitive exclusions: 0; other skipped: 2; behavior signals: 0");

        var resumo = InterpretadorDeSincronizacao.Interpretar("servico", ResultadoDoProcesso.Encerrado(0), linhas);

        Assert.Equal(SituacaoDaExecucao.Concluida, resumo.Situacao);
        Assert.Equal(
            "Sincronização de servico concluída: 14 arquivos publicados, 3 atualizados. Ainda há 35 commits do histórico pendentes. Sincronize novamente. 2 arquivo(s) ignorado(s). Veja o 08_SECURITY_REPORT.txt.",
            resumo.MensagemFinal);
    }

    [Fact]
    public void ResumeSincronizacaoSemPendencias()
    {
        var linhas = Saida(
            "Snapshot: abc; Git records added/repaired: 0; pending: 0",
            "Published files: 14; source mirrors updated: 0; unchanged: 14",
            "Sensitive exclusions: 0; other skipped: 0; behavior signals: 0");

        var resumo = InterpretadorDeSincronizacao.Interpretar("servico", ResultadoDoProcesso.Encerrado(0), linhas);

        Assert.Equal("Sincronização de servico concluída: 14 arquivos publicados, 0 atualizados.", resumo.MensagemFinal);
    }

    [Fact]
    public void FalhaDaSincronizacaoUsaPrimeiraLinhaDaSaidaDeErro()
    {
        List<LinhaDeSaida> linhas =
        [
            new("AVISO: State could not be read.", false),
            new("Run against the Git repository root, not a subdirectory.", true),
            new(@"No C:\script.ps1:305 caractere:99", true),
        ];

        var resumo = InterpretadorDeSincronizacao.Interpretar("servico", ResultadoDoProcesso.Encerrado(1), linhas);

        Assert.Equal(SituacaoDaExecucao.Falhou, resumo.Situacao);
        Assert.Equal(2, resumo.LinhaDaCausa);
        Assert.EndsWith("Run against the Git repository root, not a subdirectory.", resumo.MensagemFinal);
    }
}
