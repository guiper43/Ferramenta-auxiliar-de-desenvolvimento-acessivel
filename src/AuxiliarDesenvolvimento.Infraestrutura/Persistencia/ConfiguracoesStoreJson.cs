using AuxiliarDesenvolvimento.Aplicacao;

namespace AuxiliarDesenvolvimento.Infraestrutura.Persistencia;

public sealed class ConfiguracoesStoreJson(string pastaDeDados, CaminhosPortateis caminhosPortateis) : IConfiguracoesStore
{
    public const int VersaoDoFormato = 1;

    private readonly ArquivoJsonAtomico<ArquivoDeConfiguracoes> arquivo = new(Path.Combine(pastaDeDados, "configuracoes.json"));

    public async Task<ConfiguracoesDaAplicacao> CarregarAsync(CancellationToken cancelamento = default)
    {
        var leitura = await arquivo.LerAsync(cancelamento);
        if (leitura.Dados is not { } dados)
        {
            return ConfiguracoesDaAplicacao.Vazia;
        }

        return new ConfiguracoesDaAplicacao(DoArquivo(dados.PastaDePublicacao), DoArquivo(dados.CaminhoDoScriptDeSincronizacao));
    }

    public Task SalvarAsync(ConfiguracoesDaAplicacao configuracoes, CancellationToken cancelamento = default) =>
        arquivo.GravarAsync(
            new ArquivoDeConfiguracoes(
                VersaoDoFormato,
                ParaArquivo(configuracoes.PastaDePublicacao),
                ParaArquivo(configuracoes.CaminhoDoScriptDeSincronizacao)),
            cancelamento);

    private string? DoArquivo(string? caminho) => caminho is null ? null : caminhosPortateis.DoArquivo(caminho);

    private string? ParaArquivo(string? caminho) => caminho is null ? null : caminhosPortateis.ParaArquivo(caminho);

    public sealed record ArquivoDeConfiguracoes(int Versao, string? PastaDePublicacao, string? CaminhoDoScriptDeSincronizacao);
}
