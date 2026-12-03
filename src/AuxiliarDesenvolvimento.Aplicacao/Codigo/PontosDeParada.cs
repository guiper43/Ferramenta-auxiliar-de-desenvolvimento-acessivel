namespace AuxiliarDesenvolvimento.Aplicacao.Codigo;

public sealed record PontoDeParada(Guid Repositorio, string Arquivo, int Linha);

public sealed class PontosDeParada
{
    private readonly HashSet<PontoDeParada> pontos = new(new ComparadorDePontos());

    public bool Alternar(Guid repositorio, string arquivo, int linha)
    {
        var ponto = new PontoDeParada(repositorio, Normalizar(arquivo), linha);
        if (pontos.Add(ponto))
        {
            return true;
        }

        pontos.Remove(ponto);
        return false;
    }

    public bool Contem(Guid repositorio, string arquivo, int linha) =>
        pontos.Contains(new PontoDeParada(repositorio, Normalizar(arquivo), linha));

    public IReadOnlySet<int> LinhasDe(Guid repositorio, string arquivo)
    {
        var normalizado = Normalizar(arquivo);
        return pontos
            .Where(ponto => ponto.Repositorio == repositorio && ponto.Arquivo.Equals(normalizado, StringComparison.OrdinalIgnoreCase))
            .Select(ponto => ponto.Linha)
            .ToHashSet();
    }

    public IReadOnlyList<PontoDeParada> DoRepositorio(Guid repositorio) =>
        [.. pontos
            .Where(ponto => ponto.Repositorio == repositorio)
            .OrderBy(ponto => ponto.Arquivo, StringComparer.OrdinalIgnoreCase)
            .ThenBy(ponto => ponto.Linha)];

    private static string Normalizar(string arquivo) => arquivo.Replace('\\', '/');

    private sealed class ComparadorDePontos : IEqualityComparer<PontoDeParada>
    {
        public bool Equals(PontoDeParada? x, PontoDeParada? y) =>
            x is not null && y is not null
            && x.Repositorio == y.Repositorio
            && x.Linha == y.Linha
            && x.Arquivo.Equals(y.Arquivo, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode(PontoDeParada ponto) =>
            HashCode.Combine(ponto.Repositorio, ponto.Linha, StringComparer.OrdinalIgnoreCase.GetHashCode(ponto.Arquivo));
    }
}
