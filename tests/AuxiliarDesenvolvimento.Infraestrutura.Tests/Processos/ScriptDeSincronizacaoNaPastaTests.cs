using AuxiliarDesenvolvimento.Infraestrutura.Processos;

namespace AuxiliarDesenvolvimento.Infraestrutura.Tests.Processos;

public sealed class ScriptDeSincronizacaoNaPastaTests : IDisposable
{
    private readonly PastaTemporaria pasta = new();
    private readonly ScriptDeSincronizacaoNaPasta script;

    public ScriptDeSincronizacaoNaPastaTests()
    {
        script = new ScriptDeSincronizacaoNaPasta(pasta.Combinar("app", "scripts"));
    }

    public void Dispose() => pasta.Dispose();

    private string CriarVersao(string versao, string nome = "nova.ps1")
    {
        var caminho = pasta.Combinar(nome);
        File.WriteAllText(caminho, $"param([string]$Repository, [string]$Output)\r\n$generatorVersion = '{versao}'\r\n");
        return caminho;
    }

    [Fact]
    public void UsaOScriptDaPastaDeScripts()
    {
        Assert.Equal(Path.Combine(pasta.Combinar("app"), "scripts", "build-copilot-context.ps1"), script.Caminho);
    }

    [Fact]
    public void InformaQuandoOScriptNaoExiste()
    {
        Assert.Contains("Script não encontrado", script.Descrever());
    }

    [Fact]
    public void InstalaAPrimeiraVersaoEDescreveAVersao()
    {
        var resultado = script.InstalarNovaVersao(CriarVersao("4.0.1"));

        Assert.True(resultado.Sucesso);
        Assert.Contains("versão 4.0.1", resultado.Mensagem);
        Assert.StartsWith("Versão 4.0.1", script.Descrever());
    }

    [Fact]
    public void SubstituiAVersaoEGuardaAAnterior()
    {
        script.InstalarNovaVersao(CriarVersao("4.0.1", "antiga.ps1"));

        var resultado = script.InstalarNovaVersao(CriarVersao("4.1.0"));

        Assert.True(resultado.Sucesso);
        Assert.Contains("da versão 4.0.1 para a versão 4.1.0", resultado.Mensagem);
        Assert.Contains("'4.1.0'", File.ReadAllText(script.Caminho));
        Assert.Contains("'4.0.1'", File.ReadAllText(Path.Combine(Path.GetDirectoryName(script.Caminho)!, ScriptDeSincronizacaoNaPasta.NomeDaVersaoAnterior)));
    }

    [Fact]
    public void RecusaArquivoSemOsParametrosDoContrato()
    {
        script.InstalarNovaVersao(CriarVersao("4.0.1"));
        var outro = pasta.Combinar("outro.ps1");
        File.WriteAllText(outro, "param([string]$Path)\r\n");

        var resultado = script.InstalarNovaVersao(outro);

        Assert.False(resultado.Sucesso);
        Assert.Contains("Repository e Output", resultado.Mensagem);
        Assert.StartsWith("Versão 4.0.1", script.Descrever());
    }

    [Theory]
    [InlineData("# $Repository e $Output")]
    [InlineData("function Local { param($Repository, $Output) }")]
    [InlineData("param($Repository, $Output) if (")]
    public void RecusaParametrosAusentesNoNivelSuperiorOuErroDeSintaxe(string conteudo)
    {
        var caminho = pasta.Combinar("invalido.ps1");
        File.WriteAllText(caminho, conteudo);

        Assert.False(script.InstalarNovaVersao(caminho).Sucesso);
        Assert.False(File.Exists(script.Caminho));
    }

    [Fact]
    public void ValidaParametrosSemExecutarOConteudo()
    {
        var caminho = pasta.Combinar("candidato.ps1");
        var marcador = pasta.Combinar("efeito.txt").Replace("'", "''");
        File.WriteAllText(caminho, $"param($Repository, $Output)\r\nSet-Content -LiteralPath '{marcador}' -Value executado");

        Assert.True(script.InstalarNovaVersao(caminho).Sucesso);
        Assert.False(File.Exists(marcador));
    }

    [Fact]
    public void RecusaArquivoQueNaoEPs1()
    {
        var texto = pasta.Combinar("script.txt");
        File.WriteAllText(texto, "param([string]$Repository, [string]$Output)");

        Assert.False(script.InstalarNovaVersao(texto).Sucesso);
        Assert.False(File.Exists(script.Caminho));
    }

    [Fact]
    public void OScriptEmbutidoAtendeAoContrato()
    {
        var embutido = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "AuxiliarDesenvolvimento.App", "scripts", "build-copilot-context.ps1");

        var resultado = script.InstalarNovaVersao(Path.GetFullPath(embutido));

        Assert.True(resultado.Sucesso, resultado.Mensagem);
        Assert.StartsWith("Versão 4.0.2", script.Descrever());
    }

    [Fact]
    public void CopiaOScriptDoPacoteQuandoNaoHaInstalado()
    {
        var aviso = script.AtualizarPeloPacote(CriarVersao("4.0.2"));

        Assert.Null(aviso);
        Assert.StartsWith("Versão 4.0.2", script.Descrever());
    }

    [Fact]
    public void TrocaPeloScriptDoPacoteMaisNovoEGuardaOAnterior()
    {
        script.AtualizarPeloPacote(CriarVersao("4.0.1", "antigo.ps1"));

        var aviso = script.AtualizarPeloPacote(CriarVersao("4.0.2"));

        Assert.Equal($"Script de sincronização atualizado da versão 4.0.1 para a versão 4.0.2. A anterior foi guardada em {pasta.Combinar("app", "scripts", "build-copilot-context.anterior.ps1")}.", aviso);
        Assert.StartsWith("Versão 4.0.2", script.Descrever());
    }

    [Theory]
    [InlineData("4.0.2")]
    [InlineData("4.1.0")]
    public void MantemOScriptInstaladoIgualOuMaisNovo(string instalada)
    {
        script.AtualizarPeloPacote(CriarVersao(instalada, "instalado.ps1"));

        var aviso = script.AtualizarPeloPacote(CriarVersao("4.0.2"));

        Assert.Null(aviso);
        Assert.StartsWith($"Versão {instalada}", script.Descrever());
        Assert.False(File.Exists(pasta.Combinar("app", "scripts", "build-copilot-context.anterior.ps1")));
    }

    [Fact]
    public void RespeitaAVersaoAnteriorEscolhidaDepoisDeConsiderarOPacote()
    {
        var doPacote = CriarVersao("4.0.2", "pacote.ps1");
        script.AtualizarPeloPacote(doPacote);
        Assert.True(script.InstalarNovaVersao(CriarVersao("4.0.1", "escolhido.ps1")).Sucesso);

        var aviso = script.AtualizarPeloPacote(doPacote);

        Assert.Null(aviso);
        Assert.StartsWith("Versão 4.0.1", script.Descrever());
    }

    [Fact]
    public void RecolocaOScriptDoPacoteQuandoOInstaladoFoiRemovido()
    {
        var doPacote = CriarVersao("4.0.2", "pacote.ps1");
        script.AtualizarPeloPacote(doPacote);
        File.Delete(script.Caminho);

        script.AtualizarPeloPacote(doPacote);

        Assert.StartsWith("Versão 4.0.2", script.Descrever());
    }

    [Fact]
    public void MantemOScriptInstaladoSemVersaoIdentificada()
    {
        Directory.CreateDirectory(pasta.Combinar("app", "scripts"));
        File.WriteAllText(script.Caminho, "param([string]$Repository, [string]$Output)");

        var aviso = script.AtualizarPeloPacote(CriarVersao("4.0.2"));

        Assert.Null(aviso);
        Assert.Equal("param([string]$Repository, [string]$Output)", File.ReadAllText(script.Caminho));
    }

    [Fact]
    public void IgnoraOPacoteQuandoEleEOProprioScriptInstalado()
    {
        script.AtualizarPeloPacote(CriarVersao("4.0.2"));

        Assert.Null(script.AtualizarPeloPacote(script.Caminho));
    }
}
