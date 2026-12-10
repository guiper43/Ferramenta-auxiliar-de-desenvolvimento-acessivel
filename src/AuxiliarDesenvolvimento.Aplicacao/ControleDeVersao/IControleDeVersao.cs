using System.ComponentModel;
using System.Diagnostics;

namespace AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;

public sealed record UltimoCommit(string Hash, string Mensagem);

public sealed record ProcessoDoGit(int Id, DateTime Inicio)
{
    public bool Continua()
    {
        using var processo = AbrirComHandle(Id);
        try
        {
            return processo is not null && processo.StartTime == Inicio && !processo.HasExited;
        }
        catch (Exception falha) when (falha is InvalidOperationException or Win32Exception)
        {
            return false;
        }
    }

    public static Process? AbrirComHandle(int id)
    {
        Process processo;
        try
        {
            processo = Process.GetProcessById(id);
        }
        catch (ArgumentException)
        {
            return null;
        }

        try
        {
            _ = processo.SafeHandle;
            return processo;
        }
        catch (Exception falha) when (falha is InvalidOperationException or Win32Exception)
        {
            processo.Dispose();
            return null;
        }
    }
}

public sealed class GitAindaEmExecucaoException(string mensagem, IReadOnlyList<ProcessoDoGit> processos) : FalhaDeOperacaoException(mensagem)
{
    public IReadOnlyList<ProcessoDoGit> Processos { get; } = processos;
}

public interface IControleDeVersao
{
    Task<SituacaoDoGit> ObterSituacaoAsync(string raiz, CancellationToken cancelamento = default);

    Task PrepararAsync(string raiz, IReadOnlyList<AlteracaoNoGit>? alteracoes, CancellationToken cancelamento = default);

    Task RemoverDaPreparacaoAsync(string raiz, IReadOnlyList<AlteracaoNoGit>? alteracoes, bool semCommits, CancellationToken cancelamento = default);

    Task<bool> DescartarAsync(string raiz, AlteracaoNoGit alteracao, CancellationToken cancelamento = default);

    Task<string> LerImpressaoAsync(string raiz, AlteracaoNoGit alteracao, CancellationToken cancelamento = default);

    Task<CopiaDoDescarte> CopiarAntesDoDescarteAsync(string raiz, AlteracaoNoGit alteracao, CancellationToken cancelamento = default);

    Task<bool> ConfirmarResultadoDoDescarteAsync(string raiz, AlteracaoNoGit alteracao, CopiaDoDescarte copia, CancellationToken cancelamento = default);

    Task RestaurarDescarteAsync(string raiz, CopiaDoDescarte copia, CancellationToken cancelamento = default);

    void LiberarCopia(CopiaDoDescarte copia);

    Task<DiferencaLegivel> ObterDiferencaAsync(string raiz, AlteracaoNoGit alteracao, CancellationToken cancelamento = default);

    Task<UltimoCommit?> LerUltimoCommitAsync(string raiz, CancellationToken cancelamento = default);

    Task FazerCommitAsync(string raiz, string mensagem, bool alterarUltimo, bool semVerificacao, CancellationToken cancelamento = default);

    Task EnviarAsync(string raiz, string branch, bool publicar, bool semVerificacao, CancellationToken cancelamento = default);

    Task ReceberAsync(string raiz, string branch, CancellationToken cancelamento = default);

    Task BuscarAsync(string raiz, CancellationToken cancelamento = default);

    Task<IReadOnlyList<CommitDoHistorico>> LerHistoricoAsync(string raiz, int limite, CancellationToken cancelamento = default);

    Task<DetalhesDoCommit> LerCommitAsync(string raiz, string hash, CancellationToken cancelamento = default);

    Task<DiferencaLegivel> ObterDiferencaNoCommitAsync(string raiz, string hash, AlteracaoNoGit arquivo, CancellationToken cancelamento = default);

    Task<IReadOnlyList<BranchDoGit>> ListarBranchesAsync(string raiz, CancellationToken cancelamento = default);

    Task<string?> ValidarNomeDeBranchAsync(string raiz, string nome, CancellationToken cancelamento = default);

    Task TrocarDeBranchAsync(string raiz, BranchDoGit branch, CancellationToken cancelamento = default);

    Task CriarBranchAsync(string raiz, string nome, string? pontoDePartida, CancellationToken cancelamento = default);

    Task IrAoCommitAsync(string raiz, string hash, CancellationToken cancelamento = default);

    Task<bool> MesclarAsync(string raiz, string branch, CancellationToken cancelamento = default);

    Task<bool> ReverterCommitAsync(string raiz, string hash, CancellationToken cancelamento = default);

    Task<OperacaoInterrompida> AbortarAsync(string raiz, CancellationToken cancelamento = default);

    Task<PlanoDeResetSoft> PrepararResetSoftAsync(string raiz, string referencia, CancellationToken cancelamento = default);

    Task ExecutarResetSoftAsync(string raiz, PlanoDeResetSoft plano, Func<bool>? podeExecutar = null, CancellationToken cancelamento = default);
    Task<IReadOnlyList<StashDoGit>> ListarStashesAsync(string raiz, CancellationToken cancelamento = default);

    Task<bool> CriarStashAsync(string raiz, string mensagem, bool incluirNaoRastreados, Func<bool> podeExecutar, CancellationToken cancelamento = default);

    Task ExcluirStashAsync(string raiz, StashDoGit stash, Func<bool> podeExecutar, CancellationToken cancelamento = default);

    Task DesfazerExclusaoDoStashAsync(string raiz, Func<bool> podeExecutar, CancellationToken cancelamento = default);
}
