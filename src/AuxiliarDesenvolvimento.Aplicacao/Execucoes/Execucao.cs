namespace AuxiliarDesenvolvimento.Aplicacao.Execucoes;

public enum TipoDeExecucao
{
    Build,
    Sincronizacao,
    Aplicacao,
}

public enum SituacaoDaExecucao
{
    EmExecucao,
    Concluida,
    Falhou,
    FalhaAoIniciar,
    Cancelada,
}

public enum TerminoDoProcesso
{
    Encerrado,
    FalhaAoIniciar,
    Cancelado,
}

public sealed record LinhaDeSaida(string Texto, bool DaSaidaDeErro);

public sealed record ResultadoDoProcesso(TerminoDoProcesso Termino, int? CodigoDeSaida, string? MotivoDaFalhaAoIniciar = null)
{
    public static ResultadoDoProcesso Encerrado(int codigoDeSaida) => new(TerminoDoProcesso.Encerrado, codigoDeSaida);

    public static ResultadoDoProcesso Cancelado() => new(TerminoDoProcesso.Cancelado, null);

    public static ResultadoDoProcesso NaoIniciado(string motivo) => new(TerminoDoProcesso.FalhaAoIniciar, null, motivo);
}

public sealed record ResumoDaExecucao(SituacaoDaExecucao Situacao, string MensagemFinal, int? LinhaDaCausa = null);

public sealed class Execucao(Guid idDoRepositorio, string nomeDoRepositorio, TipoDeExecucao tipo, string descricao, string? comando = null) : IProgress<LinhaDeSaida>
{
    private readonly List<LinhaDeSaida> linhas = [];
    private readonly CancellationTokenSource cancelamento = new();
    private readonly Lock trava = new();
    private volatile ResumoDaExecucao resumo = new(SituacaoDaExecucao.EmExecucao, "Em execução.");

    public event EventHandler<LinhaDeSaida>? LinhaRecebida;

    public Guid IdDoRepositorio { get; } = idDoRepositorio;

    public string NomeDoRepositorio { get; } = nomeDoRepositorio;

    public TipoDeExecucao Tipo { get; } = tipo;

    public string Descricao { get; } = descricao;

    public string? Comando { get; } = comando;

    public DateTimeOffset Inicio { get; } = DateTimeOffset.Now;

    public DateTimeOffset? Termino { get; private set; }

    private volatile string? logNoRepositorio;
    private volatile string? logNoHistorico;

    public string? MensagemDoLog => logNoRepositorio is null && logNoHistorico is null
        ? null
        : string.Join(" ", new[] { logNoRepositorio, logNoHistorico }.OfType<string>());

    public ResumoDaExecucao Resumo => resumo;

    public bool EmExecucao => Resumo.Situacao == SituacaoDaExecucao.EmExecucao;

    public CancellationToken TokenDeCancelamento => cancelamento.Token;

    public IReadOnlyList<LinhaDeSaida> Linhas => LerLinhasAPartirDe(0);

    public IReadOnlyList<LinhaDeSaida> LerLinhasAPartirDe(int indice)
    {
        lock (trava)
        {
            return indice < linhas.Count ? linhas.GetRange(indice, linhas.Count - indice) : [];
        }
    }

    public void Report(LinhaDeSaida linha)
    {
        lock (trava)
        {
            linhas.Add(linha);
        }

        LinhaRecebida?.Invoke(this, linha);
    }

    public bool Cancelar()
    {
        if (!EmExecucao)
        {
            return false;
        }

        cancelamento.Cancel();
        return true;
    }

    public void Concluir(ResumoDaExecucao final)
    {
        Termino = DateTimeOffset.Now;
        resumo = final;
    }

    public void RegistrarLogNoRepositorio(string mensagem) => logNoRepositorio = mensagem;

    public void RegistrarLogNoHistorico(string mensagem) => logNoHistorico = mensagem;
}
