using AuxiliarDesenvolvimento.Infraestrutura.Instalacao;

namespace AuxiliarDesenvolvimento.Infraestrutura.Tests.Instalacao;

public sealed class InstalacaoTests : IDisposable
{
    private readonly PastaTemporaria pasta = new();

    public void Dispose() => pasta.Dispose();

    private PastasDoUsuario PastasInstaladas()
    {
        var aplicativo = Directory.CreateDirectory(pasta.Combinar("FADDA", "current")).FullName;
        File.WriteAllText(Path.Combine(aplicativo, PastasDoUsuario.MarcaDaInstalacao), "1.0.0");
        return PastasDoUsuario.Resolver(aplicativo, pasta.Caminho);
    }

    private string CriarInstalacaoAnterior()
    {
        var anterior = pasta.Combinar("Programs", "FADDA");
        Directory.CreateDirectory(Path.Combine(anterior, "dados"));
        Directory.CreateDirectory(Path.Combine(anterior, "scripts"));
        File.WriteAllText(Path.Combine(anterior, "dados", "repositorios.json"), "{\"Versao\":3}");
        File.WriteAllText(Path.Combine(anterior, "dados", "repositorios.json.bak"), "{\"Versao\":2}");
        File.WriteAllText(Path.Combine(anterior, "scripts", "build-copilot-context.ps1"), "$generatorVersion = '4.0.3'");
        return anterior;
    }

    [Fact]
    public void SemInstalacaoUsaAPastaDoAplicativo()
    {
        var aplicativo = pasta.Combinar("portatil");

        var pastas = PastasDoUsuario.Resolver(aplicativo, pasta.Caminho);

        Assert.False(pastas.EhInstalacao);
        Assert.Equal(Path.Combine(aplicativo, "dados"), pastas.Dados);
        Assert.Equal(Path.Combine(aplicativo, "scripts"), pastas.Scripts);
    }

    [Fact]
    public void NaInstalacaoUsaUmaPastaForaDaInstalacao()
    {
        var pastas = PastasInstaladas();

        Assert.True(pastas.EhInstalacao);
        Assert.Equal(pasta.Combinar("FADDA-dados", "dados"), pastas.Dados);
        Assert.Equal(pasta.Combinar("FADDA-dados", "scripts"), pastas.Scripts);
    }

    [Fact]
    public void TrazOCadastroEOScriptDaInstalacaoAnterior()
    {
        var pastas = PastasInstaladas();
        var anterior = CriarInstalacaoAnterior();

        var aviso = MigracaoDaInstalacaoAnterior.Migrar(pastas, anterior);

        Assert.Equal($"Cadastro trazido da instalação anterior em {anterior}. A pasta antiga foi mantida. Antes de apagá-la, confira se nenhum repositório ou ContextPath fica dentro dela.", aviso);
        Assert.Equal("{\"Versao\":3}", File.ReadAllText(Path.Combine(pastas.Dados, "repositorios.json")));
        Assert.True(File.Exists(Path.Combine(pastas.Dados, "repositorios.json.bak")));
        Assert.Equal("$generatorVersion = '4.0.3'", File.ReadAllText(Path.Combine(pastas.Scripts, "build-copilot-context.ps1")));
        Assert.True(File.Exists(Path.Combine(anterior, "dados", "repositorios.json")));
        Assert.Equal([pastas.Dados, pastas.Scripts], Directory.GetDirectories(pasta.Combinar("FADDA-dados")).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void OScriptDaInstalacaoAnteriorPrevaleceSobreODoPacoteJaCopiado()
    {
        var pastas = PastasInstaladas();
        var anterior = CriarInstalacaoAnterior();
        Directory.CreateDirectory(pastas.Scripts);
        File.WriteAllText(Path.Combine(pastas.Scripts, "build-copilot-context.ps1"), "$generatorVersion = '4.0.2'");

        MigracaoDaInstalacaoAnterior.Migrar(pastas, anterior);

        Assert.Equal("$generatorVersion = '4.0.3'", File.ReadAllText(Path.Combine(pastas.Scripts, "build-copilot-context.ps1")));
    }

    [Fact]
    public void NaoMigraQuandoJaHaCadastroNaPastaNova()
    {
        var pastas = PastasInstaladas();
        var anterior = CriarInstalacaoAnterior();
        Directory.CreateDirectory(pastas.Dados);
        File.WriteAllText(Path.Combine(pastas.Dados, "repositorios.json"), "{\"Versao\":2}");

        Assert.Null(MigracaoDaInstalacaoAnterior.Migrar(pastas, anterior));
        Assert.Equal("{\"Versao\":2}", File.ReadAllText(Path.Combine(pastas.Dados, "repositorios.json")));
    }

    [Fact]
    public void NaoMigraForaDaInstalacao()
    {
        var anterior = CriarInstalacaoAnterior();
        var pastas = PastasDoUsuario.Resolver(pasta.Combinar("portatil"), pasta.Caminho);

        Assert.Null(MigracaoDaInstalacaoAnterior.Migrar(pastas, anterior));
        Assert.False(Directory.Exists(pastas.Dados));
    }

    [Fact]
    public void NaoMigraSemCadastroAnterior()
    {
        var pastas = PastasInstaladas();

        Assert.Null(MigracaoDaInstalacaoAnterior.Migrar(pastas, pasta.Combinar("Programs", "FADDA")));
        Assert.False(Directory.Exists(pastas.Dados));
    }

    [Fact]
    public void PastaPadraoDaInstalacaoAnterior()
    {
        Assert.Equal(pasta.Combinar("Programs", "FADDA"), MigracaoDaInstalacaoAnterior.PastaPadrao(pasta.Caminho));
    }
}
