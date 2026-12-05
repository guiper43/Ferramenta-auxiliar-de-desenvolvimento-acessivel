using System.Text.Json;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Repositorios;

public sealed class AssociacaoDoContextPathTests : IDisposable
{
    private const string Raiz = @"C:\repos\servico";
    private const string OutraRaiz = @"D:\outro\servico";

    private readonly string destino = Directory.CreateTempSubdirectory("contextpath").FullName;

    public void Dispose() => Directory.Delete(destino, recursive: true);

    private void Registrar(string arquivo, string repositorio) =>
        File.WriteAllText(Path.Combine(destino, arquivo), JsonSerializer.Serialize(new { repository = repositorio }));

    [Fact]
    public void AceitaPastaInexistenteOuSoComATravaDoScript()
    {
        File.WriteAllText(Path.Combine(destino, "sync.lock"), string.Empty);

        Assert.Null(AssociacaoDoContextPath.Verificar(Path.Combine(destino, "nova"), Raiz));
        Assert.Null(AssociacaoDoContextPath.Verificar(destino, Raiz));
    }

    [Fact]
    public void AceitaDonoComARaizAtual()
    {
        Registrar("owner.json", Raiz);
        File.WriteAllText(Path.Combine(destino, "INDEX.md"), "índice");

        Assert.Null(AssociacaoDoContextPath.Verificar(destino, Raiz));
    }

    [Fact]
    public void AceitaEstadoComARaizAtualQuandoNaoHaDono()
    {
        Registrar("state.json", Raiz);

        Assert.Null(AssociacaoDoContextPath.Verificar(destino, Raiz));
    }

    [Fact]
    public void ODonoTemPrecedenciaSobreOEstado()
    {
        Registrar("owner.json", OutraRaiz);
        Registrar("state.json", Raiz);

        var erro = AssociacaoDoContextPath.Verificar(destino, Raiz);

        Assert.Contains($"pertence ao repositório em {OutraRaiz}", erro);
    }

    [Fact]
    public void RecusaEstadoDeOutraRaizMesmoComDonoCorreto()
    {
        Registrar("owner.json", Raiz.ToUpperInvariant());
        Registrar("state.json", OutraRaiz);

        var erro = AssociacaoDoContextPath.Verificar(destino, Raiz);

        Assert.Contains($"pertence ao repositório em {OutraRaiz}", erro);
    }

    [Fact]
    public void RecusaRegistroSemRepositorio()
    {
        File.WriteAllText(Path.Combine(destino, "owner.json"), """{ "Repository": 3 }""");

        var erro = AssociacaoDoContextPath.Verificar(destino, Raiz);

        Assert.Contains("não informa o repositório dono", erro);
    }

    [Fact]
    public void LeAPropriedadeDoRegistroSemDiferenciarMaiusculas()
    {
        File.WriteAllText(Path.Combine(destino, "owner.json"), JsonSerializer.Serialize(new { Repository = Raiz }));

        Assert.Null(AssociacaoDoContextPath.Verificar(destino, Raiz));
    }

    [Fact]
    public void RecusaRegistroIlegivel()
    {
        File.WriteAllText(Path.Combine(destino, "owner.json"), "{ quebrado");

        var erro = AssociacaoDoContextPath.Verificar(destino, Raiz);

        Assert.Contains("Não foi possível ler o registro", erro);
    }

    [Fact]
    public void RecusaDonoComOutraRaizInformandoARaizRegistrada()
    {
        Registrar("state.json", OutraRaiz);

        var erro = AssociacaoDoContextPath.Verificar(destino, Raiz);

        Assert.Contains($"pertence ao repositório em {OutraRaiz}", erro);
        Assert.Contains("não altera esse registro", erro);
    }

    [Fact]
    public void RecusaPastaNaoVaziaSemRegistro()
    {
        File.WriteAllText(Path.Combine(destino, "notas.txt"), "do usuário");

        var erro = AssociacaoDoContextPath.Verificar(destino, Raiz);

        Assert.Contains("não está vazia e não tem registro", erro);
    }
}
