using System.Collections.ObjectModel;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed partial class GitViewModel
{
    private int versaoDosStashes;

    [ObservableProperty]
    private StashDoGit? stashSelecionado;

    [ObservableProperty]
    private string nomeDosStashes = "Stashes, carregando";

    public ObservableCollection<StashDoGit> Stashes { get; } = [];

    private async Task AtualizarStashesAsync()
    {
        if (ContextoAtual() is not { } contexto) return;
        var versao = ++versaoDosStashes;
        try
        {
            var stashes = await git.ListarStashesAsync(contexto.Repositorio.CaminhoLocal, contexto.Cancelamento);
            if (versao != versaoDosStashes || !AmbienteContinua(contexto.Ambiente)) return;
            var selecionado = StashSelecionado;
            if (!Stashes.SequenceEqual(stashes))
            {
                Stashes.Clear();
                foreach (var stash in stashes) Stashes.Add(stash);
                var correspondentes = Stashes.Where(stash => stash.Hash == selecionado?.Hash && stash.Mensagem == selecionado?.Mensagem).ToList();
                StashSelecionado = correspondentes.Count == 1 ? correspondentes[0] : null;
            }
            NomeDosStashes = Stashes.Count == 0 ? "Stashes: ainda não há alterações guardadas." : $"Stashes, {Stashes.Count}";
            AvisarListasAtualizadas();
        }
        catch (OperationCanceledException)
        {
        }
        catch (FalhaDeOperacaoException falha)
        {
            GuardarSeOGitContinua(falha);
            if (versao == versaoDosStashes && AmbienteContinua(contexto.Ambiente)) NomeDosStashes = falha.Message;
        }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task CriarStashAsync()
    {
        if (AvisarSeOcupado() || ContextoAtual() is not { } contexto) return Task.CompletedTask;
        var mensagem = dialogos.PedirTexto("Criar stash", "Guarda as alterações preparadas e não preparadas e limpa essas alterações dos arquivos. A mensagem é opcional; vazia usa a descrição padrão do Git.", "_Mensagem do stash:", string.Empty,
            texto => texto.Any(char.IsControl) ? "Use uma única linha para a mensagem." : null);
        if (mensagem is null) return Cancelar("Criação de stash cancelada.");
        var escolha = dialogos.Escolher("Arquivos do stash", "Quais alterações deseja guardar? Arquivos ignorados e repositórios internos não são incluídos.", ["Somente arquivos já rastreados", "Incluir também arquivos não rastreados"]);
        if (escolha is null || !AmbienteContinua(contexto.Ambiente)) return Cancelar("Criação de stash cancelada.");
        return ExecutarAsync("criação de stash", async (raiz, cancelamento) =>
            await git.CriarStashAsync(raiz, mensagem, escolha == 1, () => AmbienteContinua(contexto.Ambiente), cancelamento)
                ? "Stash criado. As alterações guardadas podem ser consultadas na lista de stashes em Funções, Ctrl+4."
                : "Não há alterações elegíveis para guardar em stash.");
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ExcluirStashAsync()
    {
        if (AvisarSeOcupado() || ContextoAtual() is not { } contexto) return Task.CompletedTask;
        if (StashSelecionado is not { } stash) return Cancelar("Selecione um stash para excluir.");
        if (!dialogos.Confirmar("Excluir stash (drop)", $"Excluir {stash.Descricao}? Essa ação remove o stash salvo, sem aplicar suas alterações aos arquivos. Não altere os stashes por outro cliente Git durante esta operação. O FADDA guarda a última exclusão para desfazer com Ctrl+Z no painel de stashes, mesmo após reabrir.")) return Cancelar("Exclusão de stash cancelada.");
        if (!AmbienteContinua(contexto.Ambiente)) return Cancelar("Exclusão de stash cancelada: o repositório mudou.");
        return ExecutarAsync("exclusão de stash", async (raiz, cancelamento) =>
        {
            await git.ExcluirStashAsync(raiz, stash, () => AmbienteContinua(contexto.Ambiente), cancelamento);
            return "Stash excluído. Ctrl+Z no painel de stashes desfaz a última exclusão.";
        });
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task DesfazerExclusaoDoStashAsync()
    {
        if (ContextoAtual() is not { } contexto) return Task.CompletedTask;
        return ExecutarAsync("recuperação de stash", async (raiz, cancelamento) =>
        {
            await git.DesfazerExclusaoDoStashAsync(raiz, () => AmbienteContinua(contexto.Ambiente), cancelamento);
            return "Stash restaurado na lista. Os arquivos da pasta não foram alterados.";
        });
    }
}
