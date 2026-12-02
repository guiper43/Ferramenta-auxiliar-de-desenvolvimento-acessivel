namespace AuxiliarDesenvolvimento.Aplicacao.Repositorios;

public static class Caminhos
{
    public static bool SaoIguais(string primeiro, string segundo) =>
        string.Equals(Normalizar(primeiro), Normalizar(segundo), StringComparison.OrdinalIgnoreCase);

    private static string Normalizar(string caminho) =>
        Path.GetFullPath(caminho).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
}
