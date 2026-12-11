namespace AuxiliarDesenvolvimento.Infraestrutura.Instalacao;

public sealed record PastasDoUsuario(string Raiz, bool EhInstalacao)
{
    public const string MarcaDaInstalacao = "sq.version";
    public const string NomeDaPastaInstalada = "FADDA-dados";

    public string Dados => Path.Combine(Raiz, "dados");

    public string Scripts => Path.Combine(Raiz, "scripts");

    public static PastasDoUsuario Resolver(string pastaDoAplicativo, string pastaLocalDoUsuario) =>
        File.Exists(Path.Combine(pastaDoAplicativo, MarcaDaInstalacao))
            ? new PastasDoUsuario(Path.Combine(pastaLocalDoUsuario, NomeDaPastaInstalada), true)
            : new PastasDoUsuario(pastaDoAplicativo, false);
}
