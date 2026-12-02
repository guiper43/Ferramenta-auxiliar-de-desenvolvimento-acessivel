using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Execucoes;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.App.Servicos;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed partial class ExecucoesViewModel : ObservableObject
{
    private const string NaoDefinido = "Não definido";

    private readonly CentralDeExecucoes central;
    private readonly CadastroDeRepositorios cadastro;
    private readonly PublicacaoDoContextPath publicacao;
    private readonly IDialogos dialogos;
    private readonly Notificador notificador;
    private Guid? idSelecionado;

    [ObservableProperty]
    private string situacaoDoBuild = string.Empty;

    [ObservableProperty]
    private string situacaoDaSincronizacao = string.Empty;

    [ObservableProperty]
    private string scriptDeSincronizacao = NaoDefinido;

    public ExecucoesViewModel(
        CentralDeExecucoes central,
        CadastroDeRepositorios cadastro,
        PublicacaoDoContextPath publicacao,
        IDialogos dialogos,
        Notificador notificador)
    {
        this.central = central;
        this.cadastro = cadastro;
        this.publicacao = publicacao;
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
        ScriptDeSincronizacao = cadastro.CaminhoDoScriptDeSincronizacao ?? NaoDefinido;
        if (idSelecionado is not { } id || cadastro.Buscar(id) is not { } repositorio)
        {
            SituacaoDoBuild = "Nenhum repositório selecionado.";
            SituacaoDaSincronizacao = "Nenhum repositório selecionado.";
            return;
        }

        var comando = repositorio.ComandoDeBuild is null ? "comando não configurado" : $"comando {repositorio.ComandoDeBuild}";
        SituacaoDoBuild = $"{Descrever(central.Obter(id, TipoDeExecucao.Build), "Build não executado nesta sessão.")} Configuração: {comando}.";
        SituacaoDaSincronizacao = $"{Descrever(central.Obter(id, TipoDeExecucao.Sincronizacao), "Sincronização não executada nesta sessão.")} Destino: {DescreverDestino(repositorio)}";
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ExecutarBuildAsync()
    {
        if (Selecionado() is not { } repositorio)
        {
            return;
        }

        await InformarResultadoAsync(() => central.ExecutarBuildAsync(repositorio));
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task SincronizarAsync()
    {
        if (Selecionado() is not { } repositorio)
        {
            return;
        }

        await InformarResultadoAsync(() => central.SincronizarAsync(repositorio, cadastro.CaminhoDoScriptDeSincronizacao));
    }

    [RelayCommand]
    private void Cancelar()
    {
        if (Selecionado() is { } repositorio)
        {
            notificador.Informar(central.Cancelar(repositorio.Id).Mensagem);
        }
    }

    [RelayCommand]
    private async Task ConfigurarBuildAsync()
    {
        if (Selecionado() is not { } repositorio)
        {
            return;
        }

        var comando = dialogos.PedirTexto(
            $"Comando de build de {repositorio.NomeOriginal}",
            "_Comando de build:",
            repositorio.ComandoDeBuild,
            "Executado pelo cmd.exe na raiz do repositório, por exemplo gradlew.bat build ou mvn -B package. Deixe vazio para remover.");
        if (comando is null)
        {
            notificador.Informar("Comando de build não alterado.");
            return;
        }

        await ExecutarComTratamentoAsync(async () => notificador.Informar((await cadastro.AlterarComandoDeBuildAsync(repositorio.Id, comando)).Mensagem));
        AtualizarSituacoes();
    }

    [RelayCommand]
    private async Task AlterarScriptAsync()
    {
        if (dialogos.EscolherScript("Escolha o script de sincronização do ContextPath") is not { } caminho)
        {
            notificador.Informar("Script de sincronização não alterado.");
            return;
        }

        await ExecutarComTratamentoAsync(async () => notificador.Informar((await cadastro.AlterarScriptDeSincronizacaoAsync(caminho)).Mensagem));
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

    private string DescreverDestino(Repositorio repositorio)
    {
        var destino = publicacao.DestinoDe(repositorio.NomeOriginal);
        return destino.Sucesso ? $"{destino.Valor}." : destino.Mensagem;
    }

    private static string Descrever(Execucao? execucao, string semExecucao) => execucao switch
    {
        null => semExecucao,
        { EmExecucao: true } => $"Em execução: {execucao.Descricao}.",
        _ => execucao.Resumo.MensagemFinal,
    };
}
