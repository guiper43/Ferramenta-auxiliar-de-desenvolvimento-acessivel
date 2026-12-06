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
        var resolvido = CaminhoNoRepositorio.Resolver(repositorio, caminhoRelativo);
        if (!resolvido.Sucesso)
        {
            return Resultado<ArquivoDeCodigo>.Falha(resolvido.Mensagem);
        }

        var caminho = resolvido.Valor!;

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
}
