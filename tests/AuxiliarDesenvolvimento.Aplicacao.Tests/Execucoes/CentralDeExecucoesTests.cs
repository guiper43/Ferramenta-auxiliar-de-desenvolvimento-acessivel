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
        new(build, sincronizacao, git, new PublicacaoDoContextPath(pastaDoOneDrive));

    private Repositorio Repositorio(FerramentaDeBuild? ferramenta = null) =>
        new(Guid.NewGuid(), "servico", raiz, ferramenta, ConfiguracaoDeDebug.Padrao);

    [Fact]
    public async Task MontaOComandoDaFerramentaInformada()
    {
        var tarefa = central.ExecutarBuildAsync(Repositorio(), FerramentaDeBuild.Gradle, AcaoDeBuild.Testar);
        build.Terminar(ResultadoDoProcesso.Encerrado(0));
        var resultado = await tarefa;

        Assert.Equal("gradlew.bat --console=plain test", build.UltimoComando!.Texto);
        Assert.Equal("Sucesso: test de servico.", resultado.Mensagem);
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
    public async Task RecusaQuandoOWrapperDaFerramentaSumiu()
    {
        File.Delete(Path.Combine(raiz, ComandosDeBuild.WrapperDoGradle));

        var resultado = await central.ExecutarBuildAsync(Repositorio(), FerramentaDeBuild.Gradle, AcaoDeBuild.Construir);

        Assert.False(resultado.Sucesso);
        Assert.Contains("gradlew.bat não foi encontrado", resultado.Mensagem);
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

    private sealed class ProcessoControlado : IBuildRunner, IContextPathSynchronizer
    {
        private readonly TaskCompletionSource<ResultadoDoProcesso> termino = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private IProgress<LinhaDeSaida>? saida;

        public int Chamadas { get; private set; }

        public bool IgnorarCancelamento { get; set; }

        public string? UltimoDestino { get; private set; }

        public ComandoDeBuild? UltimoComando { get; private set; }

        public void Escrever(string texto) => saida!.Report(new LinhaDeSaida(texto, false));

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
