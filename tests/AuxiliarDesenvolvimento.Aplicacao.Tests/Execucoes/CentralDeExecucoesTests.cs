using AuxiliarDesenvolvimento.Aplicacao.Aplicacoes;
using AuxiliarDesenvolvimento.Aplicacao.Builds;
using AuxiliarDesenvolvimento.Aplicacao.Execucoes;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.Aplicacao.Tests.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Execucoes;

public sealed class CentralDeExecucoesTests : IDisposable
{
    private readonly string raiz = Directory.CreateTempSubdirectory("servico").FullName;
    private readonly GitSimulado git = new();
    private readonly ProcessoControlado build = new();
    private readonly ProcessoControlado sincronizacao = new();
    private readonly CaminhosFisicosSimulados caminhosFisicos = new();
    private readonly string script = Path.Combine(Path.GetTempPath(), $"script-{Guid.NewGuid():N}.ps1");
    private readonly CentralDeExecucoes central;

    public CentralDeExecucoesTests()
    {
        File.WriteAllText(script, "Write-Host ok");
        File.WriteAllText(Path.Combine(raiz, ComandosDeBuild.WrapperDoGradle), string.Empty);
        const string fonteDoTeste = "app/src/test/java/br/empresa/CalculoTest.java";
        var caminhoDoTeste = Path.Combine(raiz, fonteDoTeste);
        Directory.CreateDirectory(Path.GetDirectoryName(caminhoDoTeste)!);
        File.WriteAllText(caminhoDoTeste, string.Empty);
        git.Adicionar(raiz, raiz, "https://github.com/empresa/servico.git", 40, fonteDoTeste, "app/src/test/java/br/empresa/RemovidoTest.java");
        central = CriarCentral(@"C:\ctx");
    }

    public void Dispose()
    {
        File.Delete(script);
        Directory.Delete(raiz, recursive: true);
    }

    private CentralDeExecucoes CriarCentral(string? pastaDoOneDrive) =>
        new(build, sincronizacao, git, new PublicacaoDoContextPath(pastaDoOneDrive), caminhosFisicos);

    private Repositorio Repositorio(FerramentaDeBuild? ferramenta = null) =>
        new(Guid.NewGuid(), "servico", raiz, ferramenta, ConfiguracaoDeDebug.Padrao);

    [Fact]
    public async Task ExecutaAAplicacaoComOPerfilDoCadastroAtePararSemGravarLogDeBuild()
    {
        File.WriteAllText(Path.Combine(raiz, ComandosDeBuild.WrapperDoMaven), string.Empty);
        var repositorio = Repositorio() with { PerfilDoSpring = "local" };
        var tarefa = central.ExecutarAplicacaoAsync(repositorio, FerramentaDeBuild.Maven, ModoDeExecucao.Normal);
        build.Escrever("Started ApiApplication in 3.1 seconds");

        var recusada = await central.ExecutarAplicacaoAsync(repositorio, FerramentaDeBuild.Maven, ModoDeExecucao.Depuracao);
        var emAndamento = central.EmAndamento(repositorio.Id);
        var parada = central.Cancelar(repositorio.Id, TipoDeExecucao.Aplicacao);
        var resultado = await tarefa;

        Assert.Equal("mvnw.cmd spring-boot:run -Dspring-boot.run.profiles=local", build.UltimoComando!.Texto);
        Assert.False(recusada.Sucesso);
        Assert.Equal("A aplicação servico já está em execução: execução da aplicação de servico. Use Ctrl+F2 para parar.", recusada.Mensagem);
        Assert.Equal(["execução da aplicação de servico"], emAndamento);
        Assert.True(parada.Sucesso);
        Assert.Equal("A aplicação servico foi parada.", resultado.Mensagem);
        Assert.Equal(SituacaoDaExecucao.Cancelada, central.Obter(repositorio.Id, TipoDeExecucao.Aplicacao)!.Resumo.Situacao);
        Assert.False(File.Exists(Path.Combine(raiz, LogDeBuild.UltimoNoRepositorio)));
    }

    [Fact]
    public async Task AplicacaoSemWrapperDoMavenFalhaAoIniciar()
    {
        var resultado = await central.ExecutarAplicacaoAsync(Repositorio(), FerramentaDeBuild.Maven, ModoDeExecucao.Normal);

        Assert.False(resultado.Sucesso);
        Assert.Equal(0, build.Chamadas);
        Assert.Contains("mvnw.cmd não foi encontrado", resultado.Mensagem);
    }

    [Fact]
    public async Task ExecutaAAplicacaoNoGradleComOPerfilDoCadastro()
    {
        var repositorio = Repositorio() with { PerfilDoSpring = "local" };
        var tarefa = central.ExecutarAplicacaoAsync(repositorio, FerramentaDeBuild.Gradle, ModoDeExecucao.Normal);
        build.Escrever("Started ApiApplication in 2.1 seconds");

        var parada = central.Cancelar(repositorio.Id, TipoDeExecucao.Aplicacao);
        var resultado = await tarefa;

        Assert.Equal("gradlew.bat --init-script <temporário> --console=plain --no-daemon --no-configuration-cache bootRun -PfaddaPerfilDoSpring=local", build.UltimoComando!.Texto);
        Assert.Equal(PreparacaoDoGradle.ExecucaoDaAplicacao, build.UltimoComando.Preparacao);
        Assert.True(parada.Sucesso);
        Assert.Equal("A aplicação servico foi parada.", resultado.Mensagem);
    }

    [Fact]
    public async Task PassaAsVariaveisDeAmbienteSemExporOsValoresNoComando()
    {
        var repositorio = Repositorio() with { VariaveisDeAmbiente = [new VariavelDeAmbiente("CPF_HASH_PEPPER", "segredo-123")] };
        var tarefa = central.ExecutarAplicacaoAsync(repositorio, FerramentaDeBuild.Gradle, ModoDeExecucao.Normal);
        build.Escrever("Started ApiApplication in 2.1 seconds");

        central.Cancelar(repositorio.Id, TipoDeExecucao.Aplicacao);
        await tarefa;

        Assert.Equal("segredo-123", build.UltimoComando!.Ambiente!["CPF_HASH_PEPPER"]);
        Assert.DoesNotContain("segredo-123", build.UltimoComando.Texto);
    }

    [Fact]
    public async Task RecusaExecutarComVariavelIlegivel()
    {
        var repositorio = Repositorio() with { VariaveisDeAmbiente = [new VariavelDeAmbiente("CPF_HASH_PEPPER", null)] };

        var resultado = await central.ExecutarAplicacaoAsync(repositorio, FerramentaDeBuild.Gradle, ModoDeExecucao.Normal);

        Assert.False(resultado.Sucesso);
        Assert.Equal(0, build.Chamadas);
        Assert.Contains("CPF_HASH_PEPPER não pôde ser lido", resultado.Mensagem);
    }

    [Fact]
    public async Task RecusaExecutarComVariavelInvalidaDecifrada()
    {
        var repositorio = Repositorio() with { VariaveisDeAmbiente = [new VariavelDeAmbiente("SEGREDO", "a\0b")] };

        var resultado = await central.ExecutarAplicacaoAsync(repositorio, FerramentaDeBuild.Maven, ModoDeExecucao.Normal);

        Assert.False(resultado.Sucesso);
        Assert.Equal(0, build.Chamadas);
        Assert.Equal("O valor de SEGREDO tem um caractere nulo, que o Windows não aceita. Corrija em Variáveis de ambiente, na aba Build.", resultado.Mensagem);
        Assert.Equal(resultado.Mensagem, CentralDeExecucoes.RecusaDasVariaveis(repositorio));
    }

    [Fact]
    public async Task AplicacaoSemWrapperDoGradleFalhaAoIniciar()
    {
        File.Delete(Path.Combine(raiz, ComandosDeBuild.WrapperDoGradle));

        var resultado = await central.ExecutarAplicacaoAsync(Repositorio(), FerramentaDeBuild.Gradle, ModoDeExecucao.Depuracao);

        Assert.False(resultado.Sucesso);
        Assert.Equal(0, build.Chamadas);
        Assert.Equal("O gradlew.bat não foi encontrado na raiz de servico. A execução da aplicação usa o wrapper do repositório.", resultado.Mensagem);
    }

    [Fact]
    public void PararSemAplicacaoEmExecucaoAvisa()
    {
        var parada = central.Cancelar(Guid.NewGuid(), TipoDeExecucao.Aplicacao);

        Assert.False(parada.Sucesso);
        Assert.Equal("A aplicação deste repositório não está em execução pelo FADDA.", parada.Mensagem);
    }

    [Fact]
    public async Task BuildNaoRecebeAsVariaveisDoCadastro()
    {
        var repositorio = Repositorio() with { VariaveisDeAmbiente = [new VariavelDeAmbiente("CPF_HASH_PEPPER", "segredo-123")] };
        var tarefa = central.ExecutarBuildAsync(repositorio, FerramentaDeBuild.Gradle, AcaoDeBuild.Testar);
        build.Terminar(ResultadoDoProcesso.Encerrado(0));
        await tarefa;

        Assert.Null(build.UltimoComando!.Ambiente);
    }

    [Fact]
    public async Task MontaOComandoDaFerramentaInformada()
    {
        var tarefa = central.ExecutarBuildAsync(Repositorio(), FerramentaDeBuild.Gradle, AcaoDeBuild.Testar);
        build.Terminar(ResultadoDoProcesso.Encerrado(0));
        var resultado = await tarefa;

        Assert.Equal("gradlew.bat --console=plain test", build.UltimoComando!.Texto);
        Assert.StartsWith("Sucesso: test de servico. Log gravado em", resultado.Mensagem);
    }

    [Fact]
    public async Task GravaOUltimoLogNoRepositorio()
    {
        var tarefa = central.ExecutarBuildAsync(Repositorio(), FerramentaDeBuild.Gradle, AcaoDeBuild.Construir);
        build.Escrever("> Task :build");
        build.Escrever("aviso no compilador", daSaidaDeErro: true);
        build.Terminar(ResultadoDoProcesso.Encerrado(0));
        var resultado = await tarefa;

        var ultimo = File.ReadAllText(Path.Combine(raiz, LogDeBuild.UltimoNoRepositorio));
        Assert.Contains("Comando: gradlew.bat --console=plain build", ultimo);
        Assert.Contains("Resultado: Sucesso: build de servico.", ultimo);
        Assert.Contains("> Task :build" + Environment.NewLine + "[erro] aviso no compilador", ultimo);
        Assert.Equal($"Sucesso: build de servico. Log gravado em {LogDeBuild.UltimoNoRepositorio}.", resultado.Mensagem);
        Assert.Equal(resultado.Valor!.MensagemDoLog, resultado.Mensagem["Sucesso: build de servico. ".Length..]);
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(Path.Combine(raiz, LogDeBuild.UltimoNoRepositorio))!, "*.tmp"));
    }

    [Fact]
    public async Task GravaOLogDoBuildCancelado()
    {
        var repositorio = Repositorio();
        var tarefa = central.ExecutarBuildAsync(repositorio, FerramentaDeBuild.Gradle, AcaoDeBuild.Testar);
        central.Cancelar(repositorio.Id, TipoDeExecucao.Build);
        var resultado = await tarefa;

        Assert.Equal(SituacaoDaExecucao.Cancelada, resultado.Valor!.Resumo.Situacao);
        Assert.Contains($"Resultado: {resultado.Valor.Resumo.MensagemFinal}", File.ReadAllText(Path.Combine(raiz, LogDeBuild.UltimoNoRepositorio)));
        Assert.EndsWith($"Log gravado em {LogDeBuild.UltimoNoRepositorio}.", resultado.Mensagem);
    }

    [Fact]
    public async Task RecusaFerramentaSemWrapperNaRaiz()
    {
        var resultado = await central.ExecutarBuildAsync(Repositorio(FerramentaDeBuild.Maven), FerramentaDeBuild.Maven, AcaoDeBuild.Construir);

        Assert.False(resultado.Sucesso);
        Assert.Contains("mvnw.cmd não foi encontrado", resultado.Mensagem);
        Assert.Equal(0, build.Chamadas);
    }

    [Fact]
    public async Task RecusaQuandoOWrapperDaFerramentaSumiuEGravaOLogDaFalha()
    {
        var ultimo = Path.Combine(raiz, LogDeBuild.UltimoNoRepositorio);
        Directory.CreateDirectory(Path.GetDirectoryName(ultimo)!);
        File.WriteAllText(ultimo, "Resultado: Sucesso: build anterior.");
        File.Delete(Path.Combine(raiz, ComandosDeBuild.WrapperDoGradle));

        var resultado = await central.ExecutarBuildAsync(Repositorio(), FerramentaDeBuild.Gradle, AcaoDeBuild.Construir);

        Assert.False(resultado.Sucesso);
        Assert.Contains("gradlew.bat não foi encontrado", resultado.Mensagem);
        Assert.Contains($"Log gravado em {LogDeBuild.UltimoNoRepositorio}.", resultado.Mensagem);
        Assert.Equal(0, build.Chamadas);
        Assert.Equal(SituacaoDaExecucao.FalhaAoIniciar, resultado.Valor!.Resumo.Situacao);
        Assert.Contains("Resultado: O gradlew.bat não foi encontrado", File.ReadAllText(ultimo));
    }

    [Fact]
    public async Task CancelamentoDuranteAPreparacaoPreservaOUltimoLog()
    {
        var repositorio = Repositorio();
        var ultimo = Path.Combine(raiz, LogDeBuild.UltimoNoRepositorio);
        Directory.CreateDirectory(Path.GetDirectoryName(ultimo)!);
        File.WriteAllText(ultimo, "build anterior");
        git.AntesDeObterAsync = _ =>
        {
            central.Cancelar(repositorio.Id, TipoDeExecucao.Build);
            return Task.CompletedTask;
        };

        var resultado = await central.ExecutarBuildAsync(repositorio, FerramentaDeBuild.Gradle, AcaoDeBuild.Construir);

        Assert.Contains("foi cancelado antes de começar", resultado.Mensagem);
        Assert.Equal(0, build.Chamadas);
        Assert.Equal("build anterior", File.ReadAllText(ultimo));
    }

    [Fact]
    public async Task OUltimoLogDeUmBuildDuranteASincronizacaoEGravadoAoFimDela()
    {
        var repositorio = Repositorio();
        var ultimo = Path.Combine(raiz, LogDeBuild.UltimoNoRepositorio);
        var sincronizando = central.SincronizarAsync(repositorio, script, []);
        Assert.True(SpinWait.SpinUntil(() => sincronizacao.Chamadas == 1, TimeSpan.FromSeconds(10)));
        var construindo = central.ExecutarBuildAsync(repositorio, FerramentaDeBuild.Gradle, AcaoDeBuild.Construir);
        build.Terminar(ResultadoDoProcesso.Encerrado(0));
        var construido = await construindo;

        Assert.Contains($"O {LogDeBuild.UltimoNoRepositorio} será atualizado ao fim da sincronização em andamento.", construido.Mensagem);
        Assert.False(File.Exists(ultimo));

        sincronizacao.Terminar(ResultadoDoProcesso.Encerrado(0));
        var sincronizado = await sincronizando;

        Assert.EndsWith($"Build concluído durante a sincronização: Log gravado em {LogDeBuild.UltimoNoRepositorio}.", sincronizado.Mensagem);
        Assert.Contains("Resultado: Sucesso: build de servico.", File.ReadAllText(ultimo));
        Assert.Equal($"Log gravado em {LogDeBuild.UltimoNoRepositorio}.", construido.Valor!.MensagemDoLog);
    }

    [Fact]
    public async Task CancelarASincronizacaoQueAguardaAGravacaoDoLogPreservaASincronizacaoAnterior()
    {
        var repositorio = Repositorio();
        var primeira = central.SincronizarAsync(repositorio, script, []);
        sincronizacao.Terminar(ResultadoDoProcesso.Encerrado(0));
        var anterior = (await primeira).Valor!;
        caminhosFisicos.Consultado.Reset();
        using var bloqueio = new ManualResetEventSlim();
        caminhosFisicos.Bloqueio = bloqueio;
        var construindo = central.ExecutarBuildAsync(repositorio, FerramentaDeBuild.Gradle, AcaoDeBuild.Construir);
        var cadastrados = new CadastradosObservados();
        Resultado<Execucao> cancelada;
        try
        {
            build.Terminar(ResultadoDoProcesso.Encerrado(0));
            Assert.True(caminhosFisicos.Consultado.Wait(TimeSpan.FromSeconds(10)));
            var contexto = new ContextoControlado();
            var contextoAnterior = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(contexto);
            Task<Resultado<Execucao>> sincronizando;
            try
            {
                sincronizando = central.SincronizarAsync(repositorio, script, cadastrados);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(contextoAnterior);
            }

            Assert.True(cadastrados.Consultados.Wait(TimeSpan.FromSeconds(10)));
            cadastrados.Liberacao.Set();
            contexto.ExecutarProxima();
            Assert.False(sincronizando.IsCompleted);
            central.Cancelar(repositorio.Id, TipoDeExecucao.Sincronizacao);
            while (!sincronizando.IsCompleted)
            {
                contexto.ExecutarProxima();
            }

            cancelada = await sincronizando;
        }
        finally
        {
            cadastrados.Liberacao.Set();
            bloqueio.Set();
            await construindo;
        }

        Assert.Equal($"A sincronização de servico foi cancelada antes de começar.", cancelada.Mensagem);
        Assert.Equal(1, sincronizacao.Chamadas);
        Assert.Same(anterior, central.Obter(repositorio.Id, TipoDeExecucao.Sincronizacao));
        Assert.True(File.Exists(Path.Combine(raiz, LogDeBuild.UltimoNoRepositorio)));
    }

    [Fact]
    public async Task ListaAsClassesDeTesteDoRepositorio()
    {
        var classes = await central.ListarClassesDeTesteAsync(Repositorio());

        Assert.Equal([new ClasseDeTeste("br.empresa.CalculoTest", "app")], classes);
    }

    [Fact]
    public async Task RecusaRepositorioComPastaAusente()
    {
        var resultado = await central.ExecutarBuildAsync(Repositorio() with { CaminhoLocal = @"C:\sumiu" }, FerramentaDeBuild.Gradle, AcaoDeBuild.LimparEConstruir);

        Assert.False(resultado.Sucesso);
        Assert.Contains("Use Localizar repositório", resultado.Mensagem);
    }

    [Fact]
    public async Task ExecutaBuildCapturaSaidaEAvisaInicioEFim()
    {
        var eventos = new List<string>();
        central.ExecucaoIniciada += (_, execucao) => eventos.Add($"iniciada {execucao.Descricao}");
        central.ExecucaoConcluida += (_, execucao) => eventos.Add($"concluida {execucao.Resumo.Situacao}");
        var repositorio = Repositorio();

        var tarefa = central.ExecutarBuildAsync(repositorio, FerramentaDeBuild.Gradle, AcaoDeBuild.LimparEConstruir);
        var emAndamento = central.Obter(repositorio.Id, TipoDeExecucao.Build)!;
        build.Escrever("BUILD SUCCESSFUL");
        build.Terminar(ResultadoDoProcesso.Encerrado(0));
        var resultado = await tarefa;

        Assert.True(resultado.Sucesso);
        Assert.Same(emAndamento, resultado.Valor);
        Assert.Equal("BUILD SUCCESSFUL", resultado.Valor!.Linhas.Single().Texto);
        Assert.Equal(["iniciada clean build de servico", "concluida Concluida"], eventos);
    }

    [Fact]
    public async Task ImpedeSegundaExecucaoSimultaneaDoMesmoTipo()
    {
        var repositorio = Repositorio();
        var primeira = central.ExecutarBuildAsync(repositorio, FerramentaDeBuild.Gradle, AcaoDeBuild.LimparEConstruir);

        var segunda = await central.ExecutarBuildAsync(repositorio, FerramentaDeBuild.Gradle, AcaoDeBuild.LimparEConstruir);
        build.Terminar(ResultadoDoProcesso.Encerrado(0));
        await primeira;

        Assert.False(segunda.Sucesso);
        Assert.Contains("Já existe um build de servico em andamento", segunda.Mensagem);
        Assert.Equal(1, build.Chamadas);
    }

    [Fact]
    public async Task ComValidacoesAoMesmoTempoApenasUmBuildInicia()
    {
        var repositorio = Repositorio();
        var liberarGit = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        git.AntesDeObterAsync = _ => liberarGit.Task;

        var primeira = central.ExecutarBuildAsync(repositorio, FerramentaDeBuild.Gradle, AcaoDeBuild.Testar);
        var segunda = central.ExecutarBuildAsync(repositorio, FerramentaDeBuild.Gradle, AcaoDeBuild.Testar);
        liberarGit.SetResult();
        var recusada = await (await Task.WhenAny(primeira, segunda).WaitAsync(TimeSpan.FromSeconds(5)));
        build.Terminar(ResultadoDoProcesso.Encerrado(0));
        var resultados = await Task.WhenAll(primeira, segunda);

        Assert.False(recusada.Sucesso);
        Assert.Single(resultados, resultado => resultado.Sucesso);
        Assert.Equal(1, build.Chamadas);
    }

    [Fact]
    public async Task CancelarBuildNaoCancelaSincronizacaoDoMesmoRepositorio()
    {
        var repositorio = Repositorio();
        var buildEmCurso = central.ExecutarBuildAsync(repositorio, FerramentaDeBuild.Gradle, AcaoDeBuild.Testar);
        var sincronizacaoEmCurso = central.SincronizarAsync(repositorio, script, []);

        Assert.True(central.Cancelar(repositorio.Id, TipoDeExecucao.Build).Sucesso);
        Assert.Equal(SituacaoDaExecucao.Cancelada, (await buildEmCurso).Valor!.Resumo.Situacao);
        Assert.Equal("sincronização de servico", central.EmAndamento(repositorio.Id).Single());
        sincronizacao.Terminar(ResultadoDoProcesso.Encerrado(0));
        Assert.Equal(SituacaoDaExecucao.Concluida, (await sincronizacaoEmCurso).Valor!.Resumo.Situacao);
    }

    [Fact]
    public async Task BuildESincronizacaoTemEstadosProprios()
    {
        var repositorio = Repositorio();
        var tarefaDoBuild = central.ExecutarBuildAsync(repositorio, FerramentaDeBuild.Gradle, AcaoDeBuild.LimparEConstruir);
        var tarefaDaSincronizacao = central.SincronizarAsync(repositorio, script, []);

        Assert.Equal(2, central.EmAndamento(repositorio.Id).Count);
        build.Terminar(ResultadoDoProcesso.Encerrado(1));
        sincronizacao.Terminar(ResultadoDoProcesso.Encerrado(0));
        await Task.WhenAll(tarefaDoBuild, tarefaDaSincronizacao);

        Assert.Equal(SituacaoDaExecucao.Falhou, central.Obter(repositorio.Id, TipoDeExecucao.Build)!.Resumo.Situacao);
        Assert.Equal(SituacaoDaExecucao.Concluida, central.Obter(repositorio.Id, TipoDeExecucao.Sincronizacao)!.Resumo.Situacao);
    }

    [Fact]
    public async Task CancelaAsExecucoesDoRepositorio()
    {
        var repositorio = Repositorio();
        var tarefa = central.ExecutarBuildAsync(repositorio, FerramentaDeBuild.Gradle, AcaoDeBuild.LimparEConstruir);

        var cancelamento = central.Cancelar(repositorio.Id);
        var resultado = await tarefa;

        Assert.True(cancelamento.Sucesso);
        Assert.Equal(SituacaoDaExecucao.Cancelada, resultado.Valor!.Resumo.Situacao);
        Assert.False(central.Cancelar(repositorio.Id).Sucesso);
    }

    [Fact]
    public async Task FechamentoCancelaOBuildDuranteAValidacaoDoGit()
    {
        var repositorio = Repositorio();
        git.AntesDeObterAsync = cancelamento => Task.Delay(Timeout.Infinite, cancelamento);
        var tarefa = central.ExecutarBuildAsync(repositorio, FerramentaDeBuild.Gradle, AcaoDeBuild.Testar);

        var atividades = central.IniciarFechamento(repositorio.Id);
        var fechamento = await central.CancelarEAguardarAsync(repositorio.Id, TimeSpan.FromSeconds(5));
        var resultado = await tarefa;

        Assert.Equal(["preparação do test de servico"], atividades);
        Assert.True(fechamento.Sucesso);
        Assert.Contains("foi cancelado antes de começar", resultado.Mensagem);
        Assert.Equal(0, build.Chamadas);
        Assert.Empty(central.EmAndamento(repositorio.Id));
    }

    [Fact]
    public async Task FechamentoCancelaEAguardaAExecucao()
    {
        var repositorio = Repositorio();
        var tarefa = central.ExecutarBuildAsync(repositorio, FerramentaDeBuild.Gradle, AcaoDeBuild.LimparEConstruir);

        Assert.Equal(["clean build de servico"], central.IniciarFechamento(repositorio.Id));
        var fechamento = await central.CancelarEAguardarAsync(repositorio.Id, TimeSpan.FromSeconds(5));

        Assert.True(fechamento.Sucesso);
        Assert.True(tarefa.IsCompleted);
        Assert.Equal(SituacaoDaExecucao.Cancelada, (await tarefa).Valor!.Resumo.Situacao);
    }

    [Fact]
    public async Task DuranteOFechamentoRecusaNovasOperacoes()
    {
        var repositorio = Repositorio();
        central.IniciarFechamento(repositorio.Id);

        var build = await central.ExecutarBuildAsync(repositorio, FerramentaDeBuild.Gradle, AcaoDeBuild.Testar);
        var sincronizacao = await central.SincronizarAsync(repositorio, script, []);
        var listagem = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => central.ListarClassesDeTesteAsync(repositorio));
        central.ConcluirFechamento(repositorio.Id);
        var depois = central.ExecutarBuildAsync(repositorio, FerramentaDeBuild.Gradle, AcaoDeBuild.Testar);
        this.build.Terminar(ResultadoDoProcesso.Encerrado(0));

        Assert.Contains("está sendo fechado", build.Mensagem);
        Assert.Contains("está sendo fechado", sincronizacao.Mensagem);
        Assert.Contains("está sendo fechado", listagem.Message);
        Assert.True((await depois).Sucesso);
    }

    [Fact]
    public async Task ProcessoQueNaoTerminaMantemAExecucaoAtivaEPermiteNovaTentativa()
    {
        var repositorio = Repositorio();
        build.IgnorarCancelamento = true;
        var tarefa = central.ExecutarBuildAsync(repositorio, FerramentaDeBuild.Gradle, AcaoDeBuild.Testar);
        central.IniciarFechamento(repositorio.Id);

        var primeira = await central.CancelarEAguardarAsync(repositorio.Id, TimeSpan.FromMilliseconds(100));
        var aindaAtivas = central.EmAndamento(repositorio.Id);
        build.Terminar(ResultadoDoProcesso.Cancelado());
        var segunda = await central.CancelarEAguardarAsync(repositorio.Id, TimeSpan.FromSeconds(5));

        Assert.False(primeira.Sucesso);
        Assert.Contains("test de servico", primeira.Mensagem);
        Assert.Equal(["test de servico"], aindaAtivas);
        Assert.True(segunda.Sucesso);
        Assert.Equal(SituacaoDaExecucao.Cancelada, (await tarefa).Valor!.Resumo.Situacao);
    }

    [Fact]
    public async Task SincronizacaoExigeScriptConfigurado()
    {
        var semScript = await central.SincronizarAsync(Repositorio(), null, []);
        var scriptInexistente = await central.SincronizarAsync(Repositorio(), @"C:\nao-existe.ps1", []);

        Assert.Contains("Configure o script", semScript.Mensagem);
        Assert.Contains("Configure o script", scriptInexistente.Mensagem);
        Assert.Equal(0, sincronizacao.Chamadas);
    }

    [Fact]
    public async Task SincronizacaoNaoIniciaComArquivoDeCaminhoLongo()
    {
        const string raizLonga = @"C:\repos\longo";
        git.Adicionar(raizLonga, raizLonga, null, 40, "src/" + new string('a', 250) + ".java");

        var resultado = await central.SincronizarAsync(Repositorio() with { CaminhoLocal = raizLonga }, script, []);

        Assert.False(resultado.Sucesso);
        Assert.StartsWith("A sincronização não foi iniciada.", resultado.Mensagem);
        Assert.Contains("1 arquivo(s)", resultado.Mensagem);
        Assert.Equal(0, sincronizacao.Chamadas);
    }

    [Fact]
    public async Task SincronizacaoNaoIniciaComDestinoAcimaDoLimite()
    {
        var resultado = await CriarCentral(@"C:\" + new string('d', 130)).SincronizarAsync(Repositorio(), script, []);

        Assert.False(resultado.Sucesso);
        Assert.Contains("o máximo é 137", resultado.Mensagem);
    }

    [Fact]
    public async Task SincronizacaoNaoIniciaSemOneDrive()
    {
        var resultado = await CriarCentral(null).SincronizarAsync(Repositorio(), script, []);

        Assert.False(resultado.Sucesso);
        Assert.Contains("OneDrive", resultado.Mensagem);
        Assert.Equal(0, sincronizacao.Chamadas);
    }

    [Fact]
    public async Task SincronizaNoDestinoDoOneDrive()
    {
        var tarefa = central.SincronizarAsync(Repositorio(), script, []);
        sincronizacao.Terminar(ResultadoDoProcesso.Encerrado(0));
        await tarefa;

        Assert.Equal(@"C:\ctx\servico-context-path", sincronizacao.UltimoDestino);
    }

    [Fact]
    public async Task SincronizaNaRaizDoContextPathExistenteSemOneDrive()
    {
        var existente = Directory.CreateTempSubdirectory("ctx-existente").FullName;
        try
        {
            File.WriteAllText(Path.Combine(existente, "owner.json"), System.Text.Json.JsonSerializer.Serialize(new { repository = raiz }));
            var tarefa = CriarCentral(null).SincronizarAsync(Repositorio() with { CaminhoDoContextPath = existente }, script, []);
            sincronizacao.Terminar(ResultadoDoProcesso.Encerrado(0));
            var resultado = await tarefa;

            Assert.True(resultado.Sucesso);
            Assert.Equal(existente, sincronizacao.UltimoDestino);
        }
        finally
        {
            Directory.Delete(existente, recursive: true);
        }
    }

    [Fact]
    public async Task SincronizacaoNaoIniciaQuandoODestinoSeSobrepoeAOutroCadastro()
    {
        var outro = Repositorio() with { Id = Guid.NewGuid(), NomeOriginal = "outro", CaminhoLocal = @"D:\outro", CaminhoDoContextPath = @"C:\ctx" };
        var repositorio = Repositorio();

        var resultado = await central.SincronizarAsync(repositorio, script, [repositorio, outro]);

        Assert.False(resultado.Sucesso);
        Assert.Contains(@"se sobrepõe ao destino C:\ctx de outro", resultado.Mensagem);
        Assert.Equal(0, sincronizacao.Chamadas);
    }

    [Fact]
    public async Task SincronizacaoNaoIniciaComContextPathExistenteIndisponivel()
    {
        var indisponivel = Path.Combine(Path.GetTempPath(), $"ctx-removido-{Guid.NewGuid():N}");

        var resultado = await central.SincronizarAsync(Repositorio() with { CaminhoDoContextPath = indisponivel }, script, []);

        Assert.False(resultado.Sucesso);
        Assert.Contains("não está disponível", resultado.Mensagem);
        Assert.Equal(0, sincronizacao.Chamadas);
        Assert.False(Directory.Exists(indisponivel));
    }

    [Fact]
    public async Task SincronizacaoNaoIniciaEmContextPathDeOutroRepositorio()
    {
        var existente = Directory.CreateTempSubdirectory("ctx-de-outro").FullName;
        try
        {
            File.WriteAllText(Path.Combine(existente, "state.json"), """{"repository":"D:\\outro"}""");

            var resultado = await central.SincronizarAsync(Repositorio() with { CaminhoDoContextPath = existente }, script, []);

            Assert.False(resultado.Sucesso);
            Assert.Contains(@"pertence ao repositório em D:\outro", resultado.Mensagem);
            Assert.Equal(0, sincronizacao.Chamadas);
        }
        finally
        {
            Directory.Delete(existente, recursive: true);
        }
    }

    private sealed class ContextoControlado : SynchronizationContext
    {
        private readonly System.Collections.Concurrent.BlockingCollection<(SendOrPostCallback Acao, object? Estado)> fila = [];

        public override void Post(SendOrPostCallback d, object? state) => fila.Add((d, state));

        public void ExecutarProxima()
        {
            Assert.True(fila.TryTake(out var proxima, TimeSpan.FromSeconds(10)));
            var anterior = Current;
            SetSynchronizationContext(this);
            try
            {
                proxima.Acao(proxima.Estado);
            }
            finally
            {
                SetSynchronizationContext(anterior);
            }
        }
    }

    private sealed class CadastradosObservados : IReadOnlyList<Repositorio>
    {
        public ManualResetEventSlim Consultados { get; } = new();

        public ManualResetEventSlim Liberacao { get; } = new();

        public int Count => 0;

        public Repositorio this[int indice] => throw new ArgumentOutOfRangeException(nameof(indice));

        public IEnumerator<Repositorio> GetEnumerator()
        {
            Consultados.Set();
            Liberacao.Wait();
            return Enumerable.Empty<Repositorio>().GetEnumerator();
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class ProcessoControlado : IBuildRunner, IContextPathSynchronizer
    {
        private readonly TaskCompletionSource<ResultadoDoProcesso> termino = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private IProgress<LinhaDeSaida>? saida;

        public int Chamadas { get; private set; }

        public bool IgnorarCancelamento { get; set; }

        public string? UltimoDestino { get; private set; }

        public ComandoDeBuild? UltimoComando { get; private set; }

        public void Escrever(string texto, bool daSaidaDeErro = false) => saida!.Report(new LinhaDeSaida(texto, daSaidaDeErro));

        public void Terminar(ResultadoDoProcesso resultado) => termino.TrySetResult(resultado);

        public Task<ResultadoDoProcesso> ExecutarAsync(string raiz, ComandoDeBuild comando, IProgress<LinhaDeSaida> saidaDoProcesso, CancellationToken cancelamento)
        {
            UltimoComando = comando;
            return Iniciar(saidaDoProcesso, cancelamento);
        }

        public Task<ResultadoDoProcesso> SincronizarAsync(Repositorio repositorio, string caminhoDoScript, string destino, IProgress<LinhaDeSaida> saidaDoProcesso, CancellationToken cancelamento)
        {
            UltimoDestino = destino;
            return Iniciar(saidaDoProcesso, cancelamento);
        }

        private Task<ResultadoDoProcesso> Iniciar(IProgress<LinhaDeSaida> saidaDoProcesso, CancellationToken cancelamento)
        {
            Chamadas++;
            saida = saidaDoProcesso;
            if (!IgnorarCancelamento)
            {
                cancelamento.Register(() => termino.TrySetResult(ResultadoDoProcesso.Cancelado()));
            }

            return termino.Task;
        }
    }
}
