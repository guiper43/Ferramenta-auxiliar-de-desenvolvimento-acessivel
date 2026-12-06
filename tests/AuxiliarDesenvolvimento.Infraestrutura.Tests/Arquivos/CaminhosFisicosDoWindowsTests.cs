using System.Diagnostics;
using AuxiliarDesenvolvimento.Infraestrutura.Arquivos;

namespace AuxiliarDesenvolvimento.Infraestrutura.Tests.Arquivos;

public sealed class CaminhosFisicosDoWindowsTests : IDisposable
{
    private readonly PastaTemporaria pasta = new();
    private readonly CaminhosFisicosDoWindows caminhosFisicos = new();
    private readonly List<string> links = [];

    public void Dispose()
    {
        foreach (var link in Enumerable.Reverse(links))
        {
            Directory.Delete(link);
        }

        pasta.Dispose();
    }

    [Fact]
    public void ResolveJuncaoELinkRelativoComoOWindows()
    {
        var raiz = pasta.Combinar("repo");
        var sub = Path.Combine(raiz, "sub");
        Directory.CreateDirectory(sub);
        Directory.CreateDirectory(Path.Combine(raiz, "historico"));
        Directory.CreateDirectory(pasta.Combinar("historico"));
        var juncao = pasta.Combinar("alias");
        CriarLink("/J", juncao, sub);
        CriarLink("/D", Path.Combine(sub, "logs"), @"..\historico");

        var historicoPelaJuncao = Path.Combine(juncao, "logs");
        File.WriteAllText(Path.Combine(historicoPelaJuncao, "marca.txt"), string.Empty);
        var destinoReal = File.Exists(Path.Combine(raiz, "historico", "marca.txt")) ? Path.Combine(raiz, "historico") : pasta.Combinar("historico");

        Assert.True(File.Exists(Path.Combine(destinoReal, "marca.txt")));
        Assert.Equal(caminhosFisicos.Resolver(Path.Combine(destinoReal, "novo")), caminhosFisicos.Resolver(Path.Combine(historicoPelaJuncao, "novo")));
        Assert.Equal(caminhosFisicos.Resolver(sub), caminhosFisicos.Resolver(juncao));
    }

    [Fact]
    public void ResolveUnidadeCriadaComSubst()
    {
        var raiz = pasta.Combinar("repo");
        Directory.CreateDirectory(raiz);
        var unidade = UnidadeLivre();
        Executar("subst", unidade, raiz);
        try
        {
            Assert.Equal(caminhosFisicos.Resolver(Path.Combine(raiz, "logs")), caminhosFisicos.Resolver(unidade + @"\logs"));
        }
        finally
        {
            Executar("subst", unidade, "/D");
        }
    }

    [Fact]
    public void DevolveOCaminhoSemPrefixoEConservaOsSegmentosInexistentes()
    {
        var raiz = pasta.Combinar("repo");
        Directory.CreateDirectory(raiz);

        Assert.Equal(raiz, caminhosFisicos.Resolver(raiz), ignoreCase: true);
        Assert.Equal(Path.Combine(raiz, "a", "b"), caminhosFisicos.Resolver(Path.Combine(raiz, "a", "b")), ignoreCase: true);
    }

    private static string UnidadeLivre() =>
        Enumerable.Range('M', 'Z' - 'M' + 1).Select(letra => $"{(char)letra}:").First(letra => !Directory.Exists(letra + @"\"));

    private void CriarLink(string tipo, string link, string alvo)
    {
        Executar("cmd.exe", "/c", "mklink", tipo, link, alvo);
        links.Add(link);
    }

    private static void Executar(string programa, params string[] argumentos)
    {
        using var processo = Process.Start(new ProcessStartInfo(programa, argumentos)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
        })!;
        processo.StandardOutput.ReadToEnd();
        processo.WaitForExit();
        Assert.Equal(0, processo.ExitCode);
    }
}
