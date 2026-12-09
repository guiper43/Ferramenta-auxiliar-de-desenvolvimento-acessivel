using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao.Codigo;

public static class CaminhoNoRepositorio
{
    public static Resultado<string> Resolver(Repositorio repositorio, string caminhoRelativo)
    {
        var raiz = Path.GetFullPath(repositorio.CaminhoLocal);
        var caminho = Path.GetFullPath(Path.Combine(raiz, caminhoRelativo));
        if (!Caminhos.ContemOuCoincide(raiz, caminho) || Caminhos.SaoIguais(raiz, caminho))
        {
            return Resultado<string>.Falha($"{caminhoRelativo} está fora de {repositorio.NomeOriginal}.");
        }

        if (!LinksPermanecemNaRaiz(raiz, caminho))
        {
            return Resultado<string>.Falha($"{caminhoRelativo} é um link que aponta para fora de {repositorio.NomeOriginal}.");
        }

        return Resultado<string>.Ok(caminho, caminho);
    }

    private static bool LinksPermanecemNaRaiz(string raiz, string caminho)
    {
        try
        {
            string[] raizes = [raiz, DestinoFinal(new DirectoryInfo(raiz)) ?? raiz];
            var atual = raiz;
            foreach (var parte in Path.GetRelativePath(raiz, caminho).Split(Path.DirectorySeparatorChar))
            {
                atual = Path.Combine(atual, parte);
                FileSystemInfo item = Directory.Exists(atual) ? new DirectoryInfo(atual) : new FileInfo(atual);
                if (DestinoFinal(item) is { } destino && !raizes.Any(possivel => Caminhos.ContemOuCoincide(possivel, destino)))
                {
                    return false;
                }
            }

            return true;
        }
        catch (Exception excecao) when (excecao is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static string? DestinoFinal(FileSystemInfo item) =>
        item.LinkTarget is null ? null : item.ResolveLinkTarget(returnFinalTarget: true)?.FullName;
}
