using System.Text.Json;

namespace AuxiliarDesenvolvimento.Aplicacao.Repositorios;

public static class AssociacaoDoContextPath
{
    private const string RegistroDoDono = "owner.json";
    private const string RegistroDoEstado = "state.json";
    private const string TravaDoScript = "sync.lock";

    public static string? Verificar(string destino, string raiz)
    {
        try
        {
            return VerificarRegistro(destino, raiz);
        }
        catch (Exception excecao) when (excecao is IOException or UnauthorizedAccessException)
        {
            return $"Não foi possível ler a pasta do ContextPath {destino}: {excecao.Message}";
        }
    }

    private static string? VerificarRegistro(string destino, string raiz)
    {
        if (!Directory.Exists(destino))
        {
            return null;
        }

        var dono = Path.Combine(destino, RegistroDoDono);
        var estado = Path.Combine(destino, RegistroDoEstado);
        var temDono = File.Exists(dono);
        var registro = temDono ? dono : File.Exists(estado) ? estado : null;
        if (registro is null)
        {
            return EstaVazia(destino)
                ? null
                : $"A pasta {destino} não está vazia e não tem registro do repositório dono do ContextPath. O script não publica nela. Escolha uma pasta vazia ou um ContextPath já gerado para este repositório.";
        }

        var lido = Ler(registro);
        if (!lido.Legivel)
        {
            return $"Não foi possível ler o registro {registro}. O script não publica nessa pasta enquanto o registro não for restaurado.";
        }

        if (RecusaDono(destino, registro, lido.Repositorio, raiz) is { } recusa)
        {
            return recusa;
        }

        if (!temDono || !File.Exists(estado))
        {
            return null;
        }

        var doEstado = Ler(estado);
        return doEstado.Legivel ? RecusaDono(destino, estado, doEstado.Repositorio, raiz) : null;
    }

    private static string? RecusaDono(string destino, string registro, string? registrado, string raiz)
    {
        if (registrado is null)
        {
            return $"O registro {registro} não informa o repositório dono do ContextPath. O script não publica nessa pasta. Escolha outra pasta.";
        }

        return string.Equals(registrado, raiz, StringComparison.OrdinalIgnoreCase)
            ? null
            : $"O ContextPath {destino} pertence ao repositório em {registrado}. O aplicativo não altera esse registro. Escolha outra pasta.";
    }

    private static bool EstaVazia(string pasta) =>
        !Directory.EnumerateFileSystemEntries(pasta)
            .Any(entrada => !string.Equals(Path.GetFileName(entrada), TravaDoScript, StringComparison.OrdinalIgnoreCase));

    private static RegistroLido Ler(string registro)
    {
        try
        {
            using var documento = JsonDocument.Parse(File.ReadAllText(registro));
            if (documento.RootElement.ValueKind != JsonValueKind.Object)
            {
                return new RegistroLido(true, null);
            }

            var repositorio = documento.RootElement.EnumerateObject()
                .FirstOrDefault(propriedade => string.Equals(propriedade.Name, "repository", StringComparison.OrdinalIgnoreCase));
            return new RegistroLido(true, repositorio.Value.ValueKind == JsonValueKind.String ? repositorio.Value.GetString() : null);
        }
        catch (JsonException)
        {
            return new RegistroLido(false, null);
        }
    }

    private sealed record RegistroLido(bool Legivel, string? Repositorio);
}
