namespace AuxiliarDesenvolvimento.Aplicacao.Repositorios;

public static class Caminhos
{
    public static bool SaoIguais(string primeiro, string segundo) =>
        string.Equals(Normalizar(primeiro), Normalizar(segundo), StringComparison.OrdinalIgnoreCase);

    public static bool ContemOuCoincide(string pasta, string caminho)
    {
        var relativo = Path.GetRelativePath(pasta, caminho);
        return !Path.IsPathRooted(relativo) &&
            relativo != ".." &&
            !relativo.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal);
    }

    private static string Normalizar(string caminho) =>
        Path.GetFullPath(caminho).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
}
