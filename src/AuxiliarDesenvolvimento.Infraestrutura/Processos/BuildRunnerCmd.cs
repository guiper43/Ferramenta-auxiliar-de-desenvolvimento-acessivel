using AuxiliarDesenvolvimento.Aplicacao.Execucoes;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Infraestrutura.Processos;

public sealed class BuildRunnerCmd(ExecutorDeProcessos executor) : IBuildRunner
{
    public Task<ResultadoDoProcesso> ExecutarAsync(Repositorio repositorio, IProgress<LinhaDeSaida> saida, CancellationToken cancelamento) =>
        executor.ExecutarLinhaDeComandoAsync(
            "cmd.exe",
            $"/d /s /c \"{repositorio.ComandoDeBuild}\"",
            repositorio.CaminhoLocal,
            saida,
            cancelamento);
}
