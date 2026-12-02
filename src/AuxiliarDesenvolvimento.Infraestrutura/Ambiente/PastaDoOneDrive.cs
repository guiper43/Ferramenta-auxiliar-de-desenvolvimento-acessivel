namespace AuxiliarDesenvolvimento.Infraestrutura.Ambiente;

public static class PastaDoOneDrive
{
    private static readonly string[] VariaveisEmOrdemDePreferencia = ["OneDriveCommercial", "OneDrive"];

    public static string? Localizar() => Localizar(Environment.GetEnvironmentVariable);

    public static string? Localizar(Func<string, string?> lerVariavel) =>
        VariaveisEmOrdemDePreferencia
            .Select(lerVariavel)
            .FirstOrDefault(pasta => !string.IsNullOrWhiteSpace(pasta) &&
                Path.IsPathFullyQualified(pasta) &&
                Directory.Exists(pasta));
}
