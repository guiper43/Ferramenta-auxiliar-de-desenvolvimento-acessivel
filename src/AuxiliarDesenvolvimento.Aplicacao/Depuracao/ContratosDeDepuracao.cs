namespace AuxiliarDesenvolvimento.Aplicacao.Depuracao;

public interface IJavaDebugger : IAsyncDisposable
{
    event EventHandler<EventoDeDepuracao>? EventoRecebido;

    bool Ativo { get; }

    Task<string> ConectarAsync(int porta, CancellationToken cancelamento = default);

    Task DefinirBreakpointAsync(string arquivo, int linha, CancellationToken cancelamento = default);

    Task RemoverBreakpointAsync(string arquivo, int linha, CancellationToken cancelamento = default);

    Task LiberarInicioAsync(CancellationToken cancelamento = default);

    Task ContinuarAsync(CancellationToken cancelamento = default);

    Task PausarAsync(CancellationToken cancelamento = default);

    Task AvancarAsync(TipoDePasso passo, CancellationToken cancelamento = default);

    Task<IReadOnlyList<QuadroDaPilha>> ObterPilhaAsync(CancellationToken cancelamento = default);

    Task<VariaveisDoQuadro> ObterVariaveisAsync(int quadro, CancellationToken cancelamento = default);

    Task<IReadOnlyList<VariavelInspecionada>> ExpandirAsync(long objetoId, CancellationToken cancelamento = default);

    Task DesconectarAsync(CancellationToken cancelamento = default);
}

public interface IFabricaDeDepurador
{
    IJavaDebugger Criar();
}

public enum TipoDePasso
{
    PassarPor,
    Entrar,
    Sair,
}

public enum EstadoDoBreakpoint
{
    Pendente,
    Ativo,
    Indisponivel,
}

public sealed record LocalDeExecucao(string Classe, string Metodo, string? Arquivo, int Linha);

public sealed record QuadroDaPilha(int Indice, LocalDeExecucao Local);

public sealed record VariavelInspecionada(string Nome, string Tipo, string Valor, long? ObjetoId);

public sealed record VariaveisDoQuadro(IReadOnlyList<VariavelInspecionada> Variaveis, bool InformacaoLocalAusente);

public abstract record EventoDeDepuracao;

public sealed record ExecucaoParada(string Motivo, string Thread, string? PassoInterrompido, LocalDeExecucao Local) : EventoDeDepuracao;

public sealed record BreakpointAtualizado(string Arquivo, int Linha, EstadoDoBreakpoint Estado, string? Classe, string? Detalhe) : EventoDeDepuracao;

public sealed record SessaoEncerrada(string Motivo) : EventoDeDepuracao;
