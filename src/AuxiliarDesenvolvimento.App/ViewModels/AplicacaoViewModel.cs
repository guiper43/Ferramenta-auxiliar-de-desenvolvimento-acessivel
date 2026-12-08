using System.Collections.ObjectModel;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Aplicacoes;
using AuxiliarDesenvolvimento.Aplicacao.Execucoes;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.App.Servicos;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed record OpcaoDePerfil(string? Perfil, string Rotulo)
{
    public override string ToString() => Rotulo;
}

public sealed partial class AplicacaoViewModel : ObservableObject
{
    private sealed class Acompanhamento(Execucao execucao, ModoDeExecucao modo)
    {
        public Execucao Execucao { get; } = execucao;

        public ModoDeExecucao Modo { get; } = modo;

        public int? PortaHttp { get; set; }

        public bool ConexaoSolicitada { get; set; }

        public string? PerfisEfetivos { get; set; }
    }

    private readonly CentralDeExecucoes central;
    private readonly CadastroDeRepositorios cadastro;
    private readonly DepuracaoViewModel depuracao;
    private readonly IDialogos dialogos;
    private readonly Notificador notificador;
    private readonly SynchronizationContext? contexto = SynchronizationContext.Current;
    private AmbienteDoRepositorio? ambiente;
    private readonly Dictionary<Guid, ModoDeExecucao> iniciando = [];
    private readonly HashSet<Guid> desistencias = [];
    private readonly HashSet<Guid> encerradas = [];
    private readonly Dictionary<Guid, Acompanhamento> acompanhamentos = [];
    private Task gravacaoDoPerfil = Task.CompletedTask;
    private Task gravacaoDasVariaveis = Task.CompletedTask;
    private bool configurandoVariaveis;
    private bool exibindoPerfis;
    private int geracaoDosPerfis;

    [ObservableProperty]
    private OpcaoDePerfil? perfilSelecionado;

    [ObservableProperty]
    private string situacao = "Nenhum repositório selecionado.";

    [ObservableProperty]
    private bool emExecucao;

    [ObservableProperty]
    private bool executandoNormal;

    [ObservableProperty]
    private bool depurandoAplicacao;

    public AplicacaoViewModel(
        CentralDeExecucoes central,
        CadastroDeRepositorios cadastro,
        DepuracaoViewModel depuracao,
        IDialogos dialogos,
        Notificador notificador)
    {
        this.central = central;
        this.cadastro = cadastro;
        this.depuracao = depuracao;
        this.dialogos = dialogos;
        this.notificador = notificador;
        central.ExecucaoIniciada += (_, execucao) => NoContexto(() => AoIniciar(execucao));
        central.ExecucaoConcluida += (_, execucao) => NoContexto(() => AoConcluir(execucao));
    }

    public ObservableCollection<OpcaoDePerfil> Perfis { get; } = [];

    public Task GravacaoDoPerfil => gravacaoDoPerfil;

    public Task GravacaoDasVariaveis => gravacaoDasVariaveis;

    public void Exibir(AmbienteDoRepositorio? aberto)
    {
        ambiente = aberto;
        _ = CarregarPerfisAsync(aberto);
        AtualizarSituacao();
    }

    private async Task CarregarPerfisAsync(AmbienteDoRepositorio? aberto)
    {
        var geracao = ++geracaoDosPerfis;
        ExibirPerfis([], null);
        if (aberto is null || cadastro.Buscar(aberto.IdDoRepositorio) is not { } repositorio)
        {
            return;
        }

        var detectados = await Task.Run(() => DetectorDePerfis.Detectar(repositorio.CaminhoLocal));
        if (geracao != geracaoDosPerfis || !ReferenceEquals(ambiente, aberto))
        {
            return;
        }

        var padrao = detectados.AtivoPorPadrao is { } ativo ? $"Padrão do projeto ({ativo})" : "Padrão do projeto";
        List<OpcaoDePerfil> opcoes = [new(null, padrao), .. detectados.Disponiveis.Select(perfil => new OpcaoDePerfil(perfil, perfil))];
        if (repositorio.PerfilDoSpring is { } salvo && !detectados.Disponiveis.Contains(salvo, StringComparer.OrdinalIgnoreCase))
        {
            opcoes.Add(new OpcaoDePerfil(salvo, $"{salvo} (não encontrado em {DetectorDePerfis.PastaDeRecursos})"));
        }

        ExibirPerfis(opcoes, repositorio.PerfilDoSpring);
        AtualizarSituacao();
    }

    private void ExibirPerfis(IReadOnlyList<OpcaoDePerfil> opcoes, string? escolhido)
    {
        exibindoPerfis = true;
        try
        {
            Perfis.Clear();
            foreach (var opcao in opcoes)
            {
                Perfis.Add(opcao);
            }

            PerfilSelecionado = OpcaoDe(escolhido);
        }
        finally
        {
            exibindoPerfis = false;
        }
    }

    private void SelecionarSemGravar(string? perfil)
    {
        exibindoPerfis = true;
        try
        {
            PerfilSelecionado = OpcaoDe(perfil);
        }
        finally
        {
            exibindoPerfis = false;
        }
    }

    private OpcaoDePerfil? OpcaoDe(string? perfil) =>
        Perfis.FirstOrDefault(opcao => string.Equals(opcao.Perfil, perfil, StringComparison.OrdinalIgnoreCase)) ?? Perfis.FirstOrDefault();

    partial void OnPerfilSelecionadoChanged(OpcaoDePerfil? value)
    {
        if (exibindoPerfis || value is null || ambiente is not { Fechando: false } aberto)
        {
            return;
        }

        gravacaoDoPerfil = GravarPerfilAsync(gravacaoDoPerfil, aberto, value.Perfil);
    }

    private async Task GravarPerfilAsync(Task anterior, AmbienteDoRepositorio aberto, string? perfil)
    {
        await anterior;
        var id = aberto.IdDoRepositorio;
        Resultado gravado;
        try
        {
            gravado = await cadastro.AlterarPerfilDoSpringAsync(id, perfil);
        }
        catch (FalhaDeOperacaoException falha)
        {
            gravado = Resultado.Falha($"Não foi possível salvar o perfil. {falha.Message}");
        }

        if (!gravado.Sucesso)
        {
            notificador.Informar(gravado.Mensagem);
            if (ReferenceEquals(ambiente, aberto))
            {
                SelecionarSemGravar(cadastro.Buscar(id)?.PerfilDoSpring);
            }
        }

        AtualizarSituacao();
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ExecutarAsync() => IniciarAsync(ModoDeExecucao.Normal);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task DepurarAsync() => IniciarAsync(ModoDeExecucao.Depuracao);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task AlternarExecucaoAsync() => AlternarAsync(ModoDeExecucao.Normal);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task AlternarDepuracaoAsync() => AlternarAsync(ModoDeExecucao.Depuracao);

    private Task AlternarAsync(ModoDeExecucao modo)
    {
        if (ambiente is { } aberto && ModoEmAndamento(aberto.IdDoRepositorio) == modo)
        {
            Parar();
            return Task.CompletedTask;
        }

        return IniciarAsync(modo);
    }

    private ModoDeExecucao? ModoEmAndamento(Guid id)
    {
        if (desistencias.Contains(id) || encerradas.Contains(id))
        {
            return null;
        }

        if (iniciando.TryGetValue(id, out var modo))
        {
            return modo;
        }

        return central.Obter(id, TipoDeExecucao.Aplicacao) is { EmExecucao: true } execucao &&
            acompanhamentos.TryGetValue(id, out var acompanhamento) &&
            ReferenceEquals(acompanhamento.Execucao, execucao)
                ? acompanhamento.Modo
                : null;
    }

    private async Task IniciarAsync(ModoDeExecucao modo)
    {
        if (ambiente is not { Fechando: false } aberto || cadastro.Buscar(aberto.IdDoRepositorio) is not { } encontrado)
        {
            notificador.Informar("Abra um repositório para executar a aplicação.");
            return;
        }

        if (central.Obter(encontrado.Id, TipoDeExecucao.Aplicacao) is { EmExecucao: true } emAndamento)
        {
            notificador.Informar($"A aplicação {encontrado.NomeOriginal} já está em execução: {emAndamento.Descricao}. Use Ctrl+F2 para parar.");
            return;
        }

        if (iniciando.TryGetValue(encontrado.Id, out var pendente))
        {
            if (pendente == modo && desistencias.Remove(encontrado.Id))
            {
                notificador.Informar($"A aplicação {encontrado.NomeOriginal} será iniciada.");
                AtualizarSituacao();
                return;
            }

            notificador.Informar($"A aplicação {encontrado.NomeOriginal} já está sendo iniciada.");
            return;
        }

        iniciando[encontrado.Id] = modo;
        AtualizarSituacao();
        try
        {
            await gravacaoDoPerfil;
            await gravacaoDasVariaveis;
            if (!desistencias.Contains(encontrado.Id))
            {
                await IniciarRepositorioAsync(encontrado.Id, modo);
            }
        }
        finally
        {
            iniciando.Remove(encontrado.Id);
            desistencias.Remove(encontrado.Id);
            encerradas.Remove(encontrado.Id);
        }

        AtualizarSituacao();
    }

    private async Task IniciarRepositorioAsync(Guid id, ModoDeExecucao modo)
    {
        if (ambiente is not { Fechando: false } aberto || aberto.IdDoRepositorio != id || cadastro.Buscar(id) is not { } repositorio)
        {
            notificador.Informar("O repositório foi fechado. A aplicação não será iniciada.");
            return;
        }

        if (modo == ModoDeExecucao.Depuracao && depuracao.HaSessaoAtiva)
        {
            notificador.Informar("Já existe uma sessão de depuração conectada. Desconecte com Shift+F5 antes de depurar a aplicação.");
            return;
        }

        if (CentralDeExecucoes.FerramentaDe(repositorio) is not { } ferramenta)
        {
            notificador.Informar($"Nenhum mvnw.cmd ou gradlew.bat foi encontrado na raiz de {repositorio.NomeOriginal}.");
            return;
        }

        if (CentralDeExecucoes.RecusaDasVariaveis(repositorio) is { } recusa)
        {
            notificador.Informar(recusa);
            return;
        }

        var perfil = ComandosDaAplicacao.DescreverPerfil(repositorio.PerfilDoSpring);
        var variaveis = repositorio.VariaveisDeAmbiente is { Count: > 0 } definidas
            ? $" e {VariavelDeAmbiente.Descrever(definidas.Count)}"
            : string.Empty;
        notificador.Informar(modo == ModoDeExecucao.Depuracao
            ? $"Iniciando a depuração de {repositorio.NomeOriginal} com {perfil}{variaveis}, porta de debug {repositorio.ConfiguracaoDeDebug.Porta}. O depurador conecta sozinho."
            : $"Iniciando a execução de {repositorio.NomeOriginal} com {perfil}{variaveis}.");
        try
        {
            var resultado = await central.ExecutarAplicacaoAsync(repositorio, ferramenta, modo);
            notificador.Informar(resultado.Mensagem);
        }
        catch (FalhaDeOperacaoException falha)
        {
            notificador.Informar(falha.Message);
        }
    }

    [RelayCommand]
    private void Parar()
    {
        if (ambiente is not { } aberto || cadastro.Buscar(aberto.IdDoRepositorio) is not { } repositorio)
        {
            notificador.Informar("Abra um repositório.");
            return;
        }

        var cancelado = central.Cancelar(repositorio.Id, TipoDeExecucao.Aplicacao);
        if (!cancelado.Sucesso && iniciando.ContainsKey(repositorio.Id) && desistencias.Add(repositorio.Id))
        {
            notificador.Informar($"A aplicação {repositorio.NomeOriginal} não será iniciada.");
            AtualizarSituacao();
            return;
        }

        notificador.Informar(cancelado.Sucesso ? $"Parando a aplicação {repositorio.NomeOriginal}." : cancelado.Mensagem);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ConfigurarVariaveisAsync()
    {
        if (configurandoVariaveis)
        {
            return;
        }

        if (ambiente is not { Fechando: false } aberto || cadastro.Buscar(aberto.IdDoRepositorio) is not { } repositorio)
        {
            notificador.Informar("Abra um repositório.");
            return;
        }

        configurandoVariaveis = true;
        try
        {
            await gravacaoDasVariaveis;
            var atuais = cadastro.Buscar(repositorio.Id)?.VariaveisDeAmbiente ?? [];
            if (dialogos.EditarVariaveisDeAmbiente(repositorio.NomeOriginal, atuais) is not { } variaveis ||
                !ReferenceEquals(ambiente, aberto) || aberto.Fechando)
            {
                return;
            }

            var gravacao = GravarVariaveisAsync(repositorio, variaveis);
            gravacaoDasVariaveis = gravacao;
            await gravacao;
        }
        finally
        {
            configurandoVariaveis = false;
        }
    }

    private async Task GravarVariaveisAsync(Repositorio repositorio, IReadOnlyList<VariavelDeAmbiente> variaveis)
    {
        try
        {
            var resultado = await cadastro.DefinirVariaveisDeAmbienteAsync(repositorio.Id, variaveis);
            var emAndamento = resultado.Sucesso && ModoEmAndamento(repositorio.Id) is not null;
            notificador.Informar(emAndamento
                ? $"{resultado.Mensagem} Vale a partir da próxima execução; a aplicação em execução não muda."
                : resultado.Mensagem);
        }
        catch (FalhaDeOperacaoException falha)
        {
            notificador.Informar($"Não foi possível salvar as variáveis de ambiente: {falha.Message}");
        }
    }

    [RelayCommand]
    private void VerSaida()
    {
        if (ambiente is not { } aberto)
        {
            notificador.Informar("Abra um repositório.");
            return;
        }

        if (central.Obter(aberto.IdDoRepositorio, TipoDeExecucao.Aplicacao) is { } execucao)
        {
            dialogos.MostrarLog(execucao);
        }
        else
        {
            notificador.Informar("A aplicação ainda não foi executada nesta sessão.");
        }
    }

    private void AoIniciar(Execucao execucao)
    {
        if (execucao.Tipo != TipoDeExecucao.Aplicacao)
        {
            return;
        }

        var modo = iniciando.GetValueOrDefault(execucao.IdDoRepositorio, ModoDeExecucao.Normal);
        acompanhamentos[execucao.IdDoRepositorio] = new Acompanhamento(execucao, modo);
        execucao.LinhaRecebida += (_, linha) =>
        {
            if (SaidaDaAplicacao.Ler(linha.Texto) is { } evento)
            {
                NoContexto(() => Tratar(execucao, evento));
            }
        };
        AtualizarSituacao();
    }

    private void AoConcluir(Execucao execucao)
    {
        if (execucao.Tipo == TipoDeExecucao.Aplicacao)
        {
            if (iniciando.ContainsKey(execucao.IdDoRepositorio))
            {
                encerradas.Add(execucao.IdDoRepositorio);
            }

            AtualizarSituacao();
        }
    }

    private void Tratar(Execucao execucao, EventoDaAplicacao evento)
    {
        if (!execucao.EmExecucao ||
            !acompanhamentos.TryGetValue(execucao.IdDoRepositorio, out var acompanhamento) ||
            !ReferenceEquals(acompanhamento.Execucao, execucao))
        {
            return;
        }

        switch (evento)
        {
            case PerfisAtivos ativos:
                acompanhamento.PerfisEfetivos = SaidaDaAplicacao.DescreverPerfis(ativos);
                notificador.Informar(acompanhamento.PerfisEfetivos);
                break;
            case DepuradorAguardando aguardando when acompanhamento.Modo == ModoDeExecucao.Depuracao && !acompanhamento.ConexaoSolicitada:
                acompanhamento.ConexaoSolicitada = true;
                _ = ConectarDepuradorAsync(execucao, aguardando.Porta);
                break;
            case PortaHttpAberta aberta:
                acompanhamento.PortaHttp = aberta.Porta;
                break;
            case AplicacaoIniciada iniciada:
                notificador.Informar(SaidaDaAplicacao.DescreverInicio(iniciada, acompanhamento.PortaHttp));
                break;
        }

        AtualizarSituacao();
    }

    private async Task ConectarDepuradorAsync(Execucao execucao, int porta)
    {
        bool Ativa() => execucao.EmExecucao && !execucao.TokenDeCancelamento.IsCancellationRequested;
        var conectado = await depuracao.ConectarParaExecucaoAsync(execucao.IdDoRepositorio, porta, Ativa);
        if (conectado.Sucesso || !Ativa())
        {
            return;
        }

        central.Cancelar(execucao.IdDoRepositorio, TipoDeExecucao.Aplicacao);
        notificador.Informar($"{conectado.Mensagem} A aplicação {execucao.NomeDoRepositorio} esperava o depurador para iniciar e está sendo parada.");
    }

    private void AtualizarSituacao()
    {
        if (ambiente is not { } aberto || cadastro.Buscar(aberto.IdDoRepositorio) is not { } repositorio)
        {
            Situacao = "Nenhum repositório selecionado.";
            EmExecucao = false;
            ExecutandoNormal = false;
            DepurandoAplicacao = false;
            return;
        }

        var modoEmAndamento = ModoEmAndamento(repositorio.Id);
        ExecutandoNormal = modoEmAndamento == ModoDeExecucao.Normal;
        DepurandoAplicacao = modoEmAndamento == ModoDeExecucao.Depuracao;

        var execucao = central.Obter(repositorio.Id, TipoDeExecucao.Aplicacao);
        EmExecucao = execucao?.EmExecucao == true;
        var perfil = $"Perfil escolhido: {ComandosDaAplicacao.DescreverPerfil(repositorio.PerfilDoSpring)}.";
        var acompanhamento = execucao is not null && acompanhamentos.TryGetValue(repositorio.Id, out var encontrado) && ReferenceEquals(encontrado.Execucao, execucao)
            ? encontrado
            : null;
        var efetivo = acompanhamento?.PerfisEfetivos is { } perfis ? $" {perfis}" : string.Empty;
        var http = acompanhamento?.PortaHttp is { } porta ? $" Porta HTTP {porta}." : string.Empty;
        Situacao = execucao switch
        {
            not { EmExecucao: true } when modoEmAndamento is { } preparando =>
                $"Preparando a {(preparando == ModoDeExecucao.Depuracao ? "depuração" : "execução")} da aplicação. {perfil} Ctrl+F2 cancela.",
            null => $"A aplicação não foi executada nesta sessão. {perfil} Shift+F10 executa, Shift+F9 depura e Ctrl+F2 para.",
            { EmExecucao: true } => $"Em execução: {execucao.Descricao}.{efetivo}{http} {perfil} Ctrl+F2 para.",
            _ => $"{execucao.Resumo.MensagemFinal}{efetivo} {perfil}",
        };
    }

    private void NoContexto(Action acao)
    {
        if (contexto is null || SynchronizationContext.Current == contexto)
        {
            acao();
        }
        else
        {
            contexto.Post(_ => acao(), null);
        }
    }
}
