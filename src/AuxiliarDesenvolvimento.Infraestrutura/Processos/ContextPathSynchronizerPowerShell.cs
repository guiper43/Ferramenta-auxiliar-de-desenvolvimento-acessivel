using AuxiliarDesenvolvimento.Aplicacao.Execucoes;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Infraestrutura.Processos;

public sealed class ContextPathSynchronizerPowerShell(ExecutorDeProcessos executor) : IContextPathSynchronizer
{
    public Task<ResultadoDoProcesso> SincronizarAsync(
        Repositorio repositorio,
        string caminhoDoScript,
        string destino,
        IProgress<LinhaDeSaida> saida,
        CancellationToken cancelamento) =>
        executor.ExecutarAsync(
            "powershell.exe",
            [
                "-NoProfile",
                "-NonInteractive",
                "-ExecutionPolicy", "Bypass",
                "-File", caminhoDoScript,
                "-Repository", repositorio.CaminhoLocal,
                "-Output", destino,
            ],
            repositorio.CaminhoLocal,
            saida,
            cancelamento);
}
