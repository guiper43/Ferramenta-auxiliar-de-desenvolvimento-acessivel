using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Builds;
using AuxiliarDesenvolvimento.Aplicacao.Execucoes;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.App.Servicos;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed partial class ExecucoesViewModel : ObservableObject
{
    private readonly CentralDeExecucoes central;
    private readonly CadastroDeRepositorios cadastro;
    private readonly PublicacaoDoContextPath publicacao;
    private readonly IScriptDeSincronizacao script;
    private readonly IDialogos dialogos;
    private readonly Notificador notificador;
    private AmbienteDoRepositorio? ambiente;
    private bool atualizandoFerramenta;
    private readonly Dictionary<Guid, EscolhaPendente> escolhasPendentes = [];
    private static readonly TimeSpan PrazoDaListagemDeClasses = TimeSpan.FromSeconds(60);
    private readonly HashSet<(Guid, TipoDeExecucao)> operacoesEmAndamento = [];
    private readonly Dictionary<Guid, AcaoDeBuild> acoesEmExecucao = [];
    private readonly HashSet<Guid> buildsConcluidos = [];
    private readonly Dictionary<Guid, ClasseDeTeste> testesEmExecucao = [];

    [ObservableProperty]
    private bool testandoClasse;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TestandoMetodo))]
    private ClasseDeTeste? metodoEmExecucao;

    public bool TestandoMetodo => MetodoEmExecucao is not null;
    private Task gravacaoDaFerramenta = Task.CompletedTask;
    private bool configurandoContextPath;
    private Task<string?> gravacaoDoContextPath = Task.FromResult<string?>(null);

    public Task GravacaoDaFerramenta => gravacaoDaFerramenta;

    public Task GravacaoDoContextPath => gravacaoDoContextPath;

    public string? ConsumirFalhasDasGravacoes()
    {
        return Consumir(ref gravacaoDoContextPath);
    }

    private static string? Consumir(ref Task<string?> gravacao)
    {
        if (!gravacao.IsCompleted)
        {
            return null;
        }

        var falha = gravacao.Result;
        gravacao = Task.FromResult<string?>(null);
        return falha;
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExecutarBuildCommand))]
    [NotifyCanExecuteChangedFor(nameof(TestarSelecaoCommand))]
    private FerramentaDeBuild? ferramentaSelecionada;

    [ObservableProperty]
    private string ajudaDaFerramenta = string.Empty;

    [ObservableProperty]
    private bool podeEscolherFerramenta = true;

    [ObservableProperty]
    private string situacaoDoBuild = string.Empty;

    [ObservableProperty]
    private string situacaoDaSincronizacao = string.Empty;

    [ObservableProperty]
    private bool sincronizacaoEmExecucao;

    [ObservableProperty]
    private string scriptDeSincronizacao = string.Empty;

    public ExecucoesViewModel(
        CentralDeExecucoes central,
        CadastroDeRepositorios cadastro,
        PublicacaoDoContextPath publicacao,
        IScriptDeSincronizacao script,
        IDialogos dialogos,
        Notificador notificador)
    {
        this.central = central;
        this.cadastro = cadastro;
        this.publicacao = publicacao;
        this.script = script;
        this.dialogos = dialogos;
        this.notificador = notificador;
        central.ExecucaoIniciada += (_, _) => AtualizarSituacoes();
        central.ExecucaoConcluida += (_, execucao) => AoConcluir(execucao);
        AtualizarAcoesDeBuild();
    }

    public IReadOnlyList<FerramentaDeBuild> Ferramentas { get; } = Enum.GetValues<FerramentaDeBuild>();

    public IReadOnlyList<AcaoDeBuildViewModel> AcoesDeBuild { get; } =
        [.. ComandosDeBuild.Acoes.Select(acao => new AcaoDeBuildViewModel(acao))];

    private Guid? IdAberto => ambiente?.IdDoRepositorio;

    public void Exibir(AmbienteDoRepositorio? aberto)
    {
        ambiente = aberto;
        AtualizarSituacoes();
        AtualizarEstadoDasAcoes();
        ExecutarBuildCommand.NotifyCanExecuteChanged();
        TestarSelecaoCommand.NotifyCanExecuteChanged();
    }

    public void AtualizarSituacoes()
    {
        ScriptDeSincronizacao = script.Descrever();
        if (IdAberto is not { } id || cadastro.Buscar(id) is not { } repositorio)
        {
            MostrarFerramenta(null);
            SincronizacaoEmExecucao = false;
            AjudaDaFerramenta = "Nenhum repositório selecionado.";
            SituacaoDoBuild = "Nenhum repositório selecionado.";
            SituacaoDaSincronizacao = "Nenhum repositório selecionado.";
            return;
        }

        var ferramenta = CentralDeExecucoes.FerramentaDe(repositorio);
        MostrarFerramenta(escolhasPendentes.TryGetValue(id, out var pendente) ? pendente.Ferramenta : ferramenta);
        AjudaDaFerramenta = DescreverAjudaDaFerramenta(repositorio, ferramenta);
        var build = central.Obter(id, TipoDeExecucao.Build);
        var ultimoComando = build?.Comando is { } comando ? $" Comando: {comando}." : string.Empty;
        var ultimoLog = build?.MensagemDoLog is { } log ? $" {log}" : string.Empty;
        SituacaoDoBuild = $"{Descrever(build, "Nenhum build executado nesta sessão.")}{ultimoComando}{ultimoLog} Ferramenta: {DescreverFerramenta(repositorio, ferramenta)} Log do build: {LogDeBuild.UltimoNoRepositorio}, no repositório.";
        var sincronizacao = central.Obter(id, TipoDeExecucao.Sincronizacao);
        SituacaoDaSincronizacao = $"{Descrever(sincronizacao, "Sincronização não executada nesta sessão.")} Destino: {DescreverDestino(repositorio)}";
        SincronizacaoEmExecucao = sincronizacao?.EmExecucao == true;
    }

    [RelayCommand(AllowConcurrentExecutions = true, CanExecute = nameof(PodeExecutarBuild))]
    private Task ExecutarBuildAsync(AcaoDeBuild? acao) => acao is { } escolhida ? ExecutarAcaoAsync(escolhida, null, exigeMesmoTeste: false) : Task.CompletedTask;

    [RelayCommand(AllowConcurrentExecutions = true, CanExecute = nameof(PodeExecutarBuild))]
    private Task TestarSelecaoAsync(ClasseDeTeste? selecao) => ExecutarAcaoAsync(AcaoDeBuild.TestarClasse, selecao, exigeMesmoTeste: true);

    private async Task ExecutarAcaoAsync(AcaoDeBuild acao, ClasseDeTeste? selecao, bool exigeMesmoTeste)
    {
        if (FerramentaSelecionada is not { } ferramenta || ambiente is not { Fechando: false } aberto || Selecionado() is not { } repositorio)
        {
            return;
        }

        if (acoesEmExecucao.TryGetValue(repositorio.Id, out var emExecucao))
        {
            var testeEmExecucao = testesEmExecucao.GetValueOrDefault(repositorio.Id);
            var nome = testeEmExecucao is null
                ? AcoesDeBuild.First(item => item.Acao == emExecucao).NomeAcessivel
                : ComandosDeBuild.Descrever(ferramenta, emExecucao, testeEmExecucao);
            if (buildsConcluidos.Contains(repositorio.Id))
            {
                notificador.Informar($"{nome} de {repositorio.NomeOriginal} já terminou e está gravando o log.");
            }
            else if (emExecucao == acao && (!exigeMesmoTeste || MesmoTeste(testeEmExecucao, selecao)))
            {
                notificador.Informar(central.Cancelar(repositorio.Id, TipoDeExecucao.Build).Mensagem);
            }
            else
            {
                notificador.Informar($"Já existe um build de {repositorio.NomeOriginal} em andamento: {nome}. Acione o mesmo comando de novo para cancelá-lo.");
            }

            AtualizarEstadoDasAcoes();
            return;
        }

        buildsConcluidos.Remove(repositorio.Id);
        acoesEmExecucao[repositorio.Id] = acao;
        if (selecao is not null)
        {
            testesEmExecucao[repositorio.Id] = selecao;
        }

        AtualizarEstadoDasAcoes();
        try
        {
            await ExecutarUmaPorVezAsync(repositorio, TipoDeExecucao.Build, () => acao == AcaoDeBuild.TestarClasse && selecao is null
                ? TestarClasseAsync(repositorio, aberto)
                : IniciarBuildAsync(repositorio, ferramenta, acao, selecao));
        }
        finally
        {
            acoesEmExecucao.Remove(repositorio.Id);
            testesEmExecucao.Remove(repositorio.Id);
            buildsConcluidos.Remove(repositorio.Id);
            AtualizarEstadoDasAcoes();
            ExecutarBuildCommand.NotifyCanExecuteChanged();
            TestarSelecaoCommand.NotifyCanExecuteChanged();
        }
    }

    private void AoConcluir(Execucao execucao)
    {
        if (execucao.Tipo == TipoDeExecucao.Build && acoesEmExecucao.ContainsKey(execucao.IdDoRepositorio))
        {
            buildsConcluidos.Add(execucao.IdDoRepositorio);
        }

        AtualizarSituacoes();
        AtualizarEstadoDasAcoes();
    }

    private static bool MesmoTeste(ClasseDeTeste? emExecucao, ClasseDeTeste? selecao) =>
        emExecucao?.Metodo is null ? selecao?.Metodo is null : emExecucao == selecao;

    private void AtualizarEstadoDasAcoes()
    {
        var id = IdAberto;
        var emExecucao = id is { } aberto && !buildsConcluidos.Contains(aberto) && acoesEmExecucao.TryGetValue(aberto, out var acao) ? acao : (AcaoDeBuild?)null;
        foreach (var acaoDeBuild in AcoesDeBuild)
        {
            acaoDeBuild.DefinirEmExecucao(acaoDeBuild.Acao == emExecucao);
        }

        var teste = emExecucao == AcaoDeBuild.TestarClasse ? testesEmExecucao.GetValueOrDefault(id!.Value) : null;
        TestandoClasse = emExecucao == AcaoDeBuild.TestarClasse && teste?.Metodo is null;
        MetodoEmExecucao = teste?.Metodo is null ? null : teste;
    }

    private async Task IniciarBuildAsync(Repositorio repositorio, FerramentaDeBuild ferramenta, AcaoDeBuild acao, ClasseDeTeste? classe = null)
    {
        notificador.Informar($"Iniciando {ComandosDeBuild.Descrever(ferramenta, acao, classe)} de {repositorio.NomeOriginal}.");
        await InformarResultadoAsync(() => central.ExecutarBuildAsync(repositorio, ferramenta, acao, classe));
    }

    private async Task ExecutarUmaPorVezAsync(Repositorio repositorio, TipoDeExecucao tipo, Func<Task> operacao)
    {
        if (!operacoesEmAndamento.Add((repositorio.Id, tipo)))
        {
            notificador.Informar(tipo == TipoDeExecucao.Build
                ? $"Já existe um build de {repositorio.NomeOriginal} em andamento."
                : $"A sincronização de {repositorio.NomeOriginal} já está em andamento.");
            return;
        }

        try
        {
            await operacao();
        }
        finally
        {
            operacoesEmAndamento.Remove((repositorio.Id, tipo));
        }
    }

    private bool PodeExecutarBuild() =>
        FerramentaSelecionada is not null && IdAberto is { } id && (!escolhasPendentes.ContainsKey(id) || acoesEmExecucao.ContainsKey(id));

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task SincronizarAsync()
    {
        if (Selecionado() is not { } repositorio)
        {
            return;
        }

        if (configurandoContextPath)
        {
            notificador.Informar($"Aguarde terminar a configuração do ContextPath de {repositorio.NomeOriginal} antes de sincronizar.");
            return;
        }

        await ExecutarUmaPorVezAsync(repositorio, TipoDeExecucao.Sincronizacao, async () =>
        {
            notificador.Informar($"Iniciando sincronização de {repositorio.NomeOriginal}.");
            await InformarResultadoAsync(() => central.SincronizarAsync(repositorio, script.Caminho, cadastro.Repositorios));
        });
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ConfigurarContextPathAsync()
    {
        if (configurandoContextPath || ambiente is not { Fechando: false } aberto || Selecionado() is not { } repositorio)
        {
            return;
        }

        if (operacoesEmAndamento.Contains((repositorio.Id, TipoDeExecucao.Sincronizacao)))
        {
            notificador.Informar($"Aguarde terminar a sincronização de {repositorio.NomeOriginal} antes de configurar o ContextPath.");
            return;
        }

        configurandoContextPath = true;
        try
        {
            await ConfigurarContextPathAsync(aberto, repositorio);
        }
        finally
        {
            configurandoContextPath = false;
        }

        AtualizarSituacoes();
    }

    private Task ConfigurarContextPathAsync(AmbienteDoRepositorio aberto, Repositorio repositorio) =>
        ExecutarComTratamentoAsync(async () =>
        {
            var preparacao = await cadastro.PrepararContextPathAsync(repositorio.Id);
            if (!ReferenceEquals(ambiente, aberto) || aberto.Fechando)
            {
                return;
            }

            if (!preparacao.Sucesso)
            {
                notificador.Informar(preparacao.Mensagem);
                return;
            }

            var preparado = preparacao.Valor!;
            if (dialogos.ConfigurarContextPath(
                    preparado.Repositorio.NomeOriginal,
                    preparado.Repositorio.CaminhoDoContextPath,
                    caminho => cadastro.CalcularDestino(preparado, caminho)) is not { } escolha)
            {
                notificador.Informar("Configuração do ContextPath não alterada.");
                return;
            }

            var gravacao = cadastro.ConfigurarContextPathAsync(preparado, escolha.CaminhoExistente);
            gravacaoDoContextPath = FalhaDaGravacaoAsync(gravacao, "Não foi possível salvar a configuração do ContextPath");
            try
            {
                notificador.Informar((await gravacao).Mensagem);
            }
            finally
            {
                if (!aberto.Fechando)
                {
                    gravacaoDoContextPath = Task.FromResult<string?>(null);
                }
            }
        });

    private static async Task<string?> FalhaDaGravacaoAsync(Task<Resultado> gravacao, string prefixoDaExcecao)
    {
        try
        {
            var resultado = await gravacao;
            return resultado.Sucesso ? null : resultado.Mensagem;
        }
        catch (Exception falha)
        {
            return $"{prefixoDaExcecao}: {falha.Message}";
        }
    }

    [RelayCommand]
    private void CancelarSincronizacao() => Cancelar(TipoDeExecucao.Sincronizacao);

    private void Cancelar(TipoDeExecucao tipo)
    {
        if (Selecionado() is { } repositorio)
        {
            notificador.Informar(central.Cancelar(repositorio.Id, tipo).Mensagem);
        }
    }

    private async Task<IReadOnlyList<ClasseDeTeste>?> ListarClassesComPrazoAsync(Repositorio repositorio)
    {
        using var prazo = new CancellationTokenSource(PrazoDaListagemDeClasses);
        try
        {
            return await central.ListarClassesDeTesteAsync(repositorio, prazo.Token);
        }
        catch (OperationCanceledException) when (prazo.IsCancellationRequested)
        {
            notificador.Informar($"A listagem das classes de teste de {repositorio.NomeOriginal} não terminou em {PrazoDaListagemDeClasses.TotalSeconds} segundos e foi interrompida. Tente de novo.");
            return null;
        }
    }

    private async Task TestarClasseAsync(Repositorio repositorio, AmbienteDoRepositorio ambienteDoTeste)
    {
        ClasseDeTeste? classe = null;
        notificador.Informar($"Listando as classes de teste de {repositorio.NomeOriginal}.");
        await ExecutarComTratamentoAsync(async () =>
        {
            if (await ListarClassesComPrazoAsync(repositorio) is not { } classes)
            {
                return;
            }

            if (classes.Count == 0)
            {
                notificador.Informar($"Nenhuma classe de teste foi encontrada em src/test/java ou src/test/kotlin de {repositorio.NomeOriginal}.");
                return;
            }

            if (!ReferenceEquals(ambiente, ambienteDoTeste))
            {
                return;
            }

            if (ambienteDoTeste.Fechando)
            {
                notificador.Informar("Teste de classe descartado porque o repositório está sendo fechado.");
                return;
            }

            classe = dialogos.EscolherClasseDeTeste(repositorio.NomeOriginal, classes);
            if (classe is null)
            {
                notificador.Informar("Teste de classe cancelado.");
            }
        });

        if (classe is null || !ReferenceEquals(ambiente, ambienteDoTeste))
        {
            return;
        }

        if (cadastro.Buscar(repositorio.Id) is not { } atual || !Caminhos.SaoIguais(atual.CaminhoLocal, repositorio.CaminhoLocal))
        {
            notificador.Informar($"A pasta de {repositorio.NomeOriginal} mudou durante a escolha da classe. Acione o teste de classe de novo.");
            return;
        }

        if (escolhasPendentes.ContainsKey(repositorio.Id) || FerramentaSelecionada is not { } ferramenta)
        {
            notificador.Informar("A ferramenta de build mudou durante a escolha da classe. Acione o teste de classe de novo.");
            return;
        }

        testesEmExecucao[repositorio.Id] = classe;
        AtualizarEstadoDasAcoes();
        await IniciarBuildAsync(atual, ferramenta, AcaoDeBuild.TestarClasse, classe);
    }

    private async Task GravarFerramentaAsync(Task gravacaoAnterior, Guid id, FerramentaDeBuild ferramenta)
    {
        var quantidadeAnterior = escolhasPendentes.TryGetValue(id, out var existente) ? existente.Quantidade : 0;
        escolhasPendentes[id] = new EscolhaPendente(ferramenta, quantidadeAnterior + 1);
        ExecutarBuildCommand.NotifyCanExecuteChanged();
        TestarSelecaoCommand.NotifyCanExecuteChanged();
        await Task.WhenAny(gravacaoAnterior);
        try
        {
            var resultado = await cadastro.AlterarFerramentaDeBuildAsync(id, ferramenta);
            if (!resultado.Sucesso || escolhasPendentes[id].Quantidade == 1)
            {
                notificador.Informar(resultado.Mensagem);
            }
        }
        catch (Exception falha)
        {
            notificador.Informar($"Não foi possível salvar a ferramenta de build: {falha.Message}");
        }
        finally
        {
            ConcluirEscolhaPendente(id);
            ExecutarBuildCommand.NotifyCanExecuteChanged();
            TestarSelecaoCommand.NotifyCanExecuteChanged();
            AtualizarSituacoes();
        }
    }

    private void ConcluirEscolhaPendente(Guid id)
    {
        var pendente = escolhasPendentes[id];
        if (pendente.Quantidade == 1)
        {
            escolhasPendentes.Remove(id);
        }
        else
        {
            escolhasPendentes[id] = pendente with { Quantidade = pendente.Quantidade - 1 };
        }
    }

    [RelayCommand]
    private void InstalarNovaVersaoDoScript()
    {
        if (dialogos.EscolherScript("Escolha a nova versão do build-copilot-context.ps1") is not { } caminho)
        {
            notificador.Informar("Script de sincronização não alterado.");
            return;
        }

        if (central.HaSincronizacaoEmAndamento)
        {
            notificador.Informar("Aguarde o fim da sincronização antes de instalar outra versão do script.");
            return;
        }

        notificador.Informar(script.InstalarNovaVersao(caminho).Mensagem);
        AtualizarSituacoes();
    }

    [RelayCommand]
    private void VerLogDoBuild() => MostrarLog(TipoDeExecucao.Build, "O build ainda não foi executado nesta sessão.");

    [RelayCommand]
    private void VerLogDaSincronizacao() => MostrarLog(TipoDeExecucao.Sincronizacao, "A sincronização ainda não foi executada nesta sessão.");

    private void MostrarLog(TipoDeExecucao tipo, string mensagemSemExecucao)
    {
        if (Selecionado() is not { } repositorio)
        {
            return;
        }

        if (central.Obter(repositorio.Id, tipo) is { } execucao)
        {
            dialogos.MostrarLog(execucao);
        }
        else
        {
            notificador.Informar(mensagemSemExecucao);
        }
    }

    private async Task InformarResultadoAsync(Func<Task<Resultado<Execucao>>> executar)
    {
        await ExecutarComTratamentoAsync(async () => notificador.Informar((await executar()).Mensagem));
        AtualizarSituacoes();
    }

    private async Task ExecutarComTratamentoAsync(Func<Task> acao)
    {
        try
        {
            await acao();
        }
        catch (FalhaDeOperacaoException falha)
        {
            notificador.Informar(falha.Message);
        }
    }

    private Repositorio? Selecionado()
    {
        if (IdAberto is { } id && cadastro.Buscar(id) is { } repositorio)
        {
            return repositorio;
        }

        notificador.Informar("Abra um repositório.");
        return null;
    }

    partial void OnFerramentaSelecionadaChanged(FerramentaDeBuild? value)
    {
        AtualizarAcoesDeBuild();
        if (!atualizandoFerramenta && value is { } ferramenta && IdAberto is { } id)
        {
            gravacaoDaFerramenta = GravarFerramentaAsync(gravacaoDaFerramenta, id, ferramenta);
        }
    }

    private void AtualizarAcoesDeBuild()
    {
        foreach (var acao in AcoesDeBuild)
        {
            acao.Atualizar(FerramentaSelecionada);
        }

        AtualizarEstadoDasAcoes();
    }

    private void MostrarFerramenta(FerramentaDeBuild? ferramenta)
    {
        atualizandoFerramenta = true;
        FerramentaSelecionada = ferramenta;
        atualizandoFerramenta = false;
    }

    private static string DescreverAjudaDaFerramenta(Repositorio repositorio, FerramentaDeBuild? ferramenta) => ferramenta switch
    {
        null => "Nenhuma ferramenta escolhida. As ações de build ficam indisponíveis até escolher Maven ou Gradle.",
        _ when repositorio.FerramentaDeBuild is null => $"{ferramenta} detectado pelo {ComandosDeBuild.Wrapper(ferramenta.Value)}. Escolher outra ferramenta salva a escolha no cadastro do repositório.",
        _ => "A escolha fica salva no cadastro do repositório e muda os nomes e comandos das ações de build.",
    };

    private static string DescreverFerramenta(Repositorio repositorio, FerramentaDeBuild? ferramenta) => ferramenta switch
    {
        null => "nenhum mvnw.cmd ou gradlew.bat na raiz. Escolha Maven ou Gradle.",
        _ when repositorio.FerramentaDeBuild is null => $"{ferramenta}, detectado pelo {ComandosDeBuild.Wrapper(ferramenta.Value)}.",
        _ => $"{ferramenta}, com o {ComandosDeBuild.Wrapper(ferramenta.Value)}.",
    };

    private string DescreverDestino(Repositorio repositorio)
    {
        if (repositorio.CaminhoDoContextPath is { } existente)
        {
            return $"{existente}, ContextPath existente. A pasta é conferida ao sincronizar.";
        }

        var destino = publicacao.DestinoDe(repositorio);
        return destino.Sucesso ? $"{destino.Valor}, destino automático no OneDrive." : destino.Mensagem;
    }

    private static string Descrever(Execucao? execucao, string semExecucao) => execucao switch
    {
        null => semExecucao,
        { EmExecucao: true } => $"Em execução: {execucao.Descricao}.",
        _ => execucao.Resumo.MensagemFinal,
    };

    private sealed record EscolhaPendente(FerramentaDeBuild Ferramenta, int Quantidade);
}
