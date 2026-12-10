using AuxiliarDesenvolvimento.Aplicacao.Aplicacoes;
using AuxiliarDesenvolvimento.Aplicacao.Builds;

namespace AuxiliarDesenvolvimento.Aplicacao.Repositorios;

public sealed record Repositorio(
    Guid Id,
    string NomeOriginal,
    string CaminhoLocal,
    FerramentaDeBuild? FerramentaDeBuild,
    ConfiguracaoDeDebug ConfiguracaoDeDebug,
    string? CaminhoDoContextPath = null,
    string? PerfilDoSpring = null,
    IReadOnlyList<VariavelDeAmbiente>? VariaveisDeAmbiente = null,
    Guid? IdDoPacote = null,
    IReadOnlyList<Guid>? Membros = null,
    Guid? IdDoAtivo = null)
{
    public bool EhPacote => Membros is { Count: > 0 };
}

public sealed record ConfiguracaoDeDebug(int Porta)
{
    public static ConfiguracaoDeDebug Padrao { get; } = new(5005);
}
