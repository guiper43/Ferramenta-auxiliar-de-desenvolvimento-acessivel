using System.Collections.ObjectModel;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.App.Servicos;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed partial class GitViewModel(
    IControleDeVersao git,
    CadastroDeRepositorios cadastro,
    IDialogos dialogos,
    Notificador notificador) : ObservableObject, IDisposable
{
    private const string SituacaoInicial = "Carregando as alterações do Git.";
    private readonly Dictionary<Guid, (string Texto, string? Commit)> rascunhos = [];
    private AmbienteDoRepositorio? ambiente;
    private AmbienteDoRepositorio? aberto;
    private EspacoDeTrabalho? espaco;
    private CancellationTokenSource? cancelamentoDoAmbiente;
    private Task operacaoAtual = Task.CompletedTask;
    private SituacaoDoGit? situacao;
    private string? mensagemCarregadaDoUltimoCommit;
    private string? commitDaMensagemCarregada;
    private bool carregandoMensagemDoUltimoCommit;
    private int versaoDaLeitura;
    private int pedidoDeDiferencas;
    private bool confirmandoDescarte;
    private const int LimiteDeDescartesDesfaziveis = 20;
    private readonly List<DescarteDesfazivel> descartesDesfaziveis = [];

    private sealed record DescarteDesfazivel(Guid IdDoRepositorio, AlteracaoNoGit Alteracao, CopiaDoDescarte Copia, string ImpressaoDepois, bool PreservarRecuperacao = false);
    private FalhaDeOperacaoException? falhaAoInterromper;
    private readonly List<GitAindaEmExecucaoException> gitAindaEmExecucao = [];
    private readonly HashSet<Task> leiturasEmAndamento = [];

    [ObservableProperty]
    private string mensagemDoCommit = string.Empty;

    [ObservableProperty]
    private bool alterarUltimoCommit;

    [ObservableProperty]
    private string situacaoDaBranch = SituacaoInicial;

    [ObservableProperty]
    private string? operacaoEmAndamento;

    private bool operacaoCancelavel;

    [ObservableProperty]
    private AlteracaoItemViewModel? preparadaSelecionada;

    [ObservableProperty]
    private AlteracaoItemViewModel? naoPreparadaSelecionada;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NomeDasPreparadas), nameof(NomeDasNaoPreparadas))]
    private int versaoDasListas;

    public event EventHandler? ListasAtualizadas;

    public event EventHandler? FocoNaMensagemSolicitado;

    public event EventHandler<string>? AberturaDeArquivoSolicitada;

    public ObservableCollection<AlteracaoItemViewModel> Preparadas { get; } = [];

    public ObservableCollection<RepositorioDoGitItemViewModel> Repositorios { get; } = [];

    [ObservableProperty]
    private bool ehPacote;

    [ObservableProperty]
    private RepositorioDoGitItemViewModel? repositorioSelecionado;

    public ObservableCollection<AlteracaoItemViewModel> NaoPreparadas { get; } = [];

    public string NomeDasPreparadas => situacao is null
        ? "Preparadas, carregando"
        : Preparadas.Count == 0 ? $"Preparadas: {AvisoSemPreparadas}" : $"Preparadas, {Arquivos(Preparadas.Count)}";

    public string NomeDasNaoPreparadas => situacao is null
        ? "Alterações, carregando"
        : NaoPreparadas.Count == 0 ? $"Alterações: {AvisoSemAlteracoes}" : $"Alterações, {Arquivos(NaoPreparadas.Count)}";

    private static string Arquivos(int quantidade) => quantidade == 1 ? "1 arquivo" : $"{quantidade} arquivos";

    public SituacaoDoGit? Situacao => situacao;

    public Func<Func<bool>> IniciarPedidoDeDiferencas { get; set; } = () => () => true;

    public string? OperacaoCancelavelEmAndamento => operacaoCancelavel ? OperacaoEmAndamento : null;

    public void Exibir(AmbienteDoRepositorio? novo)
    {
        if (ambiente is { } anterior)
        {
            GuardarRascunho(anterior.IdDoRepositorio);
        }

        cancelamentoDoAmbiente?.Cancel();
        cancelamentoDoAmbiente = novo is null ? null : new CancellationTokenSource();
        aberto = novo;
        espaco = novo is null ? null : cadastro.EspacoDe(novo.IdDoRepositorio);
        Repositorios.Clear();
        EhPacote = espaco is { EhPacote: true };
        if (espaco is { EhPacote: true } pacote)
        {
            foreach (var membro in pacote.Repositorios)
            {
                Repositorios.Add(new RepositorioDoGitItemViewModel(membro.Repositorio.Id, membro.Nome, membro.Prefixo));
            }

            var inicial = Repositorios.FirstOrDefault(item => item.Id == pacote.Aberto.IdDoAtivo) ?? Repositorios.FirstOrDefault();
            trocandoRepositorio = true;
            RepositorioSelecionado = inicial;
            trocandoRepositorio = false;
            MostrarRepositorio(inicial is null ? null : new AmbienteDoRepositorio(inicial.Id));
            _ = Acompanhar(AtualizarResumosAsync());
            return;
        }

        RepositorioSelecionado = null;
        MostrarRepositorio(novo);
    }

    private bool trocandoRepositorio;

    partial void OnRepositorioSelecionadoChanged(RepositorioDoGitItemViewModel? value)
    {
        if (trocandoRepositorio || value is null || aberto is null || value.Id == ambiente?.IdDoRepositorio)
        {
            return;
        }

        if (ambiente is { } anterior)
        {
            GuardarRascunho(anterior.IdDoRepositorio);
        }

        MostrarRepositorio(new AmbienteDoRepositorio(value.Id));
    }

    private void MostrarRepositorio(AmbienteDoRepositorio? mostrado)
    {
        ambiente = mostrado;
        situacao = null;
        versaoDaLeitura++;
        pedidoDeDiferencas++;
        mensagemCarregadaDoUltimoCommit = null;
        commitDaMensagemCarregada = null;
        AlterarUltimoCommit = false;
        var rascunho = mostrado is not null && rascunhos.TryGetValue(mostrado.IdDoRepositorio, out var guardado) ? guardado : (Texto: string.Empty, Commit: (string?)null);
        MensagemDoCommit = rascunho.Texto;
        commitDaMensagemCarregada = rascunho.Commit;
        SituacaoDaBranch = SituacaoInicial;
        SemVerificacao = false;
        SubstituirListas([], []);
        AvisarListasVazias();
        LimparSecoes();
        if (mostrado is not null)
        {
            _ = AtualizarAsync(anunciar: false);
        }
    }

    private async Task AtualizarResumosAsync()
    {
        if (aberto is not { Fechando: false } abertoDaLeitura || cancelamentoDoAmbiente is not { } cancelamento)
        {
            return;
        }

        var itens = Repositorios.ToList();
        foreach (var item in itens)
        {
            if (item.Id == ambiente?.IdDoRepositorio || cadastro.Buscar(item.Id) is not { } membro)
            {
                continue;
            }

            try
            {
                var lida = await git.ObterSituacaoAsync(membro.CaminhoLocal, cancelamento.Token);
                if (!ReferenceEquals(aberto, abertoDaLeitura))
                {
                    return;
                }

                item.Resumo = Resumir(lida);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (FalhaDeOperacaoException falha)
            {
                GuardarSeOGitContinua(falha);
                if (ReferenceEquals(aberto, abertoDaLeitura))
                {
                    item.Resumo = falha.Message;
                }
            }
        }
    }

    private static string Resumir(SituacaoDoGit lida) =>
        $"{lida.ResumoDasAlteracoes} {(lida.Branch is { } branch ? $"Branch {branch}." : $"HEAD destacado no commit {lida.CommitAbreviado}.")}";

    private RepositorioDoGitItemViewModel? ItemDe(Guid id) => Repositorios.FirstOrDefault(item => item.Id == id);

    public async Task CancelarEAguardarAsync()
    {
        var cancelamento = cancelamentoDoAmbiente;
        cancelamento?.Cancel();
        Task[] pendentes;
        lock (leiturasEmAndamento)
        {
            pendentes = [operacaoAtual, .. leiturasEmAndamento];
        }

        try
        {
            await Task.WhenAll(pendentes);
        }
        catch (OperationCanceledException)
        {
        }

        if (ambiente is not null && ReferenceEquals(cancelamentoDoAmbiente, cancelamento))
        {
            cancelamentoDoAmbiente = new CancellationTokenSource();
            if (aberto is { Fechando: false })
            {
                _ = AtualizarAsync(anunciar: false);
            }
        }

        lock (gitAindaEmExecucao)
        {
            var ativos = gitAindaEmExecucao
                .SelectMany(falha => falha.Processos)
                .Distinct()
                .Where(processo => processo.Continua())
                .ToList();
            gitAindaEmExecucao.Clear();
            if (ativos.Count > 0)
            {
                var aviso = new GitAindaEmExecucaoException($"O Git ainda está em execução (PID {string.Join(", ", ativos.Select(processo => processo.Id))}). Encerre-o pelo Gerenciador de Tarefas e tente de novo.", ativos);
                gitAindaEmExecucao.Add(aviso);
                throw aviso;
            }
        }

        if (falhaAoInterromper is { } falhaGenerica)
        {
            falhaAoInterromper = null;
            throw falhaGenerica;
        }
    }

    private Task Acompanhar(Task leitura)
    {
        lock (leiturasEmAndamento)
        {
            leiturasEmAndamento.Add(leitura);
        }

        _ = RetirarAoTerminarAsync(leitura);
        return leitura;
    }

    private async Task RetirarAoTerminarAsync(Task leitura)
    {
        try
        {
            await leitura;
        }
        catch (Exception)
        {
        }

        lock (leiturasEmAndamento)
        {
            leiturasEmAndamento.Remove(leitura);
        }
    }

    public void InvalidarDiferencasPendentes() => pedidoDeDiferencas++;

    private void GuardarSeOGitContinua(FalhaDeOperacaoException falha)
    {
        if (falha is GitAindaEmExecucaoException emExecucao)
        {
            lock (gitAindaEmExecucao)
            {
                gitAindaEmExecucao.Add(emExecucao);
            }
        }
    }

    public Task AtualizarAsync(bool anunciar)
    {
        if (anunciar && EhPacote)
        {
            _ = Acompanhar(AtualizarResumosAsync());
        }

        AtualizarSecaoVisivel();
        return Acompanhar(AtualizarSituacaoAsync(anunciar));
    }

    private async Task AtualizarSituacaoAsync(bool anunciar)
    {
        if (ContextoAtual() is not { } contexto)
        {
            return;
        }

        var (ambienteDaLeitura, repositorio, cancelamento) = contexto;

        var leitura = ++versaoDaLeitura;
        try
        {
            var nova = await git.ObterSituacaoAsync(repositorio.CaminhoLocal, cancelamento);
            if (leitura != versaoDaLeitura || !AmbienteContinua(ambienteDaLeitura))
            {
                return;
            }

            Aplicar(nova);
            if (ItemDe(repositorio.Id) is { } item)
            {
                item.Resumo = Resumir(nova);
            }

            if (anunciar)
            {
                var nome = EhPacote ? $"{repositorio.NomeOriginal}: " : string.Empty;
                notificador.Informar($"{nome}{nova.ResumoDasAlteracoes} {nova.DescricaoDaBranch}");
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (FalhaDeOperacaoException falha)
        {
            GuardarSeOGitContinua(falha);
            if (leitura == versaoDaLeitura && AmbienteContinua(ambienteDaLeitura))
            {
                SituacaoDaBranch = falha.Message;
                if (anunciar)
                {
                    notificador.Informar(falha.Message);
                }
            }
        }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task AtualizarAsync() => AtualizarAsync(anunciar: true);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task PrepararAsync(AlteracaoItemViewModel? item) =>
        item is null
            ? AvisarSemSelecao()
            : ExecutarAsync("preparação", async (raiz, cancelamento) =>
            {
                await git.PrepararAsync(raiz, [item.Alteracao], cancelamento);
                return $"{item.Alteracao.Nome} preparado para o commit.";
            });

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task RemoverDaPreparacaoAsync(AlteracaoItemViewModel? item) =>
        item is null
            ? AvisarSemSelecao()
            : ExecutarAsync("remoção da preparação", async (raiz, cancelamento) =>
            {
                await git.RemoverDaPreparacaoAsync(raiz, [item.Alteracao], situacao?.SemCommits == true, cancelamento);
                return $"{item.Alteracao.Nome} removido da preparação.";
            });

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task AlternarPreparacaoAsync(AlteracaoItemViewModel? item) =>
        item?.Alteracao.Area == AreaDaAlteracao.Preparada ? RemoverDaPreparacaoAsync(item) : PrepararAsync(item);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task PrepararTodasAsync()
    {
        if (NaoPreparadas.Count == 0)
        {
            notificador.Informar("Não há alterações a preparar.");
            return Task.CompletedTask;
        }

        return ExecutarAsync("preparação", async (raiz, cancelamento) =>
        {
            var total = NaoPreparadas.Count;
            await git.PrepararAsync(raiz, null, cancelamento);
            return total == 1 ? "1 alteração preparada para o commit." : $"{total} alterações preparadas para o commit.";
        });
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task RemoverTodasDaPreparacaoAsync()
    {
        if (Preparadas.Count == 0)
        {
            notificador.Informar("Não há alterações preparadas.");
            return Task.CompletedTask;
        }

        return ExecutarAsync("remoção da preparação", async (raiz, cancelamento) =>
        {
            var total = Preparadas.Count;
            await git.RemoverDaPreparacaoAsync(raiz, null, situacao?.SemCommits == true, cancelamento);
            return total == 1 ? "1 alteração removida da preparação." : $"{total} alterações removidas da preparação.";
        });
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task DescartarAsync(AlteracaoItemViewModel? item)
    {
        if (item is null)
        {
            return AvisarSemSelecao();
        }

        if (AvisarSeOcupado())
        {
            return Task.CompletedTask;
        }

        var caminho = item.Alteracao.Caminho;
        var nome = item.Alteracao.Nome;
        var preparada = Preparadas.FirstOrDefault(outro => outro.Alteracao.Caminho == caminho)?.Alteracao;
        var naoPreparada = NaoPreparadas.FirstOrDefault(outro => outro.Alteracao.Caminho == caminho)?.Alteracao;
        var alvo = preparada ?? naoPreparada ?? item.Alteracao;
        if (preparada?.Tipo == TipoDeAlteracao.EmConflito || naoPreparada?.Tipo == TipoDeAlteracao.EmConflito)
        {
            notificador.Informar($"{nome} está em conflito. Resolva o conflito no editor e prepare o arquivo, ou aborte o merge em Funções, Ctrl+4.");
            return Task.CompletedTask;
        }

        var pergunta = alvo.Tipo switch
        {
            TipoDeAlteracao.NaoRastreado => $"Enviar o arquivo não rastreado {caminho} para a Lixeira? Ele nunca entrou em um commit.",
            TipoDeAlteracao.Renomeado => $"Desfazer a renomeação de {alvo.CaminhoAnterior} para {caminho}? {caminho} sai da preparação, e a versão preparada é descartada. {alvo.CaminhoAnterior} volta ao conteúdo do último commit. O que estiver na pasta em {caminho}, e em {alvo.CaminhoAnterior} se já existir, vai para a Lixeira.",
            TipoDeAlteracao.Copiado => $"Descartar {caminho}? Ele foi criado como cópia de {alvo.CaminhoAnterior} depois do último commit. Ele sai da preparação, a versão preparada é descartada, e o arquivo da pasta, se existir, vai para a Lixeira. {alvo.CaminhoAnterior} não muda.",
            TipoDeAlteracao.Adicionado => $"Descartar {caminho}? O arquivo foi criado depois do último commit. Ele sai da preparação, a versão preparada é descartada, e o arquivo da pasta, se existir, vai para a Lixeira.",
            TipoDeAlteracao.Excluido => $"Desfazer a exclusão de {caminho}? O arquivo volta ao conteúdo do último commit. Se houver um arquivo novo com esse nome na pasta, ele vai para a Lixeira antes.",
            _ => $"Descartar todas as alterações de {caminho}? O arquivo volta ao conteúdo do último commit, inclusive o que está preparado, e as alterações descartadas não podem ser recuperadas pelo Git.",
        };
        return Acompanhar(ConfirmarEDescartarAsync(alvo, preparada, naoPreparada, pergunta));
    }

    private async Task ConfirmarEDescartarAsync(AlteracaoNoGit alvo, AlteracaoNoGit? preparada, AlteracaoNoGit? naoPreparada, string pergunta)
    {
        if (ContextoAtual() is not { } contexto)
        {
            return;
        }

        if (confirmandoDescarte)
        {
            notificador.Informar("Confirme ou cancele o descarte atual antes de começar outro.");
            return;
        }

        confirmandoDescarte = true;
        try
        {
            await ConfirmarEDescartarSemConcorrenciaAsync(contexto, alvo, preparada, naoPreparada, pergunta);
        }
        finally
        {
            confirmandoDescarte = false;
        }
    }

    private async Task ConfirmarEDescartarSemConcorrenciaAsync((AmbienteDoRepositorio, Repositorio, CancellationToken) contexto, AlteracaoNoGit alvo, AlteracaoNoGit? preparada, AlteracaoNoGit? naoPreparada, string pergunta)
    {
        var (ambienteDaConfirmacao, repositorio, cancelamentoDoAmbiente) = contexto;
        string impressao;
        try
        {
            impressao = await git.LerImpressaoAsync(repositorio.CaminhoLocal, alvo, cancelamentoDoAmbiente);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (FalhaDeOperacaoException falha)
        {
            GuardarSeOGitContinua(falha);
            if (AmbienteContinua(ambienteDaConfirmacao))
            {
                notificador.Informar(falha.Message);
            }

            return;
        }

        if (!AmbienteContinua(ambienteDaConfirmacao) || AvisarSeOcupado())
        {
            return;
        }

        if (!dialogos.Confirmar("Descartar alterações", pergunta))
        {
            notificador.Informar("Descarte cancelado.");
            return;
        }

        if (!ReferenceEquals(ambiente, ambienteDaConfirmacao))
        {
            return;
        }

        var caminho = alvo.Caminho;
        var nome = alvo.Nome;
        await ExecutarAsync("descarte", async (raiz, cancelamento) =>
        {
            var agora = await git.ObterSituacaoAsync(raiz, cancelamento);
            if (agora.Preparadas.FirstOrDefault(outro => outro.Caminho == caminho) != preparada
                || agora.NaoPreparadas.FirstOrDefault(outro => outro.Caminho == caminho) != naoPreparada
                || await git.LerImpressaoAsync(raiz, alvo, cancelamento) != impressao)
            {
                throw new FalhaDeOperacaoException($"{nome} mudou desde a confirmação e não foi descartado. Confira a lista e tente de novo.");
            }

            var copia = await git.CopiarAntesDoDescarteAsync(raiz, alvo, cancelamento);
            bool foiParaALixeira;
            try
            {
                foiParaALixeira = await git.DescartarAsync(raiz, alvo, cancelamento);
            }
            catch (GitAindaEmExecucaoException falha) when (copia.PastaDeRecuperacao is not null)
            {
                throw new GitAindaEmExecucaoException($"{falha.Message} Cópia preservada para recuperação: {copia.PastaDeRecuperacao}.", falha.Processos);
            }
            catch (FalhaDeOperacaoException falha) when (falha is not GitAindaEmExecucaoException && copia.PastaDeRecuperacao is not null)
            {
                throw new FalhaDeOperacaoException($"{falha.Message} Cópia preservada para recuperação: {copia.PastaDeRecuperacao}.", falha);
            }
            var feito = alvo.Tipo switch
            {
                TipoDeAlteracao.Modificado or TipoDeAlteracao.Excluido or TipoDeAlteracao.TipoAlterado when foiParaALixeira => $"Alterações de {nome} descartadas. O arquivo que estava na pasta foi para a Lixeira.",
                TipoDeAlteracao.Modificado or TipoDeAlteracao.Excluido or TipoDeAlteracao.TipoAlterado => $"Alterações de {nome} descartadas.",
                TipoDeAlteracao.Renomeado when foiParaALixeira => $"Renomeação desfeita: {alvo.CaminhoAnterior} voltou ao último commit, e o que estava na pasta foi para a Lixeira.",
                TipoDeAlteracao.Renomeado => $"Renomeação desfeita: {alvo.CaminhoAnterior} voltou ao último commit.",
                _ when foiParaALixeira => $"{nome} enviado para a Lixeira.",
                _ => $"{nome} saiu da preparação. Não havia arquivo na pasta para enviar à Lixeira.",
            };
            try
            {
                var depois = await git.LerImpressaoAsync(raiz, alvo, CancellationToken.None);
                if (!await git.ConfirmarResultadoDoDescarteAsync(raiz, alvo, copia, CancellationToken.None))
                {
                    return $"{feito} O arquivo mudou em seguida; Ctrl+Z não foi disponibilizado para preservar essa mudança. Cópia de recuperação: {copia.PastaDeRecuperacao}.";
                }
                GuardarDescarteDesfazivel(new DescarteDesfazivel(repositorio.Id, alvo, copia, depois));
                return $"{feito} Ctrl+Z desfaz.";
            }
            catch (FalhaDeOperacaoException falha)
            {
                GuardarSeOGitContinua(falha);
                return copia.PastaDeRecuperacao is null ? feito : $"{feito} Cópia de recuperação: {copia.PastaDeRecuperacao}.";
            }
        });
    }

    private void GuardarDescarteDesfazivel(DescarteDesfazivel descarte)
    {
        descartesDesfaziveis.Add(descarte);
        while (descartesDesfaziveis.Count > LimiteDeDescartesDesfaziveis
            || descartesDesfaziveis.Sum(item => item.Copia.Arquivos.Sum(arquivo => arquivo.Conteudo?.LongLength ?? 0)) > 64L * 1024 * 1024)
        {
            if (!descartesDesfaziveis[0].PreservarRecuperacao)
            {
                git.LiberarCopia(descartesDesfaziveis[0].Copia);
            }
            descartesDesfaziveis.RemoveAt(0);
        }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task DesfazerAsync()
    {
        if (AvisarSeOcupado() || ContextoAtual() is not { } contexto)
        {
            return Task.CompletedTask;
        }

        var idDoRepositorio = contexto.Repositorio.Id;
        if (descartesDesfaziveis.LastOrDefault(descarte => descarte.IdDoRepositorio == idDoRepositorio) is not { } ultimo)
        {
            notificador.Informar("Não há descarte para desfazer neste repositório.");
            return Task.CompletedTask;
        }

        var nome = ultimo.Alteracao.Nome;
        return ExecutarAsync("desfazer o descarte", async (raiz, cancelamento) =>
        {
            if (await git.LerImpressaoAsync(raiz, ultimo.Alteracao, cancelamento) != ultimo.ImpressaoDepois)
            {
                descartesDesfaziveis.Remove(ultimo);
                if (!ultimo.PreservarRecuperacao)
                {
                    git.LiberarCopia(ultimo.Copia);
                }
                throw new FalhaDeOperacaoException($"{nome} mudou depois do descarte, e desfazer apagaria essa mudança. Nada foi alterado.");
            }

            try
            {
                await git.RestaurarDescarteAsync(raiz, ultimo.Copia, cancelamento);
            }
            catch (RestauracaoParcialException falha)
            {
                var indice = descartesDesfaziveis.IndexOf(ultimo);
                descartesDesfaziveis[indice] = ultimo with { ImpressaoDepois = falha.Impressao, PreservarRecuperacao = true };
                throw;
            }
            catch (FalhaDeOperacaoException)
            {
                var indice = descartesDesfaziveis.IndexOf(ultimo);
                descartesDesfaziveis[indice] = ultimo with { PreservarRecuperacao = true };
                throw;
            }
            descartesDesfaziveis.Remove(ultimo);
            git.LiberarCopia(ultimo.Copia);
            return ultimo.Alteracao.CaminhoAnterior is { } anterior && ultimo.Alteracao.Tipo == TipoDeAlteracao.Renomeado
                ? $"Descarte desfeito: a renomeação de {anterior} para {ultimo.Alteracao.Caminho} voltou como estava."
                : $"Descarte desfeito: {nome} voltou como estava.";
        });
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task VerDiferencasAsync(AlteracaoItemViewModel? item) => Acompanhar(MostrarDiferencasAsync(item));

    private async Task MostrarDiferencasAsync(AlteracaoItemViewModel? item)
    {
        if (item is null)
        {
            await AvisarSemSelecao();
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
            var diferenca = await git.ObterDiferencaAsync(repositorio.CaminhoLocal, item.Alteracao, cancelamento);
            if (pedido == pedidoDeDiferencas && AmbienteContinua(ambienteDaLeitura) && podeMostrar())
            {
                var area = item.Alteracao.Area == AreaDaAlteracao.Preparada ? "preparadas" : "não preparadas";
                dialogos.MostrarDiferencas($"Diferenças {area} de {item.Alteracao.Nome}", diferenca);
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

    [RelayCommand]
    private void AbrirArquivo(AlteracaoItemViewModel? item)
    {
        if (item is null)
        {
            _ = AvisarSemSelecao();
            return;
        }

        if (!item.Alteracao.ExisteNaPasta)
        {
            notificador.Informar($"{item.Alteracao.Nome} foi excluído e não pode ser aberto.");
            return;
        }

        var caminho = espaco is { } atual && ambiente is { } mostrado && atual.Buscar(mostrado.IdDoRepositorio) is { } membro
            ? membro.CaminhoNoEspaco(item.Alteracao.Caminho)
            : item.Alteracao.Caminho;
        AberturaDeArquivoSolicitada?.Invoke(this, caminho);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task FazerCommitAsync() => CommitarAsync(enviar: false);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task FazerCommitEEnviarAsync() => CommitarAsync(enviar: true);

    private Task CommitarAsync(bool enviar)
    {
        if (AvisarSeOcupado())
        {
            return Task.CompletedTask;
        }

        var textoEnviado = MensagemDoCommit;
        var mensagem = MensagemDoGit.NormalizarMensagemDeCommit(MensagemDoCommit);
        if (mensagem.Length == 0)
        {
            notificador.Informar("Escreva a mensagem do commit antes de fazer o commit.");
            FocoNaMensagemSolicitado?.Invoke(this, EventArgs.Empty);
            return Task.CompletedTask;
        }

        if (situacao is not { } atual)
        {
            notificador.Informar("Aguarde a leitura das alterações do Git.");
            return Task.CompletedTask;
        }

        var alterar = AlterarUltimoCommit;
        var prepararTodas = false;
        var semVerificar = SemVerificacao;
        if (enviar && atual.Branch is null)
        {
            notificador.Informar("Não há branch ativa para enviar: o HEAD está destacado. Faça só o commit, ou crie uma branch em Funções, Ctrl+4.");
            return Task.CompletedTask;
        }

        if (enviar && alterar && atual.Upstream is not null && atual.Adiante == 0)
        {
            notificador.Informar("O último commit já foi enviado. Alterá-lo e enviar exigiria um push forçado, que o FADDA não faz. Use Fazer commit para alterar só no seu computador.");
            return Task.CompletedTask;
        }

        if (alterar)
        {
            if (atual.SemCommits)
            {
                notificador.Informar("Ainda não há commit para alterar. Desmarque Alterar o último commit.");
                return Task.CompletedTask;
            }

            if (commitDaMensagemCarregada is not null && commitDaMensagemCarregada != atual.Commit)
            {
                notificador.Informar("A mensagem do campo veio de outro commit, e o último commit mudou. Apague a mensagem e marque Alterar o último commit de novo.");
                return Task.CompletedTask;
            }

            if (atual.Upstream is not null && atual.Adiante == 0
                && !dialogos.Confirmar("Alterar o último commit", $"O último commit já está em {atual.Upstream}. Alterá-lo reescreve o histórico, e o envio seguinte será recusado sem um push forçado, que o FADDA não faz. Alterar mesmo assim?"))
            {
                notificador.Informar("Commit cancelado.");
                return Task.CompletedTask;
            }
        }
        else if (Preparadas.Count == 0)
        {
            if (NaoPreparadas.Count == 0)
            {
                notificador.Informar("Não há alterações para o commit.");
                return Task.CompletedTask;
            }

            if (atual.TemConflitos)
            {
                notificador.Informar("Há arquivos em conflito. Resolva os conflitos e prepare os arquivos antes do commit.");
                return Task.CompletedTask;
            }

            var total = NaoPreparadas.Count == 1 ? "a alteração" : $"as {NaoPreparadas.Count} alterações";
            if (!dialogos.Confirmar("Fazer commit", $"Não há alterações preparadas. Preparar {total} e fazer o commit?"))
            {
                notificador.Informar("Commit cancelado.");
                return Task.CompletedTask;
            }

            prepararTodas = true;
        }

        if (enviar && !prepararTodas && (Preparadas.Count > 0 || AlterarUltimoCommit) && NaoPreparadas.Count > 0 && !atual.TemConflitos)
        {
            var foraDoCommit = NaoPreparadas.Count == 1
                ? "1 arquivo em Alterações não está preparado e fica fora do commit e do envio."
                : $"{NaoPreparadas.Count} arquivos em Alterações não estão preparados e ficam fora do commit e do envio.";
            var escolha = dialogos.Escolher("Commit e enviar", foraDoCommit, ["Fazer o commit e enviar sem eles", "Preparar todos e incluir no commit"]);
            if (escolha is null)
            {
                notificador.Informar("Commit cancelado.");
                return Task.CompletedTask;
            }

            prepararTodas = escolha == 1;
        }

        var resumo = mensagem.Split('\n')[0];
        var idDoRepositorio = ambiente?.IdDoRepositorio;
        var commitAlterado = atual.Commit;
        var enviadoAoConfirmar = atual.Upstream is not null && atual.Adiante == 0;
        return ExecutarAsync("commit", async (raiz, cancelamento) =>
        {
            if (alterar)
            {
                var agora = await git.ObterSituacaoAsync(raiz, cancelamento);
                if (agora.Commit != commitAlterado || (!enviadoAoConfirmar && agora.Upstream is not null && agora.Adiante == 0))
                {
                    throw new FalhaDeOperacaoException("O último commit mudou desde a confirmação e não foi alterado. Confira a mensagem e tente de novo.");
                }
            }

            if (prepararTodas)
            {
                await git.PrepararAsync(raiz, null, cancelamento);
            }

            await git.FazerCommitAsync(raiz, mensagem, alterar, semVerificar, CancellationToken.None);
            if (idDoRepositorio is { } id && ambiente?.IdDoRepositorio == id && MensagemDoCommit == textoEnviado)
            {
                mensagemCarregadaDoUltimoCommit = null;
                commitDaMensagemCarregada = null;
                AlterarUltimoCommit = false;
                MensagemDoCommit = string.Empty;
                rascunhos.Remove(id);
            }
            else if (idDoRepositorio is { } mesmo && ambiente?.IdDoRepositorio == mesmo)
            {
                mensagemCarregadaDoUltimoCommit = null;
                commitDaMensagemCarregada = null;
                AlterarUltimoCommit = false;
            }
            else if (idDoRepositorio is { } outro && rascunhos.TryGetValue(outro, out var guardado) && guardado.Texto == textoEnviado)
            {
                rascunhos.Remove(outro);
            }

            if (idDoRepositorio is { } doCommit && ambiente?.IdDoRepositorio == doCommit)
            {
                SemVerificacao = false;
            }

            var feito = alterar ? $"Último commit alterado: {resumo}." : $"Commit feito: {resumo}.";
            return enviar ? await EnviarDepoisDoCommitAsync(raiz, feito, semVerificar, cancelamento) : $"{feito} Para enviar, use Enviar (push), Alt+U.";
        },
        cancelavel: enviar);
    }

    private async Task<string> EnviarDepoisDoCommitAsync(string raiz, string feito, bool semVerificar, CancellationToken cancelamento)
    {
        try
        {
            var depois = await git.ObterSituacaoAsync(raiz, cancelamento);
            if (depois.Branch is not { } branch)
            {
                return $"{feito} O envio não foi feito: não há branch ativa.";
            }

            var publicar = depois.Upstream is null;
            await git.EnviarAsync(raiz, branch, publicar, semVerificar, cancelamento);
            return publicar ? $"{feito} Branch {branch} publicada em origin." : $"{feito} Commits enviados para {depois.Upstream}.";
        }
        catch (FalhaDeOperacaoException falha) when (falha is not GitAindaEmExecucaoException && !cancelamento.IsCancellationRequested)
        {
            throw new FalhaDeOperacaoException($"{feito} O envio falhou. {falha.Message}", falha);
        }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task EnviarAsync() => Enviar(semVerificar: false);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task EnviarDePreparadasAsync() => Enviar(SemVerificacao);

    private Task Enviar(bool semVerificar)
    {
        if (AvisarSeOcupado())
        {
            return Task.CompletedTask;
        }

        if (situacao is not { } atual)
        {
            notificador.Informar("Aguarde a leitura das alterações do Git.");
            return Task.CompletedTask;
        }

        if (atual.Branch is not { } branch)
        {
            notificador.Informar("Não há branch ativa para enviar.");
            return Task.CompletedTask;
        }

        if (atual.SemCommits)
        {
            notificador.Informar("Faça o primeiro commit antes de enviar.");
            return Task.CompletedTask;
        }

        var publicar = atual.Upstream is null;
        var semCommit = atual.Preparadas.Concat(atual.NaoPreparadas).Select(alteracao => alteracao.Caminho).Distinct(StringComparer.Ordinal).Count();
        var pendentes = semCommit == 1 ? "1 arquivo alterado sem commit" : $"{semCommit} arquivos alterados sem commit";
        if (!publicar && atual.Adiante == 0)
        {
            notificador.Informar(semCommit == 0
                ? $"Não há commits a enviar. {atual.DescricaoDaBranch}"
                : atual.NaoPreparadas.Count == 0
                    ? $"Não há commits a enviar. {(semCommit == 1 ? "O arquivo alterado já está preparado" : $"Os {semCommit} arquivos alterados já estão preparados")}: faça o commit em Preparadas, Ctrl+2."
                    : $"Não há commits a enviar. Há {pendentes}: prepare em Alterações, Ctrl+1, e faça o commit em Preparadas, Ctrl+2.");
            return Task.CompletedTask;
        }

        if (semCommit > 0)
        {
            var escolha = dialogos.Escolher(
                "Enviar (push)",
                $"Há {pendentes}. O push envia só os commits; as alterações sem commit ficam no seu computador.",
                ["Enviar sem elas", "Preparar as alterações para o commit"]);
            if (escolha is null)
            {
                notificador.Informar("Envio cancelado.");
                return Task.CompletedTask;
            }

            if (escolha == 1)
            {
                var destino = atual.NaoPreparadas.Count > 0 ? SecaoDoGit.Alteracoes : SecaoDoGit.Preparadas;
                MostrarSecao(destino);
                SecaoSolicitada?.Invoke(this, destino);
                return Task.CompletedTask;
            }
        }

        var ambienteDoEnvio = ambiente;
        return ExecutarAsync("envio", async (raiz, cancelamento) =>
        {
            await git.EnviarAsync(raiz, branch, publicar, semVerificar, cancelamento);
            if (semVerificar && ReferenceEquals(ambiente, ambienteDoEnvio))
            {
                SemVerificacao = false;
            }

            return publicar ? $"Branch {branch} publicada em origin." : $"Commits enviados para {atual.Upstream}.";
        },
        cancelavel: true);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ReceberAsync()
    {
        if (situacao is not { } atual)
        {
            notificador.Informar("Aguarde a leitura das alterações do Git.");
            return Task.CompletedTask;
        }

        if (atual.Branch is not { } branch)
        {
            notificador.Informar("Não há branch ativa para receber commits.");
            return Task.CompletedTask;
        }

        if (atual.Upstream is null)
        {
            notificador.Informar($"A branch {branch} não tem branch remota. Use Enviar para publicá-la.");
            return Task.CompletedTask;
        }

        return ExecutarAsync("recebimento", async (raiz, cancelamento) =>
        {
            await git.ReceberAsync(raiz, branch, cancelamento);
            var depois = await git.ObterSituacaoAsync(raiz, cancelamento);
            return depois.Commit == atual.Commit ? $"Nada novo em {atual.Upstream}." : $"Commits recebidos de {atual.Upstream}.";
        },
        cancelavel: true);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task BuscarAsync() =>
        ExecutarAsync("busca", async (raiz, cancelamento) =>
        {
            await git.BuscarAsync(raiz, cancelamento);
            return "Busca no remoto concluída.";
        },
        anunciarSituacao: true,
        cancelavel: true);

    partial void OnAlterarUltimoCommitChanged(bool value)
    {
        if (value && string.IsNullOrWhiteSpace(MensagemDoCommit))
        {
            _ = Acompanhar(CarregarMensagemDoUltimoCommitAsync());
        }
        else if (!value && mensagemCarregadaDoUltimoCommit is not null && MensagemDoCommit == mensagemCarregadaDoUltimoCommit)
        {
            MensagemDoCommit = string.Empty;
            mensagemCarregadaDoUltimoCommit = null;
        }
    }

    partial void OnMensagemDoCommitChanged(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            mensagemCarregadaDoUltimoCommit = null;
            commitDaMensagemCarregada = null;
        }
    }

    partial void OnArquivoDoCommitSelecionadoChanged(AlteracaoItemViewModel? oldValue, AlteracaoItemViewModel? newValue) => InvalidarSeOutraAlteracao(oldValue, newValue);

    partial void OnPreparadaSelecionadaChanged(AlteracaoItemViewModel? oldValue, AlteracaoItemViewModel? newValue) => InvalidarSeOutraAlteracao(oldValue, newValue);

    partial void OnNaoPreparadaSelecionadaChanged(AlteracaoItemViewModel? oldValue, AlteracaoItemViewModel? newValue) => InvalidarSeOutraAlteracao(oldValue, newValue);

    private void InvalidarSeOutraAlteracao(AlteracaoItemViewModel? anterior, AlteracaoItemViewModel? nova)
    {
        if (anterior?.Alteracao != nova?.Alteracao)
        {
            pedidoDeDiferencas++;
        }
    }

    private async Task CarregarMensagemDoUltimoCommitAsync()
    {
        if (carregandoMensagemDoUltimoCommit || ContextoAtual() is not { } contexto)
        {
            return;
        }

        var (ambienteDaLeitura, repositorio, cancelamento) = contexto;

        carregandoMensagemDoUltimoCommit = true;
        try
        {
            var ultimo = await git.LerUltimoCommitAsync(repositorio.CaminhoLocal, cancelamento);
            if (!AmbienteContinua(ambienteDaLeitura) || !AlterarUltimoCommit || !string.IsNullOrWhiteSpace(MensagemDoCommit))
            {
                return;
            }

            if (ultimo is null || string.IsNullOrEmpty(ultimo.Mensagem))
            {
                notificador.Informar("Não foi possível ler a mensagem do último commit.");
                return;
            }

            var carregada = ultimo.Mensagem.Replace("\n", Environment.NewLine, StringComparison.Ordinal);
            MensagemDoCommit = carregada;
            mensagemCarregadaDoUltimoCommit = carregada;
            commitDaMensagemCarregada = ultimo.Hash;
            notificador.Informar("Mensagem do último commit carregada no campo de mensagem.");
        }
        catch (OperationCanceledException)
        {
        }
        catch (FalhaDeOperacaoException falha)
        {
            GuardarSeOGitContinua(falha);
            if (AmbienteContinua(ambienteDaLeitura))
            {
                notificador.Informar(falha.Message);
            }
        }
        finally
        {
            carregandoMensagemDoUltimoCommit = false;
        }
    }

    private bool AvisarSeOcupado()
    {
        if (OperacaoEmAndamento is not { } emAndamento)
        {
            return false;
        }

        notificador.Informar($"Aguarde: {emAndamento} do Git em andamento.");
        return true;
    }

    private Task ExecutarAsync(string descricao, Func<string, CancellationToken, Task<string>> acao, bool anunciarSituacao = false, bool cancelavel = false)
    {
        if (AvisarSeOcupado())
        {
            return Task.CompletedTask;
        }

        if (ContextoAtual() is not { } contexto)
        {
            return Task.CompletedTask;
        }

        var (ambienteDaAcao, repositorio, cancelamento) = contexto;

        operacaoCancelavel = cancelavel;
        OperacaoEmAndamento = descricao;
        var tarefa = ExecutarNoRepositorioAsync(ambienteDaAcao, repositorio, acao, anunciarSituacao, cancelavel ? cancelamento : CancellationToken.None);
        operacaoAtual = tarefa;
        return tarefa;
    }

    private async Task ExecutarNoRepositorioAsync(
        AmbienteDoRepositorio ambienteDaAcao,
        Repositorio repositorio,
        Func<string, CancellationToken, Task<string>> acao,
        bool anunciarSituacao,
        CancellationToken cancelamento)
    {
        try
        {
            string mensagem;
            try
            {
                mensagem = await acao(repositorio.CaminhoLocal, cancelamento);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (FalhaDeOperacaoException falha)
            {
                GuardarSeOGitContinua(falha);
                if (cancelamento.IsCancellationRequested)
                {
                    if (falha is not GitAindaEmExecucaoException)
                    {
                        falhaAoInterromper = falha;
                    }

                    return;
                }

                mensagem = falha.Message;
            }

            if (!AmbienteContinua(ambienteDaAcao))
            {
                if (aberto is { Fechando: false } && ItemDe(repositorio.Id) is { } item)
                {
                    notificador.Informar($"{item.Nome}: {mensagem}");
                    await Acompanhar(AtualizarResumosAsync());
                }

                return;
            }

            await AtualizarAsync(anunciar: false);
            if (AmbienteContinua(ambienteDaAcao))
            {
                notificador.Informar(anunciarSituacao && situacao is { } atual ? $"{mensagem} {atual.DescricaoDaBranch}" : mensagem);
            }
        }
        finally
        {
            operacaoCancelavel = false;
            OperacaoEmAndamento = null;
        }
    }

    private (AmbienteDoRepositorio Ambiente, Repositorio Repositorio, CancellationToken Cancelamento)? ContextoAtual()
    {
        if (ambiente is not { Fechando: false } atual || aberto is not { Fechando: false } || cancelamentoDoAmbiente is not { } cancelamento)
        {
            return null;
        }

        if (cadastro.Buscar(atual.IdDoRepositorio) is not { } repositorio)
        {
            return null;
        }

        return (atual, repositorio, cancelamento.Token);
    }

    public void Dispose()
    {
        foreach (var descarte in descartesDesfaziveis)
        {
            if (!descarte.PreservarRecuperacao)
            {
                git.LiberarCopia(descarte.Copia);
            }
        }
        descartesDesfaziveis.Clear();
    }

    private bool AmbienteContinua(AmbienteDoRepositorio candidato) => ReferenceEquals(ambiente, candidato) && !candidato.Fechando && aberto is { Fechando: false };

    private void Aplicar(SituacaoDoGit nova)
    {
        situacao = nova;
        SituacaoDaBranch = nova.DescricaoDaBranch;
        SubstituirListas(nova.Preparadas, nova.NaoPreparadas);
        AvisarListasVazias();
    }

    private void SubstituirListas(IReadOnlyList<AlteracaoNoGit> preparadas, IReadOnlyList<AlteracaoNoGit> naoPreparadas)
    {
        var mudou = Substituir(Preparadas, preparadas, PreparadaSelecionada, selecionada => PreparadaSelecionada = selecionada);
        mudou |= Substituir(NaoPreparadas, naoPreparadas, NaoPreparadaSelecionada, selecionada => NaoPreparadaSelecionada = selecionada);
        if (mudou)
        {
            VersaoDasListas++;
            ListasAtualizadas?.Invoke(this, EventArgs.Empty);
        }
    }

    private static bool Substituir(
        ObservableCollection<AlteracaoItemViewModel> lista,
        IReadOnlyList<AlteracaoNoGit> novas,
        AlteracaoItemViewModel? selecionada,
        Action<AlteracaoItemViewModel?> selecionar)
    {
        if (lista.Select(item => item.Alteracao).SequenceEqual(novas))
        {
            return false;
        }

        var indice = selecionada is null ? -1 : lista.IndexOf(selecionada);
        lista.Clear();
        foreach (var alteracao in novas)
        {
            lista.Add(new AlteracaoItemViewModel(alteracao));
        }

        var mesma = selecionada is null ? null : lista.FirstOrDefault(item => item.Alteracao.Caminho == selecionada.Alteracao.Caminho);
        selecionar(mesma ?? (lista.Count == 0 ? null : lista[Math.Clamp(indice, 0, lista.Count - 1)]));
        return true;
    }

    private void GuardarRascunho(Guid idDoRepositorio)
    {
        if (string.IsNullOrWhiteSpace(MensagemDoCommit) || MensagemDoCommit == mensagemCarregadaDoUltimoCommit)
        {
            rascunhos.Remove(idDoRepositorio);
        }
        else
        {
            rascunhos[idDoRepositorio] = (MensagemDoCommit, commitDaMensagemCarregada);
        }
    }

    private Task AvisarSemSelecao()
    {
        notificador.Informar("Selecione uma alteração na lista.");
        return Task.CompletedTask;
    }
}

public sealed class AlteracaoItemViewModel(AlteracaoNoGit alteracao)
{
    public AlteracaoNoGit Alteracao { get; } = alteracao;

    public string Nome => Alteracao.Nome;

    public string Detalhe => Alteracao.Pasta.Length == 0 ? Alteracao.DescricaoDoTipo : $"{Alteracao.DescricaoDoTipo}, {Alteracao.Pasta}";

    public string DescricaoAcessivel => Alteracao.DescricaoAcessivel;
}
