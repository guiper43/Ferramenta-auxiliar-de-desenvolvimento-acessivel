using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Infraestrutura.Persistencia;

namespace AuxiliarDesenvolvimento.Infraestrutura.Tests.Persistencia;

public sealed class ArquivoJsonAtomicoTests : IDisposable
{
    private readonly PastaTemporaria pasta = new();

    public sealed record Exemplo(string Valor);

    public void Dispose() => pasta.Dispose();

    private ArquivoJsonAtomico<Exemplo> CriarArquivo() => new(pasta.Combinar("dados", "exemplo.json"));

    [Fact]
    public async Task RetornaVazioQuandoOArquivoNaoExiste()
    {
        var leitura = await CriarArquivo().LerAsync(CancellationToken.None);

        Assert.Null(leitura.Dados);
        Assert.False(leitura.RecuperadoDaCopia);
    }

    [Fact]
    public async Task GravaELeOConteudoSemDeixarArquivoTemporario()
    {
        var arquivo = CriarArquivo();

        await arquivo.GravarAsync(new Exemplo("primeiro"), CancellationToken.None);
        var leitura = await arquivo.LerAsync(CancellationToken.None);

        Assert.Equal("primeiro", leitura.Dados!.Valor);
        Assert.False(File.Exists(arquivo.Caminho + ".tmp"));
    }

    [Fact]
    public async Task MantemAVersaoAnteriorComoCopiaDeRecuperacao()
    {
        var arquivo = CriarArquivo();

        await arquivo.GravarAsync(new Exemplo("primeiro"), CancellationToken.None);
        await arquivo.GravarAsync(new Exemplo("segundo"), CancellationToken.None);

        Assert.Contains("primeiro", await File.ReadAllTextAsync(arquivo.CaminhoDaCopia));
        Assert.Contains("segundo", await File.ReadAllTextAsync(arquivo.Caminho));
    }

    [Fact]
    public async Task RecuperaDaCopiaQuandoOArquivoPrincipalEstaCorrompido()
    {
        var arquivo = CriarArquivo();
        await arquivo.GravarAsync(new Exemplo("primeiro"), CancellationToken.None);
        await arquivo.GravarAsync(new Exemplo("segundo"), CancellationToken.None);
        await File.WriteAllTextAsync(arquivo.Caminho, "{ corrompido");

        var leitura = await arquivo.LerAsync(CancellationToken.None);

        Assert.True(leitura.RecuperadoDaCopia);
        Assert.Equal("primeiro", leitura.Dados!.Valor);
    }

    [Fact]
    public async Task GravarAposRecuperacaoPreservaACopiaValida()
    {
        var arquivo = CriarArquivo();
        await arquivo.GravarAsync(new Exemplo("copia valida"), CancellationToken.None);
        await arquivo.GravarAsync(new Exemplo("atual"), CancellationToken.None);
        await File.WriteAllTextAsync(arquivo.Caminho, "{ corrompido");

        await arquivo.GravarAsync(new Exemplo("recuperado"), CancellationToken.None);

        Assert.Contains("copia valida", await File.ReadAllTextAsync(arquivo.CaminhoDaCopia));
        Assert.Equal("recuperado", (await arquivo.LerAsync(CancellationToken.None)).Dados!.Valor);
    }

    [Fact]
    public async Task InformaFalhaQuandoNaoHaCopiaParaRecuperar()
    {
        var arquivo = CriarArquivo();
        Directory.CreateDirectory(Path.GetDirectoryName(arquivo.Caminho)!);
        await File.WriteAllTextAsync(arquivo.Caminho, "{ corrompido");

        var falha = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => arquivo.LerAsync(CancellationToken.None));

        Assert.Contains("exemplo.json está corrompido", falha.Message);
    }

    [Fact]
    public async Task InformaFalhaDeGravacaoSemPerderOArquivoAtual()
    {
        var arquivo = CriarArquivo();
        await arquivo.GravarAsync(new Exemplo("primeiro"), CancellationToken.None);
        File.SetAttributes(arquivo.Caminho, FileAttributes.ReadOnly);

        await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => arquivo.GravarAsync(new Exemplo("segundo"), CancellationToken.None));

        File.SetAttributes(arquivo.Caminho, FileAttributes.Normal);
        Assert.Equal("primeiro", (await arquivo.LerAsync(CancellationToken.None)).Dados!.Valor);
        Assert.False(File.Exists(arquivo.Caminho + ".tmp"));
    }

    [Fact]
    public async Task SerializaGravacoesConcorrentes()
    {
        var arquivo = CriarArquivo();

        await Task.WhenAll(Enumerable.Range(0, 20).Select(indice => arquivo.GravarAsync(new Exemplo($"valor {indice}"), CancellationToken.None)));

        Assert.StartsWith("valor ", (await arquivo.LerAsync(CancellationToken.None)).Dados!.Valor);
    }
}
