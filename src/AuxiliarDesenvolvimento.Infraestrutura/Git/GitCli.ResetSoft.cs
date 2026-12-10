using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;

namespace AuxiliarDesenvolvimento.Infraestrutura.Git;

public sealed partial class GitCli
{
    public async Task<PlanoDeResetSoft> PrepararResetSoftAsync(string raiz, string referencia, CancellationToken cancelamento = default)
    {
        if (string.IsNullOrWhiteSpace(referencia) || referencia.Any(char.IsControl))
        {
            throw new FalhaDeOperacaoException("Informe uma posição como HEAD~1, HEAD~2, ORIG_HEAD ou o hash de um commit.");
        }

        await RecusarResetDuranteOperacaoAsync(raiz, cancelamento);
        var antes = await LerPosicaoDoResetAsync(raiz, cancelamento);
        var destino = await ExecutarAsync(raiz, cancelamento, "rev-parse", "--verify", "--end-of-options", referencia.Trim() + "^{commit}");
        if (destino.Codigo != 0 || !EhHashDeCommit(destino.Saida.Trim()))
        {
            throw new FalhaDeOperacaoException($"A posição {referencia.Trim()} não identifica um commit disponível. Nenhum reset foi feito.");
        }

        var hash = destino.Saida.Trim();
        if (hash == antes.Commit)
        {
            throw new FalhaDeOperacaoException("Esse commit já é o atual. Nenhum reset foi feito.");
        }

        var resumo = await ExecutarAsync(raiz, cancelamento, "show", "-s", "--format=%s", hash);
        GarantirSucesso(resumo, "ler o destino do reset soft");
        if (await LerPosicaoDoResetAsync(raiz, cancelamento) != antes)
        {
            throw new FalhaDeOperacaoException("A branch ou o commit atual mudou durante a leitura. Confira o histórico e tente de novo.");
        }

        return new PlanoDeResetSoft(antes.Commit, antes.Referencia, hash, resumo.Saida.Trim());
    }

    public async Task ExecutarResetSoftAsync(string raiz, PlanoDeResetSoft plano, Func<bool>? podeExecutar = null, CancellationToken cancelamento = default)
    {
        if (!EhHashDeCommit(plano.CommitAtual) || !EhHashDeCommit(plano.CommitDestino))
        {
            throw new FalhaDeOperacaoException("O destino do reset soft não é um hash de commit válido.");
        }

        await RecusarResetDuranteOperacaoAsync(raiz, cancelamento);
        var atual = await LerPosicaoDoResetAsync(raiz, cancelamento);
        if (atual != (plano.CommitAtual, plano.ReferenciaAtual))
        {
            throw new FalhaDeOperacaoException("A branch ou o commit atual mudou desde a confirmação. Nenhum reset foi feito. Confira o histórico e tente de novo.");
        }

        cancelamento.ThrowIfCancellationRequested();
        if (podeExecutar is not null && !podeExecutar())
        {
            throw new FalhaDeOperacaoException("O repositório mudou antes da execução. Nenhum reset foi feito.");
        }
        GarantirSucesso(await ExecutarAsync(raiz, CancellationToken.None, "reset", "--soft", plano.CommitDestino), "fazer o reset soft");
    }

    private async Task<(string Commit, string? Referencia)> LerPosicaoDoResetAsync(string raiz, CancellationToken cancelamento)
    {
        var commit = await LerCabecaAsync(raiz, cancelamento)
            ?? throw new FalhaDeOperacaoException("Ainda não há commits neste repositório para fazer reset soft.");
        var referencia = await ExecutarAsync(raiz, cancelamento, "symbolic-ref", "--quiet", "HEAD");
        if (referencia.Codigo != 1)
        {
            GarantirSucesso(referencia, "conferir a branch do reset soft");
        }
        return (commit, referencia.Codigo == 1 ? null : referencia.Saida.Trim());
    }

    private async Task RecusarResetDuranteOperacaoAsync(string raiz, CancellationToken cancelamento)
    {
        foreach (var marcador in new[] { "MERGE_HEAD", "REVERT_HEAD", "CHERRY_PICK_HEAD", "rebase-merge", "rebase-apply", "sequencer" })
        {
            var resultado = await ExecutarAsync(raiz, cancelamento, "rev-parse", "--git-path", marcador);
            GarantirSucesso(resultado, "conferir operações antes do reset soft");
            var caminho = Path.GetFullPath(Path.Combine(raiz, resultado.Saida.Trim()));
            if (File.Exists(caminho) || Directory.Exists(caminho))
            {
                throw new FalhaDeOperacaoException("Conclua ou aborte a operação Git em andamento antes de fazer reset soft. Nenhum reset foi feito.");
            }
        }

        var conflitos = await ExecutarAsync(raiz, cancelamento, "ls-files", "--unmerged", "-z");
        GarantirSucesso(conflitos, "conferir conflitos antes do reset soft");
        if (conflitos.Saida.Length > 0)
        {
            throw new FalhaDeOperacaoException("Resolva os conflitos antes de fazer reset soft. Nenhum reset foi feito.");
        }
    }

    private static bool EhHashDeCommit(string valor) => valor.Length is 40 or 64 && valor.All(Uri.IsHexDigit);
}
