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
    private Guid? idSelecionado;
    private bool atualizandoFerramenta;

    [ObservableProperty]
    private bool usaMaven;

    [ObservableProperty]
    private bool usaGradle;

    [ObservableProperty]
    private string situacaoDoBuild = string.Empty;

    [ObservableProperty]
    private string situacaoDaSincronizacao = string.Empty;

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
        central.ExecucaoIniciada += (_, execucao) =>
        {
            notificador.Informar($"Iniciado: {execucao.Descricao}.");
            AtualizarSituacoes();
        };
        central.ExecucaoConcluida += (_, _) => AtualizarSituacoes();
    }

    public void Selecionar(Guid? id)
    {
        idSelecionado = id;
        AtualizarSituacoes();
    }

    public void AtualizarSituacoes()
    {
        ScriptDeSincronizacao = script.Descrever();
        if (idSelecionado is not { } id || cadastro.Buscar(id) is not { } repositorio)
        {
            MostrarFerramenta(null);
            SituacaoDoBuild = "Nenhum repositório selecionado.";
            SituacaoDaSincronizacao = "Nenhum repositório selecionado.";
            return;
        }

        var ferramenta = CentralDeExecucoes.FerramentaDe(repositorio);
        MostrarFerramenta(ferramenta);
        var build = central.Obter(id, TipoDeExecucao.Build);
        var ultimoComando = build?.Comando is { } comando ? $" Comando: {comando}." : string.Empty;
        SituacaoDoBuild = $"{Descrever(build, "Nenhum build executado nesta sessão.")}{ultimoComando} Ferramenta: {DescreverFerramenta(repositorio, ferramenta)}";
        SituacaoDaSincronizacao = $"{Descrever(central.Obter(id, TipoDeExecucao.Sincronizacao), "Sincronização não executada nesta sessão.")} Destino: {DescreverDestino(repositorio)}";
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ExecutarBuildAsync(AcaoDeBuild? acao)
    {
        if (acao is null || Selecionado() is not { } repositorio)
        {
            return;
        }

        await InformarResultadoAsync(() => central.ExecutarBuildAsync(repositorio, acao.Value));
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task SincronizarAsync()
    {
        if (Selecionado() is not { } repositorio)
        {
            return;
        }

        await InformarResultadoAsync(() => central.SincronizarAsync(repositorio, script.Caminho));
    }

    [RelayCommand]
    private void CancelarBuild() => Cancelar(TipoDeExecucao.Build);

    [RelayCommand]
    private void CancelarSincronizacao() => Cancelar(TipoDeExecucao.Sincronizacao);

    private void Cancelar(TipoDeExecucao tipo)
    {
        if (Selecionado() is { } repositorio)
        {
            notificador.Informar(central.Cancelar(repositorio.Id, tipo).Mensagem);
        }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task TestarClasseAsync()
    {
        if (Selecionado() is not { } repositorio)
        {
            return;
        }

        ClasseDeTeste? classe = null;
        await ExecutarComTratamentoAsync(async () =>
        {
            var classes = await central.ListarClassesDeTesteAsync(repositorio);
            if (classes.Count == 0)
            {
                notificador.Informar($"Nenhuma classe de teste foi encontrada em src/test/java ou src/test/kotlin de {repositorio.NomeOriginal}.");
                return;
            }

            if (idSelecionado != repositorio.Id)
            {
                return;
            }

            classe = dialogos.EscolherClasseDeTeste(repositorio.NomeOriginal, classes);
            if (classe is null)
            {
                notificador.Informar("Teste de classe cancelado.");
            }
        });

        if (classe is not null)
        {
            await InformarResultadoAsync(() => central.ExecutarBuildAsync(repositorio, AcaoDeBuild.TesteDeClasse, classe));
        }
    }

    private async Task EscolherFerramentaAsync(FerramentaDeBuild ferramenta)
    {
        if (atualizandoFerramenta || Selecionado() is not { } repositorio || repositorio.FerramentaDeBuild == ferramenta)
        {
            return;
        }

        await ExecutarComTratamentoAsync(async () => notificador.Informar((await cadastro.AlterarFerramentaDeBuildAsync(repositorio.Id, ferramenta)).Mensagem));
        AtualizarSituacoes();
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
        if (idSelecionado is { } id && cadastro.Buscar(id) is { } repositorio)
        {
            return repositorio;
        }

        notificador.Informar("Selecione um repositório na lista.");
        return null;
    }

    partial void OnUsaMavenChanged(bool value)
    {
        if (value)
        {
            _ = EscolherFerramentaAsync(FerramentaDeBuild.Maven);
        }
    }

    partial void OnUsaGradleChanged(bool value)
    {
        if (value)
        {
            _ = EscolherFerramentaAsync(FerramentaDeBuild.Gradle);
        }
    }

    private void MostrarFerramenta(FerramentaDeBuild? ferramenta)
    {
        atualizandoFerramenta = true;
        UsaMaven = ferramenta == FerramentaDeBuild.Maven;
        UsaGradle = ferramenta == FerramentaDeBuild.Gradle;
        atualizandoFerramenta = false;
    }

    private static string DescreverFerramenta(Repositorio repositorio, FerramentaDeBuild? ferramenta) => ferramenta switch
    {
        null => "nenhum mvnw.cmd ou gradlew.bat na raiz. Escolha Maven ou Gradle.",
        _ when repositorio.FerramentaDeBuild is null => $"{ferramenta}, detectado pelo {ComandosDeBuild.Wrapper(ferramenta.Value)}.",
        _ => $"{ferramenta}, com o {ComandosDeBuild.Wrapper(ferramenta.Value)}.",
    };

    private string DescreverDestino(Repositorio repositorio)
    {
        var destino = publicacao.DestinoDe(repositorio.NomeOriginal, repositorio.CaminhoLocal);
        return destino.Sucesso ? $"{destino.Valor}." : destino.Mensagem;
    }

    private static string Descrever(Execucao? execucao, string semExecucao) => execucao switch
    {
        null => semExecucao,
        { EmExecucao: true } => $"Em execução: {execucao.Descricao}.",
        _ => execucao.Resumo.MensagemFinal,
    };
}
