using AuxiliarDesenvolvimento.Aplicacao.Execucoes;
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

        var listados = await git.ListarArquivosAsync(repositorio.CaminhoLocal, cancelamento);
        List<string> arquivos = [.. listados.Where(caminho => !caminho.EndsWith('/')).Select(caminho => caminho.Replace('\\', '/'))];
        var evidenciasNaoListadas = EvidenciasPresentes(repositorio).Where(evidencia => !arquivos.Contains(evidencia, StringComparer.OrdinalIgnoreCase));
        return BuscaDeArquivos.RemoverIgnorados([.. arquivos, .. evidenciasNaoListadas]);
    }

    private static IEnumerable<string> EvidenciasPresentes(Repositorio repositorio) =>
        LogDeBuild.EvidenciasNoRepositorio.Where(evidencia => File.Exists(Path.Combine(repositorio.CaminhoLocal, evidencia)));

    public async Task<IReadOnlyList<string>> ListarAsync(EspacoDeTrabalho espaco, CancellationToken cancelamento = default)
    {
        if (!espaco.EhPacote)
        {
            return await ListarAsync(espaco.Aberto, cancelamento);
        }

        if (!Directory.Exists(espaco.Aberto.CaminhoLocal))
        {
            throw new FalhaDeOperacaoException($"A pasta do pacote {espaco.Aberto.NomeOriginal} não foi encontrada.");
        }

        var listagens = await Task.WhenAll(espaco.Repositorios.Select(async membro =>
            Directory.Exists(membro.Repositorio.CaminhoLocal)
                ? (await ListarAsync(membro.Repositorio, cancelamento)).Select(membro.CaminhoNoEspaco)
                : []));
        var raizesDosMembros = espaco.Repositorios.Select(membro => membro.Prefixo).Where(prefixo => prefixo.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. listagens.SelectMany(caminhos => caminhos).Where(caminho => !raizesDosMembros.Contains(caminho)).Distinct(StringComparer.Ordinal)];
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
