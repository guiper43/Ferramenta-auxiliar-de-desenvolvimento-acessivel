namespace AuxiliarDesenvolvimento.Aplicacao.Repositorios;

public sealed record Repositorio(
    Guid Id,
    string NomeOriginal,
    string CaminhoLocal,
    string DestinoContextPath,
    string? ComandoDeBuild,
    ConfiguracaoDeDebug ConfiguracaoDeDebug);

public sealed record ConfiguracaoDeDebug(int Porta)
{
    public static ConfiguracaoDeDebug Padrao { get; } = new(5005);
}
