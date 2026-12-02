using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Infraestrutura.Persistencia;

public sealed class CaminhosPortateis(string pastaDoAplicativo)
{
    private readonly string pastaBase = Path.GetFullPath(pastaDoAplicativo);

    public string ParaArquivo(string caminho)
    {
        var completo = Path.GetFullPath(caminho);
        var relativo = Path.GetRelativePath(pastaBase, completo);
        var dentroDaPasta = !Path.IsPathRooted(relativo)
            && relativo != ".."
            && !relativo.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal);
        return dentroDaPasta && !Caminhos.SaoIguais(completo, pastaBase) ? relativo : completo;
    }

    public string DoArquivo(string caminho) =>
        Path.IsPathRooted(caminho) ? caminho : Path.GetFullPath(Path.Combine(pastaBase, caminho));
}
