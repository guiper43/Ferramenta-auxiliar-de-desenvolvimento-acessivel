namespace AuxiliarDesenvolvimento.Aplicacao.Repositorios;

public static class NomeOriginal
{
    public static string? ExtrairDoRemoto(string? urlDoRemoto)
    {
        if (string.IsNullOrWhiteSpace(urlDoRemoto))
        {
            return null;
        }

        var texto = urlDoRemoto.Trim();
        var caminho = Uri.TryCreate(texto, UriKind.Absolute, out var uri) && !uri.IsFile
            ? Uri.UnescapeDataString(uri.AbsolutePath)
            : texto;
        var semBarraFinal = caminho.TrimEnd('/', '\\');
        var inicioDoNome = semBarraFinal.LastIndexOfAny(['/', '\\', ':']) + 1;
        var nome = semBarraFinal[inicioDoNome..];
        if (nome.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
        {
            nome = nome[..^".git".Length];
        }

        return EhValido(nome) ? nome : null;
    }

    public static bool EhValido(string? nome) =>
        !string.IsNullOrWhiteSpace(nome)
        && nome == nome.Trim()
        && nome.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
        && nome is not ("." or "..");
}
