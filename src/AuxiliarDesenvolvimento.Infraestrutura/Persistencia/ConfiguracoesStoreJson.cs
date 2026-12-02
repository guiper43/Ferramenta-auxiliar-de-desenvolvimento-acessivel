using AuxiliarDesenvolvimento.Aplicacao;

namespace AuxiliarDesenvolvimento.Infraestrutura.Persistencia;

public sealed class ConfiguracoesStoreJson(string pastaDeDados, CaminhosPortateis caminhosPortateis) : IConfiguracoesStore
{
    public const int VersaoDoFormato = 1;

    private readonly ArquivoJsonAtomico<ArquivoDeConfiguracoes> arquivo = new(Path.Combine(pastaDeDados, "configuracoes.json"));

    public async Task<ConfiguracoesDaAplicacao> CarregarAsync(CancellationToken cancelamento = default)
    {
        var leitura = await arquivo.LerAsync(cancelamento);
        if (leitura.Dados?.PastaDePublicacao is not { } pasta)
        {
            return ConfiguracoesDaAplicacao.Vazia;
        }

        return new ConfiguracoesDaAplicacao(caminhosPortateis.DoArquivo(pasta));
    }

    public Task SalvarAsync(ConfiguracoesDaAplicacao configuracoes, CancellationToken cancelamento = default) =>
        arquivo.GravarAsync(
            new ArquivoDeConfiguracoes(
                VersaoDoFormato,
                configuracoes.PastaDePublicacao is null ? null : caminhosPortateis.ParaArquivo(configuracoes.PastaDePublicacao)),
            cancelamento);

    public sealed record ArquivoDeConfiguracoes(int Versao, string? PastaDePublicacao);
}
