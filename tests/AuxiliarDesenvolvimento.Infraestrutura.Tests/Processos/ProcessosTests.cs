using System.Collections.Concurrent;
using System.Diagnostics;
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

    private Repositorio CriarRepositorio(string raiz, string? comando = null) =>
        new(Guid.NewGuid(), "servico", raiz, comando, ConfiguracaoDeDebug.Padrao);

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
    public async Task BuildRodaBatComEspacoNoCaminhoNaRaizDoRepositorio()
    {
        var raiz = pasta.Combinar("repo com espaço");
        Directory.CreateDirectory(raiz);
        var bat = Path.Combine(raiz, "build local.bat");
        await File.WriteAllTextAsync(bat, "@echo pasta %CD%\r\n@exit /b 2\r\n");

        var resultado = await new BuildRunnerCmd(executor).ExecutarAsync(CriarRepositorio(raiz, $"\"{bat}\""), saida, CancellationToken.None);

        Assert.Equal(ResultadoDoProcesso.Encerrado(2), resultado);
        Assert.Contains(new LinhaDeSaida($"pasta {raiz}", false), saida.Linhas);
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
