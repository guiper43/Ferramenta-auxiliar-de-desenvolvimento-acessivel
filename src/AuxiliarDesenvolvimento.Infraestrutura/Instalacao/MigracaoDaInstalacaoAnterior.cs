using AuxiliarDesenvolvimento.Infraestrutura.Processos;

namespace AuxiliarDesenvolvimento.Infraestrutura.Instalacao;

public static class MigracaoDaInstalacaoAnterior
{
    public const string ArquivoDoCadastro = "repositorios.json";

    public static string PastaPadrao(string pastaLocalDoUsuario) => Path.Combine(pastaLocalDoUsuario, "Programs", "FADDA");

    public static string? Migrar(PastasDoUsuario pastas, string pastaAnterior)
    {
        var dadosAnteriores = Path.Combine(pastaAnterior, "dados");
        if (!pastas.EhInstalacao
            || Directory.Exists(pastas.Dados)
            || !File.Exists(Path.Combine(dadosAnteriores, ArquivoDoCadastro)))
        {
            return null;
        }

        var temporaria = $"{pastas.Dados}.{Guid.NewGuid():N}.tmp";
        try
        {
            CopiarPasta(dadosAnteriores, temporaria);
            CopiarScripts(Path.Combine(pastaAnterior, "scripts"), pastas.Scripts);
            Directory.Move(temporaria, pastas.Dados);
            return $"Cadastro trazido da instalação anterior em {pastaAnterior}. A pasta antiga foi mantida. Antes de apagá-la, confira se nenhum repositório ou ContextPath fica dentro dela.";
        }
        catch (Exception erro) when (erro is IOException or UnauthorizedAccessException)
        {
            ApagarSemFalhar(temporaria);
            return $"Não foi possível trazer o cadastro da instalação anterior em {pastaAnterior}: {erro.Message}";
        }
    }

    private static void CopiarPasta(string origem, string destino)
    {
        Directory.CreateDirectory(destino);
        foreach (var arquivo in Directory.EnumerateFiles(origem))
        {
            File.Copy(arquivo, Path.Combine(destino, Path.GetFileName(arquivo)));
        }
    }

    private static void CopiarScripts(string origem, string destino)
    {
        var pacoteConsiderado = Path.Combine(destino, ScriptDeSincronizacaoNaPasta.NomeDoPacoteConsiderado);
        if (File.Exists(pacoteConsiderado))
        {
            File.Delete(pacoteConsiderado);
        }

        foreach (var nome in (string[])[ScriptDeSincronizacaoNaPasta.NomeDoArquivo, ScriptDeSincronizacaoNaPasta.NomeDaVersaoAnterior])
        {
            var arquivo = Path.Combine(origem, nome);
            var copia = Path.Combine(destino, nome);
            if (File.Exists(arquivo))
            {
                Directory.CreateDirectory(destino);
                File.Copy(arquivo, copia, overwrite: true);
            }
        }
    }

    private static void ApagarSemFalhar(string pasta)
    {
        try
        {
            if (Directory.Exists(pasta))
            {
                Directory.Delete(pasta, recursive: true);
            }
        }
        catch (Exception erro) when (erro is IOException or UnauthorizedAccessException)
        {
        }
    }
}
