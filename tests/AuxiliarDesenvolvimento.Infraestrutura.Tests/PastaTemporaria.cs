namespace AuxiliarDesenvolvimento.Infraestrutura.Tests;

internal sealed class PastaTemporaria : IDisposable
{
    public PastaTemporaria()
    {
        Caminho = Path.Combine(Path.GetTempPath(), "auxiliar-testes", Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(Caminho);
    }

    public string Caminho { get; }

    public string Combinar(params string[] partes) => Path.Combine([Caminho, .. partes]);

    public void Dispose()
    {
        foreach (var arquivo in Directory.EnumerateFiles(Caminho, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(arquivo, FileAttributes.Normal);
        }

        Directory.Delete(Caminho, recursive: true);
    }
}
