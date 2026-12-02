using AuxiliarDesenvolvimento.Aplicacao.Execucoes;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.Aplicacao.Tests.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Execucoes;

public sealed class CentralDeExecucoesTests : IDisposable
{
    private const string Raiz = @"C:\repos\servico";

    private readonly GitSimulado git = new();
    private readonly ProcessoControlado build = new();
    private readonly ProcessoControlado sincronizacao = new();
    private readonly string script = Path.Combine(Path.GetTempPath(), $"script-{Guid.NewGuid():N}.ps1");
    private readonly CentralDeExecucoes central;

    public CentralDeExecucoesTests()
    {
        File.WriteAllText(script, "Write-Host ok");
        git.Adicionar(Raiz, Raiz, "https://github.com/empresa/servico.git");
        central = CriarCentral(@"C:\ctx");
    }

    public void Dispose() => File.Delete(script);

    private CentralDeExecucoes CriarCentral(string? pastaDoOneDrive) =>
        new(build, sincronizacao, git, new PublicacaoDoContextPath(pastaDoOneDrive));

    private static Repositorio Repositorio(string? comando = "gradlew.bat build") =>
        new(Guid.NewGuid(), "servico", Raiz, comando, ConfiguracaoDeDebug.Padrao);

    [Fact]
    public async Task ExigeComandoDeBuild()
    {
        var resultado = await central.ExecutarBuildAsync(Repositorio(comando: null));

        Assert.False(resultado.Sucesso);
        Assert.Contains("Configure o comando de build", resultado.Mensagem);
        Assert.Equal(0, build.Chamadas);
    }

    [Fact]
    public async Task RecusaRepositorioComPastaAusente()
    {
        var resultado = await central.ExecutarBuildAsync(Repositorio() with { CaminhoLocal = @"C:\sumiu" });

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

        var tarefa = central.ExecutarBuildAsync(repositorio);
        var emAndamento = central.Obter(repositorio.Id, TipoDeExecucao.Build)!;
        build.Escrever("BUILD SUCCESSFUL");
        build.Terminar(ResultadoDoProcesso.Encerrado(0));
        var resultado = await tarefa;

        Assert.True(resultado.Sucesso);
        Assert.Same(emAndamento, resultado.Valor);
        Assert.Equal("BUILD SUCCESSFUL", resultado.Valor!.Linhas.Single().Texto);
        Assert.Equal(["iniciada build de servico", "concluida Concluida"], eventos);
    }

    [Fact]
    public async Task ImpedeSegundaExecucaoSimultaneaDoMesmoTipo()
    {
        var repositorio = Repositorio();
        var primeira = central.ExecutarBuildAsync(repositorio);

        var segunda = await central.ExecutarBuildAsync(repositorio);
        build.Terminar(ResultadoDoProcesso.Encerrado(0));
        await primeira;

        Assert.False(segunda.Sucesso);
        Assert.Contains("já está em execução", segunda.Mensagem);
        Assert.Equal(1, build.Chamadas);
    }

    [Fact]
    public async Task BuildESincronizacaoTemEstadosProprios()
    {
        var repositorio = Repositorio();
        var tarefaDoBuild = central.ExecutarBuildAsync(repositorio);
        var tarefaDaSincronizacao = central.SincronizarAsync(repositorio, script);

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
        var tarefa = central.ExecutarBuildAsync(repositorio);

        var cancelamento = central.Cancelar(repositorio.Id);
        var resultado = await tarefa;

        Assert.True(cancelamento.Sucesso);
        Assert.Equal(SituacaoDaExecucao.Cancelada, resultado.Valor!.Resumo.Situacao);
        Assert.False(central.Cancelar(repositorio.Id).Sucesso);
    }

    [Fact]
    public async Task SincronizacaoExigeScriptConfigurado()
    {
        var semScript = await central.SincronizarAsync(Repositorio(), null);
        var scriptInexistente = await central.SincronizarAsync(Repositorio(), @"C:\nao-existe.ps1");

        Assert.Contains("Configure o script", semScript.Mensagem);
        Assert.Contains("Configure o script", scriptInexistente.Mensagem);
        Assert.Equal(0, sincronizacao.Chamadas);
    }

    [Fact]
    public async Task SincronizacaoNaoIniciaComArquivoDeCaminhoLongo()
    {
        const string raizLonga = @"C:\repos\longo";
        git.Adicionar(raizLonga, raizLonga, null, 40, "src/" + new string('a', 250) + ".java");

        var resultado = await central.SincronizarAsync(Repositorio() with { CaminhoLocal = raizLonga }, script);

        Assert.False(resultado.Sucesso);
        Assert.StartsWith("A sincronização não foi iniciada.", resultado.Mensagem);
        Assert.Contains("1 arquivo(s)", resultado.Mensagem);
        Assert.Equal(0, sincronizacao.Chamadas);
    }

    [Fact]
    public async Task SincronizacaoNaoIniciaComDestinoAcimaDoLimite()
    {
        var resultado = await CriarCentral(@"C:\" + new string('d', 130)).SincronizarAsync(Repositorio(), script);

        Assert.False(resultado.Sucesso);
        Assert.Contains("o máximo é 137", resultado.Mensagem);
    }

    [Fact]
    public async Task SincronizacaoNaoIniciaSemOneDrive()
    {
        var resultado = await CriarCentral(null).SincronizarAsync(Repositorio(), script);

        Assert.False(resultado.Sucesso);
        Assert.Contains("OneDrive", resultado.Mensagem);
        Assert.Equal(0, sincronizacao.Chamadas);
    }

    [Fact]
    public async Task SincronizaNoDestinoDoOneDrive()
    {
        var tarefa = central.SincronizarAsync(Repositorio(), script);
        sincronizacao.Terminar(ResultadoDoProcesso.Encerrado(0));
        await tarefa;

        Assert.Equal(@"C:\ctx\servico-context-path", sincronizacao.UltimoDestino);
    }

    private sealed class ProcessoControlado : IBuildRunner, IContextPathSynchronizer
    {
        private readonly TaskCompletionSource<ResultadoDoProcesso> termino = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private IProgress<LinhaDeSaida>? saida;

        public int Chamadas { get; private set; }

        public string? UltimoDestino { get; private set; }

        public void Escrever(string texto) => saida!.Report(new LinhaDeSaida(texto, false));

        public void Terminar(ResultadoDoProcesso resultado) => termino.TrySetResult(resultado);

        public Task<ResultadoDoProcesso> ExecutarAsync(Repositorio repositorio, IProgress<LinhaDeSaida> saidaDoProcesso, CancellationToken cancelamento) =>
            Iniciar(saidaDoProcesso, cancelamento);

        public Task<ResultadoDoProcesso> SincronizarAsync(Repositorio repositorio, string caminhoDoScript, string destino, IProgress<LinhaDeSaida> saidaDoProcesso, CancellationToken cancelamento)
        {
            UltimoDestino = destino;
            return Iniciar(saidaDoProcesso, cancelamento);
        }

        private Task<ResultadoDoProcesso> Iniciar(IProgress<LinhaDeSaida> saidaDoProcesso, CancellationToken cancelamento)
        {
            Chamadas++;
            saida = saidaDoProcesso;
            cancelamento.Register(() => termino.TrySetResult(ResultadoDoProcesso.Cancelado()));
            return termino.Task;
        }
    }
}
