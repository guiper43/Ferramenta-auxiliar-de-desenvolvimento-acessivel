using System.Text;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Infraestrutura.Arquivos;

namespace AuxiliarDesenvolvimento.Infraestrutura.Tests.Arquivos;

public sealed class LeitorDeCodigoNoDiscoTests : IDisposable
{
    private readonly PastaTemporaria pasta = new();
    private readonly LeitorDeCodigoNoDisco leitor = new();

    public void Dispose() => pasta.Dispose();

    private string Gravar(string nome, byte[] bytes)
    {
        var caminho = pasta.Combinar(nome);
        File.WriteAllBytes(caminho, bytes);
        return caminho;
    }

    [Fact]
    public async Task LeUtf8ComESemBom()
    {
        var semBom = Gravar("sem.java", Encoding.UTF8.GetBytes("// validação"));
        var comBom = Gravar("com.java", [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes("// validação")]);

        Assert.Equal("// validação", await leitor.LerAsync(semBom));
        Assert.Equal("// validação", await leitor.LerAsync(comBom));
    }

    [Fact]
    public async Task LeUtf16ComBom()
    {
        var caminho = Gravar("utf16.txt", [.. Encoding.Unicode.Preamble, .. Encoding.Unicode.GetBytes("ação")]);

        Assert.Equal("ação", await leitor.LerAsync(caminho));
    }

    [Fact]
    public async Task UsaLatin1QuandoOArquivoNaoEUtf8()
    {
        var caminho = Gravar("latin1.properties", Encoding.Latin1.GetBytes("mensagem=validação"));

        Assert.Equal("mensagem=validação", await leitor.LerAsync(caminho));
    }

    [Fact]
    public async Task ContinuaExibindoArquivoComBomEBytesInvalidos()
    {
        var caminho = Gravar("bom-invalido.java", [.. Encoding.UTF8.Preamble, 0x61, 0xC3, 0x28]);

        Assert.Equal("a�(", await leitor.LerAsync(caminho));
    }

    [Fact]
    public async Task ContinuaExibindoUtf16ComBomESurrogateIsolado()
    {
        var caminho = Gravar("utf16-invalido.txt", [0xFF, 0xFE, 0x00, 0xD8, 0x41, 0x00]);

        Assert.Equal("\uFFFDA", await leitor.LerAsync(caminho));
    }

    [Fact]
    public async Task RecusaArquivoBinario()
    {
        var caminho = Gravar("App.class", [0xCA, 0xFE, 0xBA, 0xBE, 0x00, 0x00]);

        var falha = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => leitor.LerAsync(caminho));
        Assert.Contains("binário", falha.Message);
    }

    [Fact]
    public async Task RecusaArquivoAcimaDoLimite()
    {
        var caminho = Gravar("grande.log", new byte[LeitorDeCodigoNoDisco.TamanhoMaximoEmBytes + 1]);

        var falha = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => leitor.LerAsync(caminho));
        Assert.Contains("limite", falha.Message);
    }

    [Fact]
    public async Task InformaArquivoInexistente()
    {
        await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => leitor.LerAsync(pasta.Combinar("ausente.java")));
    }
}
