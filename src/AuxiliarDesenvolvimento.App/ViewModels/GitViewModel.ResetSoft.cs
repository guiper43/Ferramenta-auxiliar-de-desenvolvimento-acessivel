using CommunityToolkit.Mvvm.Input;

namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed partial class GitViewModel
{
    public Func<Func<bool>> IniciarPedidoDeResetSoft { get; set; } = () => () => true;

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ResetSoftAsync()
    {
        if (AvisarSeOcupado() || ContextoAtual() is null)
        {
            return Task.CompletedTask;
        }

        var referencia = dialogos.PedirTexto("Reset soft", "Informe até onde mover o commit atual. HEAD~1 volta um commit; HEAD~2 volta dois. Também aceita um hash ou ORIG_HEAD. Arquivos e preparação são preservados.", "_Posição ou commit:", "HEAD~1",
            texto => string.IsNullOrWhiteSpace(texto) || texto.Any(char.IsControl) ? "Informe uma posição válida, como HEAD~1." : null);
        return referencia is null ? Cancelar("Reset soft cancelado.") : ConfirmarResetSoftAsync(referencia);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ResetSoftAteOCommitAsync() => CommitSelecionado is { } commit
        ? ConfirmarResetSoftAsync(commit.Hash)
        : AvisarSemCommit();

    private Task ConfirmarResetSoftAsync(string referencia)
    {
        if (AvisarSeOcupado() || ContextoAtual() is not { } contexto)
        {
            return Task.CompletedTask;
        }

        var podeMostrar = IniciarPedidoDeResetSoft();
        return ExecutarAsync("reset soft", async (raiz, cancelamento) =>
        {
            var plano = await git.PrepararResetSoftAsync(raiz, referencia, cancelamento);
            if (!AmbienteContinua(contexto.Ambiente) || !podeMostrar())
            {
                return "Reset soft cancelado: o contexto mudou antes da confirmação.";
            }

            var local = plano.ReferenciaAtual is { } branch ? $"a branch {branch}" : "o HEAD destacado";
            if (!dialogos.Confirmar("Confirmar reset soft", $"Mover {local} de {plano.CommitAtual} para {plano.CommitDestino}, {plano.ResumoDestino}? Os arquivos e a preparação não são modificados. A lista de preparadas passa a comparar o índice preservado com o commit de destino; edições não preparadas continuam assim. O remoto não muda. Para retornar ao commit anterior, use reset soft para ORIG_HEAD antes de outra operação que o substitua."))
            {
                return "Reset soft cancelado.";
            }

            if (!AmbienteContinua(contexto.Ambiente))
            {
                return "Reset soft cancelado: o repositório mudou.";
            }

            await git.ExecutarResetSoftAsync(raiz, plano, () => AmbienteContinua(contexto.Ambiente), cancelamento);
            if (AmbienteContinua(contexto.Ambiente))
            {
                var mensagem = MensagemDoCommit;
                AlterarUltimoCommit = false;
                MensagemDoCommit = mensagem;
                if (podeMostrar())
                {
                    Secao = SecaoDoGit.Preparadas;
                    SecaoSolicitada?.Invoke(this, SecaoDoGit.Preparadas);
                }
            }

            return $"Reset soft concluído no commit {plano.CommitDestino[..7]}. Arquivos e preparação preservados. Confira Preparadas, Ctrl+2. O commit anterior está em ORIG_HEAD.";
        });
    }
}
