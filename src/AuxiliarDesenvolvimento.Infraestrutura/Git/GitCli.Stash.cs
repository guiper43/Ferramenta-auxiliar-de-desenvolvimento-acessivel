using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;

namespace AuxiliarDesenvolvimento.Infraestrutura.Git;

public sealed partial class GitCli
{
    private const string StashExcluido = "refs/fadda/stash-excluido";

    public async Task<IReadOnlyList<StashDoGit>> ListarStashesAsync(string raiz, CancellationToken cancelamento = default)
    {
        var resultado = await ExecutarAsync(raiz, cancelamento, "stash", "list", "--format=%gd%x00%H%x00%gs%x00");
        GarantirSucesso(resultado, "listar stashes");
        var campos = resultado.Saida.Split('\0');
        var stashes = new List<StashDoGit>();
        for (var indice = 0; indice + 2 < campos.Length; indice += 3)
        {
            stashes.Add(new StashDoGit(campos[indice].Trim(), campos[indice + 1], campos[indice + 2]));
        }
        return stashes;
    }

    public async Task<bool> CriarStashAsync(string raiz, string mensagem, bool incluirNaoRastreados, Func<bool> podeExecutar, CancellationToken cancelamento = default)
    {
        if (mensagem.Any(char.IsControl))
        {
            throw new FalhaDeOperacaoException("A mensagem do stash deve ter uma única linha.");
        }
        var antes = (await ListarStashesAsync(raiz, cancelamento)).FirstOrDefault()?.Hash;
        ConferirContextoDoStash(podeExecutar, cancelamento);
        var argumentos = new List<string> { "stash", "push" };
        if (incluirNaoRastreados) argumentos.Add("--include-untracked");
        if (!string.IsNullOrWhiteSpace(mensagem)) argumentos.AddRange(["--message", mensagem.Trim()]);
        GarantirSucesso(await ExecutarAsync(raiz, CancellationToken.None, argumentos.ToArray()), "criar stash");
        return (await ListarStashesAsync(raiz, CancellationToken.None)).FirstOrDefault()?.Hash != antes;
    }

    public async Task ExcluirStashAsync(string raiz, StashDoGit stash, Func<bool> podeExecutar, CancellationToken cancelamento = default)
    {
        var atuais = await ListarStashesAsync(raiz, cancelamento);
        if (!atuais.Any(atual => atual.Referencia == stash.Referencia && atual.Hash == stash.Hash))
        {
            throw new FalhaDeOperacaoException("A lista de stashes mudou. Atualize e confirme novamente; nada foi excluído.");
        }
        ConferirContextoDoStash(podeExecutar, cancelamento);
        var metadados = await ExecutarAsync(raiz, cancelamento, "commit-tree", stash.Hash + "^{tree}", "-p", stash.Hash, "-m", stash.Mensagem);
        GarantirSucesso(metadados, "preservar a mensagem do stash");
        ConferirContextoDoStash(podeExecutar, cancelamento);
        var recuperacao = $"refs/fadda/stash-pendente/{Guid.NewGuid():N}";
        GarantirSucesso(await ExecutarAsync(raiz, CancellationToken.None, "update-ref", recuperacao, stash.Hash), "guardar o stash para desfazer a exclusão");
        try
        {
            atuais = await ListarStashesAsync(raiz, CancellationToken.None);
            if (!atuais.Any(atual => atual.Referencia == stash.Referencia && atual.Hash == stash.Hash))
            {
                throw new FalhaDeOperacaoException("A lista de stashes mudou antes da exclusão. Nada foi excluído; atualize e tente de novo.");
            }
            ConferirContextoDoStash(podeExecutar, cancelamento);
            GarantirSucesso(await ExecutarAsync(raiz, CancellationToken.None, "stash", "drop", stash.Referencia), "excluir stash");
            GarantirSucesso(await ExecutarAsync(raiz, CancellationToken.None, "update-ref", StashExcluido, metadados.Saida.Trim()), "registrar a última exclusão de stash");
            GarantirSucesso(await ExecutarAsync(raiz, CancellationToken.None, "update-ref", "-d", recuperacao, stash.Hash), "concluir a exclusão de stash");
        }
        catch (FalhaDeOperacaoException falha) when (falha is not GitAindaEmExecucaoException)
        {
            throw new FalhaDeOperacaoException($"{falha.Message} O stash continua protegido na referência {recuperacao}; se necessário, recupere com git stash store {recuperacao}.", falha);
        }

    }

    public async Task DesfazerExclusaoDoStashAsync(string raiz, Func<bool> podeExecutar, CancellationToken cancelamento = default)
    {
        var recuperacao = await ExecutarAsync(raiz, cancelamento, "rev-parse", "--verify", "--quiet", StashExcluido);
        if (recuperacao.Codigo == 1)
        {
            throw new FalhaDeOperacaoException("Não há exclusão de stash para desfazer neste repositório.");
        }
        GarantirSucesso(recuperacao, "localizar o stash excluído");
        var copia = recuperacao.Saida.Trim();
        var origem = await ExecutarAsync(raiz, cancelamento, "rev-parse", copia + "^");
        GarantirSucesso(origem, "localizar o conteúdo do stash excluído");
        var hash = origem.Saida.Trim();
        var mensagem = await ExecutarAsync(raiz, cancelamento, "show", "-s", "--format=%B", copia);
        GarantirSucesso(mensagem, "ler a mensagem do stash excluído");
        if ((await ListarStashesAsync(raiz, cancelamento)).FirstOrDefault()?.Hash == hash)
        {
            throw new FalhaDeOperacaoException("O mesmo conteúdo de stash já está no topo. O Git não cria outra entrada consecutiva com o mesmo hash. A recuperação foi mantida; reorganize a lista antes de tentar novamente.");
        }
        ConferirContextoDoStash(podeExecutar, cancelamento);
        GarantirSucesso(await ExecutarAsync(raiz, CancellationToken.None, "stash", "store", "--message", mensagem.Saida.TrimEnd('\r', '\n'), hash), "restaurar stash");
        GarantirSucesso(await ExecutarAsync(raiz, CancellationToken.None, "update-ref", "-d", StashExcluido, copia), "concluir a recuperação do stash");
    }

    private static void ConferirContextoDoStash(Func<bool> podeExecutar, CancellationToken cancelamento)
    {
        cancelamento.ThrowIfCancellationRequested();
        if (!podeExecutar()) throw new FalhaDeOperacaoException("O repositório mudou. A operação de stash foi cancelada.");
    }
}
