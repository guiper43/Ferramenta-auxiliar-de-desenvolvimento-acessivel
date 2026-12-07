using AuxiliarDesenvolvimento.Aplicacao.Aplicacoes;
using AuxiliarDesenvolvimento.Aplicacao.Execucoes;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Aplicacoes;

public sealed class SaidaDaAplicacaoTests
{
    [Theory]
    [InlineData("2026-12-07T10:00:00.000-03:00  INFO 1 --- [api] [main] b.c.ApiApplication : The following 1 profile is active: \"local\"", "local", false)]
    [InlineData("INFO --- [main] b.c.ApiApplication : The following 2 profiles are active: \"local\", \"dev\"", "local,dev", false)]
    [InlineData("INFO 1 --- [main] b.c.ApiApplication : The following profiles are active: hml,qa", "hml,qa", false)]
    [InlineData("INFO 1 --- [main] b.c.ApiApplication : No active profile set, falling back to 1 default profile: \"default\"", "default", true)]
    [InlineData("INFO 1 --- [main] b.c.ApiApplication : No active profile set, falling back to default profiles: default", "default", true)]
    public void LeOsPerfisAtivos(string linha, string perfis, bool porPadrao)
    {
        var ativos = Assert.IsType<PerfisAtivos>(SaidaDaAplicacao.Ler(linha));

        Assert.Equal(perfis.Split(','), ativos.Perfis);
        Assert.Equal(porPadrao, ativos.PorPadrao);
    }

    [Fact]
    public void DescreveOsPerfis()
    {
        Assert.Equal("Perfil ativo: local.", SaidaDaAplicacao.DescreverPerfis(new PerfisAtivos(["local"], false)));
        Assert.Equal("Perfis ativos: local, dev.", SaidaDaAplicacao.DescreverPerfis(new PerfisAtivos(["local", "dev"], false)));
        Assert.Equal("Nenhum perfil ativo; a aplicação usa o perfil default.", SaidaDaAplicacao.DescreverPerfis(new PerfisAtivos(["default"], true)));
    }

    [Theory]
    [InlineData("Listening for transport dt_socket at address: 5005", 5005)]
    [InlineData("Listening for transport dt_socket at address: 127.0.0.1:5006", 5006)]
    public void ReconheceOAgenteDeDepuracaoAguardando(string linha, int porta)
    {
        Assert.Equal(new DepuradorAguardando(porta), SaidaDaAplicacao.Ler(linha));
    }

    [Theory]
    [InlineData("INFO o.s.b.w.e.tomcat.TomcatWebServer : Tomcat started on port 8080 (http) with context path '/'", 8080)]
    [InlineData("INFO o.s.b.w.e.tomcat.TomcatWebServer : Tomcat started on port(s): 8081 (http) with context path ''", 8081)]
    [InlineData("INFO o.s.b.web.embedded.netty.NettyWebServer : Netty started on port 9090 (http)", 9090)]
    public void ReconheceAPortaHttp(string linha, int porta)
    {
        Assert.Equal(new PortaHttpAberta(porta), SaidaDaAplicacao.Ler(linha));
    }

    [Fact]
    public void ReconheceAAplicacaoIniciadaEDescreveTempoEPorta()
    {
        var iniciada = Assert.IsType<AplicacaoIniciada>(SaidaDaAplicacao.Ler("INFO b.c.ApiApplication : Started ApiApplication in 4.2 seconds (process running for 4.9)"));

        Assert.Equal("ApiApplication", iniciada.Classe);
        Assert.Equal("Aplicação iniciada em 4,2 segundos, na porta 8080.", SaidaDaAplicacao.DescreverInicio(iniciada, 8080));
        Assert.Equal("Aplicação iniciada em 4,2 segundos.", SaidaDaAplicacao.DescreverInicio(iniciada, null));
    }

    [Fact]
    public void IgnoraLinhasComuns()
    {
        Assert.Null(SaidaDaAplicacao.Ler("[INFO] --- spring-boot:3.5.0:run (default-cli) @ api ---"));
    }

    [Fact]
    public void ResumeParadaPeloUsuarioEEncerramentoNormal()
    {
        Assert.Equal(new ResumoDaExecucao(SituacaoDaExecucao.Cancelada, "A aplicação api foi parada."), Interpretar(ResultadoDoProcesso.Cancelado()));
        Assert.Equal(new ResumoDaExecucao(SituacaoDaExecucao.Concluida, "A aplicação api foi encerrada."), Interpretar(ResultadoDoProcesso.Encerrado(0)));
    }

    [Fact]
    public void ResumeAFalhaDescritaPeloSpring()
    {
        var resumo = Interpretar(
            ResultadoDoProcesso.Encerrado(1),
            "***************************",
            "APPLICATION FAILED TO START",
            "***************************",
            "",
            "Description:",
            "",
            "Web server failed to start. Port 8080 was already in use.",
            "",
            "Action:",
            "",
            "Identify and stop the process that's listening on port 8080.");

        Assert.Equal(SituacaoDaExecucao.Falhou, resumo.Situacao);
        Assert.Equal("A aplicação api não iniciou: Web server failed to start. Port 8080 was already in use.", resumo.MensagemFinal);
    }

    [Fact]
    public void ResumeACausaMaisInternaQuandoOSpringNaoDescreveAFalha()
    {
        var resumo = Interpretar(
            ResultadoDoProcesso.Encerrado(1),
            "2026-12-07T19:29:45.973-03:00 ERROR 44936 --- [api] [main] o.s.boot.SpringApplication : Application run failed",
            "",
            "org.springframework.context.ApplicationContextException: Unable to start web server",
            "	at org.springframework.boot.SpringApplication.run(SpringApplication.java:318)",
            "Caused by: org.springframework.boot.web.server.WebServerException: Unable to start embedded Tomcat",
            "Caused by: java.lang.IllegalStateException: A propriedade security.cpf.pepper deve ser configurada",
            "	... 25 common frames omitted",
            "[ERROR] Failed to execute goal org.springframework.boot:spring-boot-maven-plugin:3.5.10:run (default-cli) on project api: Process terminated with exit code: 1 -> [Help 1]");

        Assert.Equal(SituacaoDaExecucao.Falhou, resumo.Situacao);
        Assert.Equal("A aplicação api não iniciou: IllegalStateException: A propriedade security.cpf.pepper deve ser configurada", resumo.MensagemFinal);
    }

    [Fact]
    public void ResumeAExcecaoDoSpringQuandoNaoHaCausaInterna()
    {
        var resumo = Interpretar(
            ResultadoDoProcesso.Encerrado(1),
            "ERROR o.s.boot.SpringApplication : Application run failed",
            "java.lang.IllegalArgumentException: Valor inválido",
            "	at api.Main.main(Main.java:9)");

        Assert.Equal("A aplicação api não iniciou: IllegalArgumentException: Valor inválido", resumo.MensagemFinal);
    }

    [Fact]
    public void IgnoraCausasForaDoRastroOuDeExcecoesSuprimidas()
    {
        var resumo = Interpretar(
            ResultadoDoProcesso.Encerrado(1),
            "ERROR o.s.boot.SpringApplication : Application run failed",
            "java.lang.IllegalStateException: Falha principal",
            "	Suppressed: java.lang.RuntimeException: Suprimida",
            "		Caused by: java.io.IOException: Interna da suprimida",
            "	at api.Main.main(Main.java:9)",
            "[INFO] fim",
            "Caused by: java.lang.Exception: Outro trecho do log");

        Assert.Equal("A aplicação api não iniciou: IllegalStateException: Falha principal", resumo.MensagemFinal);
    }

    [Theory]
    [InlineData("java.lang.Exception: Configuração inválida", "Exception: Configuração inválida")]
    [InlineData("java.lang.Error", "Error")]
    public void AceitaExcecoesSemPrefixoNoNomeDaClasse(string excecao, string esperado)
    {
        var resumo = Interpretar(ResultadoDoProcesso.Encerrado(1), "ERROR o.s.boot.SpringApplication : Application run failed", excecao);

        Assert.Equal($"A aplicação api não iniciou: {esperado}", resumo.MensagemFinal);
    }

    [Fact]
    public void NaoTrataLinhaComumComoExcecaoDoSpring()
    {
        var resumo = Interpretar(
            ResultadoDoProcesso.Encerrado(1),
            "INFO SpringApplication : Application run failed",
            "server.port: 8080");

        Assert.DoesNotContain("não iniciou", resumo.MensagemFinal);
    }

    [Fact]
    public void ResumeAPortaDeDepuracaoOcupada()
    {
        var resumo = Interpretar(ResultadoDoProcesso.Encerrado(1), "ERROR: transport error 202: bind failed: Address already in use");

        Assert.Equal("A aplicação api não iniciou: a porta de depuração 5005 já está em uso. Pare o outro processo ou troque a porta na aba Debug.", resumo.MensagemFinal);
    }

    [Fact]
    public void UsaOResumoDoMavenParaFalhaDeCompilacao()
    {
        var resumo = Interpretar(ResultadoDoProcesso.Encerrado(1), "[ERROR] COMPILATION ERROR :", "[ERROR] /src/Api.java:[10,5] cannot find symbol", "[INFO] BUILD FAILURE");

        Assert.Equal(SituacaoDaExecucao.Falhou, resumo.Situacao);
        Assert.StartsWith("Falha: execução da aplicação de api, código 1.", resumo.MensagemFinal);
    }

    private static ResumoDaExecucao Interpretar(ResultadoDoProcesso resultado, params string[] linhas) =>
        SaidaDaAplicacao.Interpretar("api", "execução da aplicação", resultado, [.. linhas.Select(linha => new LinhaDeSaida(linha, false))], 5005);
}
