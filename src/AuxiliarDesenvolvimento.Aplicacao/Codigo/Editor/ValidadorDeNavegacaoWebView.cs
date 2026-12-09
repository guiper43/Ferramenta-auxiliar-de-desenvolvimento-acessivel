namespace AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

public static class ValidadorDeNavegacaoWebView
{
    public static bool NavegacaoPermitida(string? uriTexto, bool paginaJaCarregada)
    {
        if (paginaJaCarregada || string.IsNullOrWhiteSpace(uriTexto) || !Uri.TryCreate(uriTexto, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.Equals(uri.Host, ProtocoloDaPonte.HostVirtual, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return uri.IsDefaultPort;
    }
}
