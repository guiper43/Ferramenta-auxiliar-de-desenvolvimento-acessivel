using System.Collections.ObjectModel;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AuxiliarDesenvolvimento.App.ViewModels;

public enum SecaoDoGit
{
    Alteracoes,
    Preparadas,
    Historico,
    Funcoes,
}

public sealed partial class GitViewModel
{
    public const int LimiteDoHistorico = 300;
    public const string AvisoSemAlteracoes = "Ainda não há arquivos alterados por aqui. Quando você criar, editar ou excluir um arquivo do repositório, ele aparece nesta lista.";
    public const string AvisoSemPreparadas = "Ainda não há arquivos preparados para o commit. Em Alterações, Ctrl+1, Espaço prepara o arquivo selecionado.";
    private const string ConflitoParaResolver = "Resolva os arquivos em Alterações, Ctrl+1, prepare-os e faça o commit em Preparadas, Ctrl+2, ou use Abortar merge ou revert em Funções, Ctrl+4.";
    private int versaoDoHistorico;
    private int versaoDosDetalhes;
    private int versaoDasBranches;
    private string? commitDosArquivos;
    private bool historicoLido;
    private bool branchesLidas;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EmAlteracoes), nameof(EmPreparadas), nameof(EmHistorico), nameof(EmFuncoes))]
    private SecaoDoGit secao;

    [ObservableProperty]
    private bool semVerificacao;

    [ObservableProperty]
    private CommitDoHistorico? commitSelecionado;

    [ObservableProperty]
    private string detalhesDoCommit = string.Empty;

    [ObservableProperty]
    private AlteracaoItemViewModel? arquivoDoCommitSelecionado;

    [ObservableProperty]
    private BranchDoGit? branchSelecionada;

    public event EventHandler<SecaoDoGit>? SecaoSolicitada;

    public bool EmAlteracoes => Secao == SecaoDoGit.Alteracoes;

    public bool EmPreparadas => Secao == SecaoDoGit.Preparadas;

    public bool EmHistorico => Secao == SecaoDoGit.Historico;

    public bool EmFuncoes => Secao == SecaoDoGit.Funcoes;

    public ObservableCollection<CommitDoHistorico> Historico { get; } = [];

    public ObservableCollection<AlteracaoItemViewModel> ArquivosDoCommit { get; } = [];

    public ObservableCollection<BranchDoGit> Branches { get; } = [];

    public bool MostrarAvisoSemAlteracoes => situacao is not null && NaoPreparadas.Count == 0;

    public bool MostrarAvisoSemPreparadas => situacao is not null && Preparadas.Count == 0;

    public string NomeDoHistorico => Historico.Count switch
    {
        0 when !historicoLido => "Histórico, carregando",
        0 => "Histórico: ainda não há commits neste repositório.",
        1 => "Histórico, 1 commit",
        LimiteDoHistorico => $"Histórico, os {LimiteDoHistorico} commits mais recentes",
        var total => $"Histórico, {total} commits",
    };

    public string NomeDosArquivosDoCommit => CommitSelecionado is { } commit
        ? $"Arquivos do commit {commit.HashAbreviado}, {ArquivosDoCommit.Count}"
        : "Arquivos do commit";

    public string NomeDasBranches => branchesLidas ? $"Branches, {Branches.Count}" : "Branches, carregando";

    public void MostrarSecao(SecaoDoGit nova, bool anunciar = false)
    {
        Secao = nova;
        _ = AtualizarAsync(anunciar);
    }

    private void AtualizarSecaoVisivel()
    {
        if (Secao == SecaoDoGit.Funcoes) _ = Acompanhar(AtualizarStashesAsync());
        if (Secao == SecaoDoGit.Historico)
        {
            _ = Acompanhar(AtualizarHistoricoAsync());
        }

        if (Secao is SecaoDoGit.Historico or SecaoDoGit.Funcoes)
        {
            _ = Acompanhar(AtualizarBranchesAsync());
        }
    }

    private void LimparSecoes()
    {
        versaoDosStashes++;
        Stashes.Clear();
        StashSelecionado = null;
        NomeDosStashes = "Stashes, carregando";
        versaoDoHistorico++;
        versaoDosDetalhes++;
        versaoDasBranches++;
        historicoLido = false;
        branchesLidas = false;
        Historico.Clear();
        CommitSelecionado = null;
        Branches.Clear();
        BranchSelecionada = null;
        SubstituirArquivosDoCommit(null, []);
        DetalhesDoCommit = string.Empty;
        OnPropertyChanged(nameof(NomeDoHistorico));
        OnPropertyChanged(nameof(NomeDasBranches));
    }

    private void AvisarListasVazias()
    {
        OnPropertyChanged(nameof(NomeDasPreparadas));
        OnPropertyChanged(nameof(NomeDasNaoPreparadas));
        OnPropertyChanged(nameof(MostrarAvisoSemAlteracoes));
        OnPropertyChanged(nameof(MostrarAvisoSemPreparadas));
    }

    private async Task AtualizarHistoricoAsync()
    {
        if (ContextoAtual() is not { } contexto)
        {
            return;
        }

        var (ambienteDaLeitura, repositorio, cancelamento) = contexto;
        var leitura = ++versaoDoHistorico;
        try
        {
            var commits = await git.LerHistoricoAsync(repositorio.CaminhoLocal, LimiteDoHistorico, cancelamento);
            if (leitura != versaoDoHistorico || !AmbienteContinua(ambienteDaLeitura))
            {
                return;
            }

            var primeiraLeitura = !historicoLido;
            historicoLido = true;
            if (Historico.Select(Identidade).SequenceEqual(commits.Select(Identidade)))
            {
                if (primeiraLeitura)
                {
                    OnPropertyChanged(nameof(NomeDoHistorico));
                }

                return;
            }

            var selecionado = CommitSelecionado;
            var indice = selecionado is null ? 0 : Historico.IndexOf(selecionado);
            Historico.Clear();
            foreach (var commit in commits)
            {
                Historico.Add(commit);
            }

            CommitSelecionado = Historico.FirstOrDefault(commit => commit.Hash == selecionado?.Hash)
                ?? (Historico.Count == 0 ? null : Historico[Math.Clamp(indice, 0, Historico.Count - 1)]);
            OnPropertyChanged(nameof(NomeDoHistorico));
            AvisarListasAtualizadas();
        }
        catch (OperationCanceledException)
        {
        }
        catch (FalhaDeOperacaoException falha)
        {
            GuardarSeOGitContinua(falha);
            if (leitura == versaoDoHistorico && AmbienteContinua(ambienteDaLeitura))
            {
                notificador.Informar(falha.Message);
            }
        }
    }

    private static (string Hash, string Descricao) Identidade(CommitDoHistorico commit) => (commit.Hash, commit.Descricao);

    private async Task AtualizarBranchesAsync()
    {
        if (ContextoAtual() is not { } contexto)
        {
            return;
        }

        var (ambienteDaLeitura, repositorio, cancelamento) = contexto;
        var leitura = ++versaoDasBranches;
        try
        {
            var branches = await git.ListarBranchesAsync(repositorio.CaminhoLocal, cancelamento);
            if (leitura != versaoDasBranches || !AmbienteContinua(ambienteDaLeitura))
            {
                return;
            }

            var primeiraLeitura = !branchesLidas;
            branchesLidas = true;
            if (Branches.SequenceEqual(branches))
            {
                if (primeiraLeitura)
                {
                    OnPropertyChanged(nameof(NomeDasBranches));
                }

                return;
            }

            var selecionada = BranchSelecionada;
            var indice = selecionada is null ? 0 : Branches.IndexOf(selecionada);
            Branches.Clear();
            foreach (var branch in branches)
            {
                Branches.Add(branch);
            }

            BranchSelecionada = Branches.FirstOrDefault(branch => branch.Nome == selecionada?.Nome && branch.Remota == selecionada.Remota)
                ?? (Branches.Count == 0 ? null : Branches[Math.Clamp(indice, 0, Branches.Count - 1)]);
            OnPropertyChanged(nameof(NomeDasBranches));
            AvisarListasAtualizadas();
        }
        catch (OperationCanceledException)
        {
        }
        catch (FalhaDeOperacaoException falha)
        {
            GuardarSeOGitContinua(falha);
            if (leitura == versaoDasBranches && AmbienteContinua(ambienteDaLeitura))
            {
                notificador.Informar(falha.Message);
            }
        }
    }

    partial void OnCommitSelecionadoChanged(CommitDoHistorico? value)
    {
        OnPropertyChanged(nameof(NomeDosArquivosDoCommit));
        _ = Acompanhar(CarregarDetalhesAsync(value));
    }

    private async Task CarregarDetalhesAsync(CommitDoHistorico? commit)
    {
        var leitura = ++versaoDosDetalhes;
        SubstituirArquivosDoCommit(null, []);
        if (commit is null)
        {
            DetalhesDoCommit = string.Empty;
            return;
        }

        DetalhesDoCommit = "Carregando os detalhes do commit.";

        if (ContextoAtual() is not { } contexto)
        {
            return;
        }

        var (ambienteDaLeitura, repositorio, cancelamento) = contexto;
        try
        {
            var detalhes = await git.LerCommitAsync(repositorio.CaminhoLocal, commit.Hash, cancelamento);
            if (leitura != versaoDosDetalhes || !AmbienteContinua(ambienteDaLeitura))
            {
                return;
            }

            DetalhesDoCommit = Descrever(detalhes);
            SubstituirArquivosDoCommit(commit.Hash, detalhes.Arquivos);
        }
        catch (OperationCanceledException)
        {
        }
        catch (FalhaDeOperacaoException falha)
        {
            GuardarSeOGitContinua(falha);
            if (leitura == versaoDosDetalhes && AmbienteContinua(ambienteDaLeitura))
            {
                DetalhesDoCommit = falha.Message;
            }
        }
    }

    private static string Descrever(DetalhesDoCommit detalhes)
    {
        var arquivos = detalhes.Arquivos.Count == 1 ? "1 arquivo alterado." : $"{detalhes.Arquivos.Count} arquivos alterados.";
        return $"{detalhes.Mensagem}{Environment.NewLine}{Environment.NewLine}Autor: {detalhes.Autor}, {detalhes.Data.ToLocalTime():dd/MM/yyyy HH:mm}. Commit {detalhes.Hash}. {arquivos}";
    }

    private void SubstituirArquivosDoCommit(string? hash, IReadOnlyList<AlteracaoNoGit> arquivos)
    {
        commitDosArquivos = hash;
        ArquivosDoCommit.Clear();
        foreach (var arquivo in arquivos)
        {
            ArquivosDoCommit.Add(new AlteracaoItemViewModel(arquivo));
        }

        ArquivoDoCommitSelecionado = ArquivosDoCommit.FirstOrDefault();
        OnPropertyChanged(nameof(NomeDosArquivosDoCommit));
        AvisarListasAtualizadas();
    }

    private void AvisarListasAtualizadas() => ListasAtualizadas?.Invoke(this, EventArgs.Empty);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task VerDiferencaNoCommitAsync(AlteracaoItemViewModel? item) => Acompanhar(MostrarDiferencaNoCommitAsync(item));

    private async Task MostrarDiferencaNoCommitAsync(AlteracaoItemViewModel? item)
    {
        if (item is null || commitDosArquivos is not { } hash || !ArquivosDoCommit.Contains(item))
        {
            notificador.Informar("Selecione um arquivo do commit.");
            return;
        }

        if (ContextoAtual() is not { } contexto)
        {
            return;
        }

        var (ambienteDaLeitura, repositorio, cancelamento) = contexto;
        var pedido = ++pedidoDeDiferencas;
        var podeMostrar = IniciarPedidoDeDiferencas();
        try
        {
            var diferenca = await git.ObterDiferencaNoCommitAsync(repositorio.CaminhoLocal, hash, item.Alteracao, cancelamento);
            if (pedido == pedidoDeDiferencas && AmbienteContinua(ambienteDaLeitura) && podeMostrar())
            {
                dialogos.MostrarDiferencas($"Diferenças de {item.Alteracao.Nome} no commit {hash[..Math.Min(7, hash.Length)]}", diferenca);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (FalhaDeOperacaoException falha)
        {
            GuardarSeOGitContinua(falha);
            if (pedido == pedidoDeDiferencas && AmbienteContinua(ambienteDaLeitura))
            {
                notificador.Informar(falha.Message);
            }
        }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task FazerCheckoutDoCommitAsync()
    {
        if (CommitSelecionado is not { } commit)
        {
            return AvisarSemCommit();
        }

        if (AvisarSeOcupado())
        {
            return Task.CompletedTask;
        }

        var escolha = dialogos.Escolher(
            "Checkout do commit",
            $"Checkout de {commit.HashAbreviado}, {commit.Resumo}. No Git, ir a um commit sem branch deixa o HEAD destacado, e os commits feitos ali ficam fora de qualquer branch. Como prefere fazer?",
            ["Criar uma branch neste commit e trocar para ela", "Ir ao commit sem criar branch, só para consultar (HEAD destacado)"]);
        switch (escolha)
        {
            case 0:
                return PedirNomeDeBranch($"commit-{commit.HashAbreviado}", $"A branch nova começa no commit {commit.HashAbreviado}, {commit.Resumo}.") is { } nome
                    ? CriarBranchAsync(nome, commit)
                    : Cancelar("Checkout cancelado.");
            case 1:
                return ExecutarAsync("checkout", async (raiz, _) =>
                {
                    await git.IrAoCommitAsync(raiz, commit.Hash);
                    return $"HEAD destacado no commit {commit.HashAbreviado}. Para voltar, troque de branch em Funções, Ctrl+4.";
                });
            default:
                return Cancelar("Checkout cancelado.");
        }
    }

    [RelayCommand]
    private void AlterarUltimoCommitPeloHistorico()
    {
        if (situacao is not { SemCommits: false } atual)
        {
            notificador.Informar("Ainda não há commit para alterar.");
            return;
        }

        if (CommitSelecionado is { } commit && commit.Hash != atual.Commit)
        {
            notificador.Informar($"Só o último commit pode ser alterado. Selecione {atual.CommitAbreviado}, o primeiro da lista.");
            return;
        }

        MostrarSecao(SecaoDoGit.Preparadas);
        AlterarUltimoCommit = true;
        FocoNaMensagemSolicitado?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ReverterCommitAsync()
    {
        if (CommitSelecionado is not { } commit)
        {
            return AvisarSemCommit();
        }

        if (AvisarSeOcupado())
        {
            return Task.CompletedTask;
        }

        if (commit.EhMerge)
        {
            notificador.Informar("Reverter um commit de merge não é feito pelo FADDA, porque é preciso escolher qual lado manter.");
            return Task.CompletedTask;
        }

        if (!dialogos.Confirmar("Reverter commit", $"Reverter o commit {commit.HashAbreviado}, {commit.Resumo}? O Git cria um commit novo que desfaz as alterações dele, sem reescrever o histórico."))
        {
            return Cancelar("Revert cancelado.");
        }

        var cabecaConfirmada = situacao?.Commit;
        return ExecutarAsync("revert", async (raiz, cancelamento) =>
        {
            if ((await git.ObterSituacaoAsync(raiz, cancelamento)).Commit != cabecaConfirmada)
            {
                throw new FalhaDeOperacaoException("O último commit mudou desde a confirmação, e o revert não foi feito. Confira o histórico e tente de novo.");
            }

            return await git.ReverterCommitAsync(raiz, commit.Hash)
                ? $"Commit {commit.HashAbreviado} revertido com um commit novo."
                : $"O revert de {commit.HashAbreviado} parou em conflito. {ConflitoParaResolver}";
        });
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task TrocarDeBranchAsync(BranchDoGit? branch)
    {
        if (branch is null)
        {
            return AvisarSemBranch();
        }

        if (branch.Atual)
        {
            notificador.Informar($"{branch.Nome} já é a branch atual.");
            return Task.CompletedTask;
        }

        return ExecutarAsync("troca de branch", async (raiz, _) =>
        {
            await git.TrocarDeBranchAsync(raiz, branch);
            return branch.Remota ? $"Branch {branch.NomeLocal} criada a partir de {branch.Nome} e ativa." : $"Branch {branch.Nome} ativa.";
        },
        anunciarSituacao: true);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task CriarBranchAsync()
    {
        if (AvisarSeOcupado())
        {
            return Task.CompletedTask;
        }

        return PedirNomeDeBranch(string.Empty, "A branch nova começa no commit atual e leva junto as alterações ainda sem commit.") is { } nome
            ? CriarBranchAsync(nome, null)
            : Cancelar("Criação de branch cancelada.");
    }

    private string? PedirNomeDeBranch(string sugestao, string explicacao)
    {
        var existentes = Branches.Where(branch => !branch.Remota).Select(branch => branch.Nome).ToList();
        return dialogos.PedirTexto("Nova branch", explicacao, "_Nome da branch:", sugestao, nome => NomeDeBranch.Validar(nome, existentes));
    }

    private Task CriarBranchAsync(string nome, CommitDoHistorico? partida) =>
        ExecutarAsync("criação de branch", async (raiz, cancelamento) =>
        {
            if (await git.ValidarNomeDeBranchAsync(raiz, nome, cancelamento) is { } problema)
            {
                throw new FalhaDeOperacaoException(problema);
            }

            await git.CriarBranchAsync(raiz, nome, partida?.Hash);
            return partida is null ? $"Branch {nome} criada e ativa." : $"Branch {nome} criada no commit {partida.HashAbreviado} e ativa.";
        },
        anunciarSituacao: true);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task MesclarAsync(BranchDoGit? branch)
    {
        if (branch is null)
        {
            return AvisarSemBranch();
        }

        if (AvisarSeOcupado())
        {
            return Task.CompletedTask;
        }

        if (situacao?.Branch is not { } atual)
        {
            notificador.Informar("Não há branch ativa para receber o merge. Troque para uma branch antes.");
            return Task.CompletedTask;
        }

        if (branch.Atual || (!branch.Remota && branch.Nome == atual))
        {
            notificador.Informar($"{branch.Nome} é a branch atual. Escolha outra branch para o merge.");
            return Task.CompletedTask;
        }

        if (!dialogos.Confirmar("Merge", $"Fazer o merge de {branch.Nome} na branch atual, {atual}?"))
        {
            return Cancelar("Merge cancelado.");
        }

        return ExecutarAsync("merge", async (raiz, cancelamento) =>
        {
            if ((await git.ObterSituacaoAsync(raiz, cancelamento)).Branch != atual)
            {
                throw new FalhaDeOperacaoException($"A branch atual deixou de ser {atual} desde a confirmação, e o merge não foi feito. Confira a branch e tente de novo.");
            }

            return await git.MesclarAsync(raiz, branch.Nome)
                ? $"Merge de {branch.Nome} em {atual} concluído."
                : $"O merge de {branch.Nome} parou em conflito. {ConflitoParaResolver}";
        },
        anunciarSituacao: true);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task AbortarAsync()
    {
        if (AvisarSeOcupado())
        {
            return Task.CompletedTask;
        }

        if (!dialogos.Confirmar("Abortar merge ou revert", "Abortar o merge ou o revert em andamento? Os arquivos voltam ao estado de antes da operação, e as resoluções de conflito feitas até aqui se perdem."))
        {
            return Cancelar("Nada foi abortado.");
        }

        return ExecutarAsync("abandono da operação", async (raiz, cancelamento) => await git.AbortarAsync(raiz, cancelamento) switch
        {
            OperacaoInterrompida.Merge => "Merge abortado.",
            OperacaoInterrompida.Revert => "Revert abortado.",
            _ => "Não há merge nem revert em andamento.",
        });
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task DescartarEscolhendoAsync()
    {
        if (AvisarSeOcupado())
        {
            return Task.CompletedTask;
        }

        var alteracoes = Preparadas.Concat(NaoPreparadas).DistinctBy(item => item.Alteracao.Caminho).ToList();
        if (alteracoes.Count == 0)
        {
            notificador.Informar("Não há alterações para descartar.");
            return Task.CompletedTask;
        }

        var escolha = dialogos.Escolher(
            "Descartar alterações",
            "Escolha o arquivo que volta ao último commit. O FADDA pede confirmação antes de descartar.",
            alteracoes.Select(item => item.DescricaoAcessivel.Replace("_", "__", StringComparison.Ordinal)).ToList());
        return escolha is { } indice ? DescartarAsync(alteracoes[indice]) : Cancelar("Descarte cancelado.");
    }

    private Task Cancelar(string mensagem)
    {
        notificador.Informar(mensagem);
        return Task.CompletedTask;
    }

    private Task AvisarSemCommit() => Cancelar("Selecione um commit no histórico.");

    private Task AvisarSemBranch() => Cancelar("Selecione uma branch na lista.");
}
