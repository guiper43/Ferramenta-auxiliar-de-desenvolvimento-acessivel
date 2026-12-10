using System.Globalization;
using System.Security.Cryptography;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;
using AuxiliarDesenvolvimento.Infraestrutura.Arquivos;

namespace AuxiliarDesenvolvimento.Infraestrutura.Git;

public sealed partial class GitCli
{
    public async Task<bool> DescartarAsync(string raiz, AlteracaoNoGit alteracao, CancellationToken cancelamento = default)
    {
        if (alteracao.Tipo == TipoDeAlteracao.EmConflito)
        {
            throw new FalhaDeOperacaoException($"{alteracao.Nome} está em conflito. Resolva o conflito ou aborte o merge antes de descartar.");
        }

        var caminho = CaminhoNaPasta(raiz, alteracao.Caminho);
        if (alteracao.Tipo == TipoDeAlteracao.NaoRastreado)
        {
            LixeiraDoWindows.Enviar(caminho);
            return true;
        }

        var semCommits = await NaoTemCommitsAsync(raiz, cancelamento);
        var etapas = new List<string>();
        var foiParaALixeira = false;
        if (!semCommits && alteracao.Tipo is TipoDeAlteracao.Modificado or TipoDeAlteracao.Excluido or TipoDeAlteracao.TipoAlterado)
        {
            await RecusarSeHaPastaNoLugarAsync(raiz, alteracao.Caminho, cancelamento);
            if (alteracao.Tipo == TipoDeAlteracao.Excluido && File.Exists(caminho))
            {
                LixeiraDoWindows.Enviar(caminho);
                foiParaALixeira = true;
                etapas.Add($"o arquivo que estava em {alteracao.Caminho} foi para a Lixeira");
            }

            await ExecutarEtapaAsync(raiz, alteracao, etapas, "--literal-pathspecs", "restore", "--source=HEAD", "--staged", "--worktree", "--", alteracao.Caminho);
            return foiParaALixeira;
        }

        var origem = !semCommits && alteracao.Tipo == TipoDeAlteracao.Renomeado ? alteracao.CaminhoAnterior : null;
        var destinoDentroDaOrigem = origem is not null && alteracao.Caminho.StartsWith(origem + "/", StringComparison.OrdinalIgnoreCase);
        var origemDentroDoDestino = origem is not null && origem.StartsWith(alteracao.Caminho + "/", StringComparison.OrdinalIgnoreCase);
        if (origem is not null)
        {
            await RecusarSeHaPastaNoLugarAsync(raiz, origem, cancelamento, destinoDentroDaOrigem ? alteracao.Caminho : null);
        }

        if (File.Exists(caminho))
        {
            LixeiraDoWindows.Enviar(caminho);
            foiParaALixeira = true;
            etapas.Add($"{alteracao.Nome} foi para a Lixeira");
        }

        var origemPrimeiro = origem is not null && !destinoDentroDaOrigem && !origemDentroDoDestino;
        if (origemPrimeiro)
        {
            foiParaALixeira |= await DevolverOrigemAsync(raiz, alteracao, origem!, etapas);
        }

        await ExecutarEtapaAsync(raiz, alteracao, etapas, "--literal-pathspecs", "rm", "--cached", "-q", "-f", "--ignore-unmatch", "--", alteracao.Caminho);
        etapas.Add($"{alteracao.Nome} saiu da preparação");
        if (origem is not null && !origemPrimeiro)
        {
            foiParaALixeira |= await DevolverOrigemAsync(raiz, alteracao, origem, etapas);
        }

        return foiParaALixeira;
    }

    private async Task<bool> NaoTemCommitsAsync(string raiz, CancellationToken cancelamento) =>
        await LerCabecaAsync(raiz, cancelamento) is null;

    private async Task<string?> LerCabecaAsync(string raiz, CancellationToken cancelamento)
    {
        var cabeca = await ExecutarAsync(raiz, cancelamento, "rev-parse", "--verify", "--quiet", "HEAD");
        if (cabeca.Codigo == 1)
        {
            return null;
        }

        GarantirSucesso(cabeca, "conferir o último commit");
        return cabeca.Saida.Trim();
    }

    private async Task<bool> DevolverOrigemAsync(string raiz, AlteracaoNoGit alteracao, string origem, List<string> etapas)
    {
        var arquivoDaOrigem = CaminhoNaPasta(raiz, origem);
        var ocupada = File.Exists(arquivoDaOrigem);
        if (ocupada)
        {
            LixeiraDoWindows.Enviar(arquivoDaOrigem);
            etapas.Add($"o arquivo que estava em {origem} foi para a Lixeira");
        }

        await ExecutarEtapaAsync(raiz, alteracao, etapas, "--literal-pathspecs", "restore", "--source=HEAD", "--staged", "--worktree", "--", origem);
        etapas.Add($"{origem} voltou ao último commit");
        return ocupada;
    }

    private async Task ExecutarEtapaAsync(string raiz, AlteracaoNoGit alteracao, List<string> etapas, params string[] argumentos)
    {
        var resultado = await ExecutarAsync(raiz, CancellationToken.None, argumentos);
        if (resultado.Codigo == 0)
        {
            return;
        }

        var feito = etapas.Count == 0 ? string.Empty : $" Já feito: {string.Join("; ", etapas)}.";
        throw new FalhaDeOperacaoException($"Não foi possível concluir o descarte de {alteracao.Caminho}.{feito} Atualize e confira as listas antes de tentar de novo. {MensagemDoGit.Resumir(resultado.Erro, resultado.Saida)}");
    }

    private async Task RecusarSeHaPastaNoLugarAsync(string raiz, string caminhoDoArquivo, CancellationToken cancelamento, string? destinoPermitido = null)
    {
        var noIndice = await ExecutarAsync(raiz, cancelamento, "--literal-pathspecs", "ls-files", "-z", "--", caminhoDoArquivo);
        GarantirSucesso(noIndice, $"conferir {caminhoDoArquivo}");
        var outrosNoIndice = noIndice.Saida.Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Any(entrada => !string.Equals(entrada, caminhoDoArquivo, StringComparison.Ordinal)
                && !string.Equals(entrada, destinoPermitido, StringComparison.Ordinal));
        var pasta = CaminhoNaPasta(raiz, caminhoDoArquivo);
        var outrosNaPasta = Directory.Exists(pasta)
            && (destinoPermitido is null || PastaTemOutrosItens(pasta, CaminhoNaPasta(raiz, destinoPermitido)));
        if (outrosNoIndice || outrosNaPasta)
        {
            throw new FalhaDeOperacaoException($"Há uma pasta {caminhoDoArquivo} com outros arquivos no lugar do arquivo do último commit. Mova ou descarte os arquivos dessa pasta antes. Nada foi alterado.");
        }
    }

    private static bool PastaTemOutrosItens(string pasta, string arquivoPermitido)
    {
        var alvo = Path.GetFullPath(arquivoPermitido);
        return Directory.EnumerateFileSystemEntries(pasta, "*", SearchOption.AllDirectories)
            .Select(Path.GetFullPath)
            .Any(item => !string.Equals(item, alvo, StringComparison.OrdinalIgnoreCase)
                && !alvo.StartsWith(item + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<string> LerImpressaoAsync(string raiz, AlteracaoNoGit alteracao, CancellationToken cancelamento = default)
    {
        string[] caminhos = alteracao.Tipo == TipoDeAlteracao.Renomeado && alteracao.CaminhoAnterior is { } anterior ? [anterior, alteracao.Caminho] : [alteracao.Caminho];
        var indice = await ExecutarAsync(raiz, cancelamento, ["--literal-pathspecs", "ls-files", "--stage", "--", .. caminhos]);
        GarantirSucesso(indice, $"conferir {alteracao.Caminho}");
        var conteudos = new List<string>();
        foreach (var relativo in caminhos)
        {
            conteudos.Add(await ImpressaoDoConteudoAsync(CaminhoNaPasta(raiz, relativo), cancelamento));
        }

        return $"{await LerCabecaAsync(raiz, cancelamento) ?? "sem commits"}|{indice.Saida}|{string.Join('|', conteudos)}";
    }

    private static async Task<string> ImpressaoDoConteudoAsync(string caminho, CancellationToken cancelamento)
    {
        try
        {
            if (Directory.Exists(caminho))
            {
                return "pasta:" + string.Join(',', Directory.EnumerateFileSystemEntries(caminho, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal));
            }

            if (!File.Exists(caminho))
            {
                return "ausente";
            }

            await using var arquivo = File.OpenRead(caminho);
            return Convert.ToHexString(await SHA256.HashDataAsync(arquivo, cancelamento));
        }
        catch (Exception falha) when (falha is IOException or UnauthorizedAccessException)
        {
            throw new FalhaDeOperacaoException($"Não foi possível ler {caminho}. {falha.Message}", falha);
        }
    }

    public async Task<IReadOnlyList<CommitDoHistorico>> LerHistoricoAsync(string raiz, int limite, CancellationToken cancelamento = default)
    {
        if ((await ExecutarAsync(raiz, cancelamento, "rev-parse", "--verify", "--quiet", "HEAD")).Codigo != 0)
        {
            return [];
        }

        var log = await ExecutarAsync(raiz, cancelamento, "log", $"-n{limite.ToString(CultureInfo.InvariantCulture)}", "--no-color", $"--format={InterpretadorDeHistorico.FormatoDoLog}");
        GarantirSucesso(log, "ler o histórico");
        return InterpretadorDeHistorico.Commits(log.Saida);
    }

    public async Task<DetalhesDoCommit> LerCommitAsync(string raiz, string hash, CancellationToken cancelamento = default)
    {
        var cabecalho = await ExecutarAsync(raiz, cancelamento, "show", "-s", "--no-color", "--format=%H%x1f%an%x1f%aI%x1f%B", hash, "--");
        GarantirSucesso(cabecalho, $"ler o commit {hash}");
        var campos = cabecalho.Saida.Split(InterpretadorDeHistorico.SeparadorDeCampos, 4);
        if (campos.Length < 4)
        {
            throw new FalhaDeOperacaoException($"Não foi possível ler o commit {hash}.");
        }

        var arquivos = await ExecutarAsync(raiz, cancelamento, "diff-tree", "--no-commit-id", "--root", "--diff-merges=first-parent", "-r", "-M", "--name-status", "-z", hash);
        GarantirSucesso(arquivos, $"ler os arquivos do commit {hash}");
        return new DetalhesDoCommit(
            campos[0],
            campos[3].TrimEnd(),
            campos[1],
            DateTimeOffset.Parse(campos[2], CultureInfo.InvariantCulture),
            InterpretadorDeHistorico.Arquivos(arquivos.Saida));
    }

    public async Task<DiferencaLegivel> ObterDiferencaNoCommitAsync(string raiz, string hash, AlteracaoNoGit arquivo, CancellationToken cancelamento = default)
    {
        string[] caminhos = arquivo.CaminhoAnterior is { } anterior ? [anterior, arquivo.Caminho] : [arquivo.Caminho];
        var diff = await ExecutarAsync(raiz, cancelamento, ["--literal-pathspecs", "show", "--format=", "--no-color", "--no-ext-diff", "-M", "--diff-merges=first-parent", hash, "--", .. caminhos]);
        GarantirSucesso(diff, $"ler as diferenças de {arquivo.Caminho} no commit");
        return DiferencaLegivel.DeDiffUnificado(diff.Saida);
    }

    public async Task<IReadOnlyList<BranchDoGit>> ListarBranchesAsync(string raiz, CancellationToken cancelamento = default)
    {
        var refs = await ExecutarAsync(raiz, cancelamento, "for-each-ref", $"--format={InterpretadorDeHistorico.FormatoDasBranches}", "refs/heads", "refs/remotes");
        GarantirSucesso(refs, "listar as branches");
        return InterpretadorDeHistorico.Branches(refs.Saida);
    }

    public async Task<string?> ValidarNomeDeBranchAsync(string raiz, string nome, CancellationToken cancelamento = default)
    {
        if (string.IsNullOrWhiteSpace(nome) || nome != nome.Trim() || nome.StartsWith('-')
            || (await ExecutarAsync(raiz, cancelamento, "check-ref-format", "--branch", nome)).Codigo != 0)
        {
            return $"\"{nome}\" não é um nome válido de branch. Use letras, números, hífen, barra e sublinhado, sem espaços.";
        }

        return (await ExecutarAsync(raiz, cancelamento, "rev-parse", "--verify", "--quiet", $"refs/heads/{nome}")).Codigo == 0
            ? $"Já existe uma branch chamada {nome}."
            : null;
    }

    public async Task TrocarDeBranchAsync(string raiz, BranchDoGit branch, CancellationToken cancelamento = default)
    {
        string[] comando;
        if (branch.Remota)
        {
            if ((await ExecutarAsync(raiz, cancelamento, "rev-parse", "--verify", "--quiet", $"refs/heads/{branch.NomeLocal}")).Codigo == 0)
            {
                throw new FalhaDeOperacaoException($"Já existe a branch local {branch.NomeLocal}. Escolha {branch.NomeLocal} na lista para trocar para ela.");
            }

            comando = ["switch", "--no-guess", "-c", branch.NomeLocal, "--track", branch.Nome];
        }
        else
        {
            comando = ["switch", "--no-guess", branch.Nome];
        }

        var resultado = await ExecutarAsync(raiz, null, prazoDeResposta, CancellationToken.None, comando);
        GarantirSucesso(resultado, $"trocar para a branch {branch.NomeLocal}");
    }

    public async Task CriarBranchAsync(string raiz, string nome, string? pontoDePartida, CancellationToken cancelamento = default)
    {
        string[] partida = pontoDePartida is null ? [] : [pontoDePartida];
        var resultado = await ExecutarAsync(raiz, null, prazoDeResposta, CancellationToken.None, ["switch", "--no-guess", "-c", nome, .. partida]);
        GarantirSucesso(resultado, $"criar a branch {nome}");
    }

    public async Task IrAoCommitAsync(string raiz, string hash, CancellationToken cancelamento = default)
    {
        var resultado = await ExecutarAsync(raiz, null, prazoDeResposta, CancellationToken.None, "switch", "--detach", hash);
        GarantirSucesso(resultado, $"fazer o checkout do commit {hash}");
    }

    public async Task<bool> MesclarAsync(string raiz, string branch, CancellationToken cancelamento = default)
    {
        await RecusarSeHaOperacaoEmAndamentoAsync(raiz, cancelamento);
        var resultado = await ExecutarAsync(raiz, null, prazoDeResposta, CancellationToken.None, "merge", "--no-edit", branch);
        return await TerminouOuParouEmConflitoAsync(raiz, resultado, "MERGE_HEAD", $"fazer o merge de {branch}");
    }

    public async Task<bool> ReverterCommitAsync(string raiz, string hash, CancellationToken cancelamento = default)
    {
        await RecusarSeHaOperacaoEmAndamentoAsync(raiz, cancelamento);
        var resultado = await ExecutarAsync(raiz, null, prazoDeResposta, CancellationToken.None, "revert", "--no-edit", hash);
        return await TerminouOuParouEmConflitoAsync(raiz, resultado, "REVERT_HEAD", $"reverter o commit {hash}");
    }

    public async Task<OperacaoInterrompida> AbortarAsync(string raiz, CancellationToken cancelamento = default)
    {
        foreach (var (marcador, operacao, comando) in new[]
        {
            ("MERGE_HEAD", OperacaoInterrompida.Merge, "merge"),
            ("REVERT_HEAD", OperacaoInterrompida.Revert, "revert"),
        })
        {
            if (!await OperacaoEmAndamentoAsync(raiz, marcador, cancelamento))
            {
                continue;
            }

            var resultado = await ExecutarAsync(raiz, null, prazoDeResposta, CancellationToken.None, comando, "--abort");
            GarantirSucesso(resultado, $"abortar o {comando}");
            return operacao;
        }

        return OperacaoInterrompida.Nenhuma;
    }

    private async Task RecusarSeHaOperacaoEmAndamentoAsync(string raiz, CancellationToken cancelamento)
    {
        foreach (var (marcador, operacao) in new[] { ("MERGE_HEAD", "um merge"), ("REVERT_HEAD", "um revert") })
        {
            if (await OperacaoEmAndamentoAsync(raiz, marcador, cancelamento))
            {
                throw new FalhaDeOperacaoException($"Há {operacao} em andamento. Conclua o commit dele ou use Abortar merge ou revert, em Funções, antes de começar outro.");
            }
        }
    }

    private async Task<bool> TerminouOuParouEmConflitoAsync(string raiz, (int Codigo, string Saida, string Erro) resultado, string marcador, string acao)
    {
        if (resultado.Codigo == 0)
        {
            return true;
        }

        if (await OperacaoEmAndamentoAsync(raiz, marcador, CancellationToken.None))
        {
            return false;
        }

        GarantirSucesso(resultado, acao);
        return true;
    }

    private async Task<bool> OperacaoEmAndamentoAsync(string raiz, string marcador, CancellationToken cancelamento)
    {
        var caminho = await ExecutarAsync(raiz, cancelamento, "rev-parse", "--git-path", marcador);
        GarantirSucesso(caminho, "conferir a operação em andamento");
        return File.Exists(Path.GetFullPath(Path.Combine(raiz, caminho.Saida.Trim())));
    }
}
