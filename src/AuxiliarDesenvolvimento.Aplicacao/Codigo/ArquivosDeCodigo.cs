using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao.Codigo;

public interface ILeitorDeCodigo
{
    Task<string> LerAsync(string caminho, CancellationToken cancelamento = default);
}

public sealed record ArquivoDeCodigo(Guid Repositorio, string CaminhoRelativo, TextoDeCodigo Texto)
{
    public string Nome => Path.GetFileName(CaminhoRelativo);
}

public sealed class ArquivosDeCodigo(IGitRepositoryInfo git, ILeitorDeCodigo leitor)
{
    public async Task<IReadOnlyList<string>> ListarAsync(Repositorio repositorio, CancellationToken cancelamento = default)
    {
        if (!Directory.Exists(repositorio.CaminhoLocal))
        {
            throw new FalhaDeOperacaoException($"A pasta de {repositorio.NomeOriginal} não foi encontrada. Use Localizar repositório.");
        }

        return BuscaDeArquivos.RemoverIgnorados(await git.ListarArquivosAsync(repositorio.CaminhoLocal, cancelamento));
    }

    public async Task<Resultado<ArquivoDeCodigo>> AbrirAsync(Repositorio repositorio, string caminhoRelativo, CancellationToken cancelamento = default)
    {
        var raiz = Path.GetFullPath(repositorio.CaminhoLocal);
        var caminho = Path.GetFullPath(Path.Combine(raiz, caminhoRelativo));
        if (!Caminhos.ContemOuCoincide(raiz, caminho) || Caminhos.SaoIguais(raiz, caminho))
        {
            return Resultado<ArquivoDeCodigo>.Falha($"{caminhoRelativo} está fora de {repositorio.NomeOriginal}.");
        }

        if (!LinksPermanecemNaRaiz(raiz, caminho))
        {
            return Resultado<ArquivoDeCodigo>.Falha($"{caminhoRelativo} é um link que aponta para fora de {repositorio.NomeOriginal}.");
        }

        try
        {
            var conteudo = await leitor.LerAsync(caminho, cancelamento);
            var arquivo = new ArquivoDeCodigo(repositorio.Id, caminhoRelativo.Replace('\\', '/'), new TextoDeCodigo(conteudo));
            return Resultado<ArquivoDeCodigo>.Ok(arquivo, $"{arquivo.Nome} aberto, {arquivo.Texto.TotalDeLinhas} linhas.");
        }
        catch (FalhaDeOperacaoException falha)
        {
            return Resultado<ArquivoDeCodigo>.Falha($"Não foi possível abrir {caminhoRelativo}. {falha.Message}");
        }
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
