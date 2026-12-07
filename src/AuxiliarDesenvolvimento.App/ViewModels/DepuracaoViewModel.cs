using System.Collections.ObjectModel;
using System.Globalization;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Codigo;
using AuxiliarDesenvolvimento.Aplicacao.Depuracao;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.App.Servicos;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed partial class DepuracaoViewModel : ObservableObject
{
    private const string SituacaoDesconectada = "Desconectado. Inicie a aplicação com -agentlib:jdwp=transport=dt_socket,server=y,suspend=n,address=127.0.0.1:porta e use Conectar.";

    private readonly SessaoDeDepuracao sessao;
    private readonly CadastroDeRepositorios cadastro;
    private readonly CodigoViewModel codigo;
    private readonly Notificador notificador;
    private AmbienteDoRepositorio? ambiente;
    private bool fechando;
    private int geracaoDaPausa;

    [ObservableProperty]
    private string porta = ConfiguracaoDeDebug.Padrao.Porta.ToString(CultureInfo.InvariantCulture);

    [ObservableProperty]
    private string situacao = SituacaoDesconectada;

    [ObservableProperty]
    private QuadroViewModel? quadroSelecionado;

    public DepuracaoViewModel(SessaoDeDepuracao sessao, CadastroDeRepositorios cadastro, CodigoViewModel codigo, Notificador notificador)
    {
        this.sessao = sessao;
        this.cadastro = cadastro;
        this.codigo = codigo;
        this.notificador = notificador;
        sessao.EstadoMudou += (_, _) => AoMudarEstado();
        sessao.Parou += async (_, parada) => await AoPararAsync(parada);
        sessao.Aviso += (_, aviso) => AoReceberAviso(aviso);
    }

    public ObservableCollection<QuadroViewModel> Pilha { get; } = [];

    public ObservableCollection<VariavelViewModel> Variaveis { get; } = [];

    public bool HaSessaoAtiva => sessao.Estado != EstadoDaSessao.Desconectada;

    public void Exibir(AmbienteDoRepositorio? aberto)
    {
        ambiente = aberto;
        if (aberto is not null && cadastro.Buscar(aberto.IdDoRepositorio) is { } repositorio)
        {
            Porta = repositorio.ConfiguracaoDeDebug.Porta.ToString(CultureInfo.InvariantCulture);
        }
    }

    public void IniciarFechamento() => fechando = true;

    public void ConcluirFechamento() => fechando = false;

    public async Task FecharRepositorioAsync()
    {
        await sessao.FecharRepositorioAsync();
        if (ConectarCommand.ExecutionTask is { } conexao)
        {
            await conexao.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    [RelayCommand(CanExecute = nameof(PodeConectar))]
    private async Task ConectarAsync()
    {
        if (fechando)
        {
            notificador.Informar("O repositório está sendo fechado. A depuração não será iniciada.");
            return;
        }

        if (ambiente is not { } aberto || cadastro.Buscar(aberto.IdDoRepositorio) is not { } repositorio)
        {
            notificador.Informar("Abra um repositório antes de conectar.");
            return;
        }

        if (!int.TryParse(Porta, NumberStyles.None, CultureInfo.InvariantCulture, out var numero) || numero is < 1 or > 65535)
        {
            notificador.Informar("Informe uma porta de debug entre 1 e 65535.");
            return;
        }

        if (numero != repositorio.ConfiguracaoDeDebug.Porta)
        {
            Resultado salvo;
            try
            {
                salvo = await cadastro.AlterarPortaDeDebugAsync(repositorio.Id, numero);
            }
            catch (FalhaDeOperacaoException falha)
            {
                salvo = Resultado.Falha($"Não foi possível salvar a porta de debug. {falha.Message}");
            }

            if (!salvo.Sucesso)
            {
                notificador.Informar(salvo.Mensagem);
                return;
            }
        }

        if (fechando || !ReferenceEquals(ambiente, aberto))
        {
            notificador.Informar("O repositório foi fechado. A depuração não será iniciada.");
            return;
        }

        Situacao = $"Conectando a {repositorio.NomeOriginal} na porta {numero}.";
        notificador.Informar(Situacao);
        var conectado = await sessao.ConectarAsync(repositorio, numero);
        codigo.AtualizarBreakpoints();
        if (conectado.Sucesso && sessao.Estado == EstadoDaSessao.EmExecucao)
        {
            Situacao = conectado.Mensagem;
        }
        else if (!conectado.Sucesso)
        {
            Situacao = $"{conectado.Mensagem} {SituacaoDesconectada}";
        }

        notificador.Informar(conectado.Mensagem);
    }

    [RelayCommand(CanExecute = nameof(PodeDesconectar))]
    private Task DesconectarAsync() => InformarAsync(sessao.DesconectarAsync());

    [RelayCommand(CanExecute = nameof(EstaPausada))]
    private Task ContinuarAsync() => InformarSemRepetirAParadaAsync(sessao.ContinuarAsync());

    [RelayCommand(CanExecute = nameof(EstaEmExecucao))]
    private Task PausarAsync() => InformarSemRepetirAParadaAsync(sessao.PausarAsync());

    [RelayCommand(CanExecute = nameof(EstaPausada))]
    private Task PassarPorAsync() => InformarSemRepetirAParadaAsync(sessao.AvancarAsync(TipoDePasso.PassarPor));

    [RelayCommand(CanExecute = nameof(EstaPausada))]
    private Task EntrarAsync() => InformarSemRepetirAParadaAsync(sessao.AvancarAsync(TipoDePasso.Entrar));

    [RelayCommand(CanExecute = nameof(EstaPausada))]
    private Task SairAsync() => InformarSemRepetirAParadaAsync(sessao.AvancarAsync(TipoDePasso.Sair));

    [RelayCommand(CanExecute = nameof(EstaPausada))]
    private async Task IrAoPontoDeParadaAsync()
    {
        if (sessao.Parada is not { } parada)
        {
            notificador.Informar("A aplicação não está pausada.");
            return;
        }

        var geracao = geracaoDaPausa;
        var observacao = await AbrirLocalAsync(parada.Local, parada.Evento.Local.Linha, geracao);
        if (geracao != geracaoDaPausa)
        {
            return;
        }

        var descricao = SessaoDeDepuracao.DescreverParada(parada);
        notificador.Informar(observacao is null || parada.Local.Situacao != SituacaoDoLocal.Encontrado
            ? descricao
            : $"{descricao} {observacao}");
    }

    [RelayCommand]
    private async Task IrAoQuadroAsync(QuadroViewModel? quadro)
    {
        if (quadro is null)
        {
            return;
        }

        var geracao = geracaoDaPausa;
        var local = sessao.Resolver(quadro.Quadro.Local);
        var observacao = await AbrirLocalAsync(local, quadro.Quadro.Local.Linha, geracao);
        if (geracao != geracaoDaPausa)
        {
            return;
        }

        notificador.Informar(observacao is null ? $"{quadro.Descricao}." : $"{quadro.Descricao}. {observacao}");
    }

    public Task EncerrarAsync() => sessao.EncerrarAsync();

    public Task ExecutarAtalhoAsync(Func<DepuracaoViewModel, IAsyncRelayCommand> comando)
    {
        var escolhido = comando(this);
        if (escolhido.IsRunning)
        {
            return Task.CompletedTask;
        }

        if (escolhido.CanExecute(null))
        {
            return escolhido.ExecuteAsync(null);
        }

        notificador.Informar(sessao.Estado switch
        {
            EstadoDaSessao.Desconectada => "Nenhuma sessão de depuração conectada. Use F5 ou o botão Conectar na aba Debug.",
            EstadoDaSessao.Conectando => "A conexão ainda está em andamento.",
            EstadoDaSessao.EmExecucao => "A aplicação está em execução. Use F6 para pausar.",
            _ => "A aplicação está pausada. Use F5 para continuar.",
        });
        return Task.CompletedTask;
    }

    partial void OnQuadroSelecionadoChanged(QuadroViewModel? value)
    {
        Variaveis.Clear();
        if (value is not null)
        {
            _ = CarregarVariaveisAsync(value);
        }
    }

    private bool PodeConectar() => sessao.Estado == EstadoDaSessao.Desconectada;

    private bool PodeDesconectar() => sessao.Estado is EstadoDaSessao.EmExecucao or EstadoDaSessao.Pausada;

    private bool EstaPausada() => sessao.Estado == EstadoDaSessao.Pausada;

    private bool EstaEmExecucao() => sessao.Estado == EstadoDaSessao.EmExecucao;

    private async Task InformarAsync(Task<Resultado> comando)
    {
        var resultado = await comando;
        notificador.Informar(resultado.Mensagem);
    }

    private async Task InformarSemRepetirAParadaAsync(Task<Resultado> comando)
    {
        var resultado = await comando;
        if (!resultado.Sucesso || sessao.Estado != EstadoDaSessao.Pausada)
        {
            notificador.Informar(resultado.Mensagem);
        }
    }

    private void AoMudarEstado()
    {
        ConectarCommand.NotifyCanExecuteChanged();
        DesconectarCommand.NotifyCanExecuteChanged();
        ContinuarCommand.NotifyCanExecuteChanged();
        PausarCommand.NotifyCanExecuteChanged();
        PassarPorCommand.NotifyCanExecuteChanged();
        EntrarCommand.NotifyCanExecuteChanged();
        SairCommand.NotifyCanExecuteChanged();
        IrAoPontoDeParadaCommand.NotifyCanExecuteChanged();
        if (sessao.Estado == EstadoDaSessao.Pausada)
        {
            return;
        }

        geracaoDaPausa++;
        Pilha.Clear();
        Variaveis.Clear();
        QuadroSelecionado = null;
        codigo.IndicarPausa(null);
        Situacao = sessao.Estado switch
        {
            EstadoDaSessao.EmExecucao => $"Em execução, conectado a {sessao.Repositorio?.NomeOriginal}.",
            EstadoDaSessao.Conectando => Situacao,
            _ => SituacaoDesconectada,
        };
        if (sessao.Estado == EstadoDaSessao.Desconectada)
        {
            codigo.AtualizarBreakpoints();
        }
    }

    private async Task AoPararAsync(ParadaAtual parada)
    {
        var geracao = ++geracaoDaPausa;
        var descricao = SessaoDeDepuracao.DescreverParada(parada);
        Situacao = descricao;
        codigo.IndicarPausa(parada.Local.Arquivo is { } arquivo && sessao.Repositorio is { } repositorio
            ? new PontoDeParada(repositorio.Id, arquivo, parada.Evento.Local.Linha)
            : null);

        var falhaAoAbrir = await AbrirLocalAsync(parada.Local, parada.Evento.Local.Linha, geracao);
        if (geracao != geracaoDaPausa)
        {
            return;
        }

        notificador.Informar(falhaAoAbrir is null || parada.Local.Situacao != SituacaoDoLocal.Encontrado
            ? descricao
            : $"{descricao} {falhaAoAbrir}");
        await CarregarPilhaAsync(geracao);
    }

    private async Task CarregarPilhaAsync(int geracao)
    {
        try
        {
            var quadros = await sessao.ObterPilhaAsync();
            if (geracao != geracaoDaPausa)
            {
                return;
            }

            Pilha.Clear();
            foreach (var quadro in quadros)
            {
                Pilha.Add(new QuadroViewModel(quadro));
            }

            QuadroSelecionado = Pilha.FirstOrDefault();
        }
        catch (FalhaDeOperacaoException falha) when (geracao == geracaoDaPausa)
        {
            notificador.Informar($"Não foi possível obter a pilha de chamadas. {falha.Message}");
        }
        catch (FalhaDeOperacaoException)
        {
        }
    }

    private async Task CarregarVariaveisAsync(QuadroViewModel quadro)
    {
        var geracao = geracaoDaPausa;
        try
        {
            var resultado = await sessao.ObterVariaveisAsync(quadro.Quadro.Indice);
            if (geracao != geracaoDaPausa || !ReferenceEquals(QuadroSelecionado, quadro))
            {
                return;
            }

            Variaveis.Clear();
            foreach (var variavel in resultado.Variaveis)
            {
                Variaveis.Add(new VariavelViewModel(variavel, ExpandirAsync));
            }

            if (resultado.InformacaoLocalAusente)
            {
                Variaveis.Add(VariavelViewModel.Aviso("Variáveis locais indisponíveis: a classe foi compilada sem informação de depuração. Compile com -g."));
            }
        }
        catch (FalhaDeOperacaoException falha) when (geracao == geracaoDaPausa && ReferenceEquals(QuadroSelecionado, quadro))
        {
            notificador.Informar($"Não foi possível obter as variáveis. {falha.Message}");
        }
        catch (FalhaDeOperacaoException)
        {
        }
    }

    private async Task<IReadOnlyList<VariavelInspecionada>> ExpandirAsync(long objetoId)
    {
        var geracao = geracaoDaPausa;
        var campos = await sessao.ExpandirAsync(objetoId);
        return geracao == geracaoDaPausa
            ? campos
            : throw new FalhaDeOperacaoException("A pausa mudou antes de o objeto ser expandido.");
    }

    private async Task<string?> AbrirLocalAsync(LocalNoRepositorio local, int linha, int geracao)
    {
        if (sessao.Repositorio is not { } repositorio)
        {
            return "Nenhuma sessão de depuração conectada.";
        }

        if (local.Situacao == SituacaoDoLocal.Ambiguo)
        {
            return $"O arquivo existe em {local.Candidatos.Count} módulos: {string.Join(", ", local.Candidatos)}. Abra o desejado com Ctrl+P.";
        }

        if (local.Situacao == SituacaoDoLocal.Ausente)
        {
            return "O código deste local não está no repositório.";
        }

        var aberto = await codigo.AbrirNaLinhaAsync(repositorio, local.Arquivo!, linha, () => geracao == geracaoDaPausa);
        return string.IsNullOrEmpty(aberto.Mensagem) ? null : aberto.Mensagem;
    }

    private void AoReceberAviso(string aviso)
    {
        if (sessao.Estado == EstadoDaSessao.Desconectada)
        {
            Situacao = $"{aviso} {SituacaoDesconectada}";
        }

        notificador.Informar(aviso);
    }
}
