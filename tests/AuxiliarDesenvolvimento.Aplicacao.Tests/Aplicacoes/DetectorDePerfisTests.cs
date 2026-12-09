using AuxiliarDesenvolvimento.Aplicacao.Aplicacoes;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Aplicacoes;

public sealed class DetectorDePerfisTests : IDisposable
{
    private readonly string raiz = Directory.CreateTempSubdirectory("perfis").FullName;

    public void Dispose() => Directory.Delete(raiz, recursive: true);

    private void Escrever(string nome, params string[] linhas)
    {
        var pasta = Path.Combine(raiz, DetectorDePerfis.PastaDeRecursos);
        Directory.CreateDirectory(pasta);
        File.WriteAllLines(Path.Combine(pasta, nome), linhas);
    }

    [Fact]
    public void SemPastaDeRecursosNaoEncontraPerfis()
    {
        Assert.Equal(PerfisDoSpring.Nenhum, DetectorDePerfis.Detectar(raiz));
    }

    [Fact]
    public void ReuneArquivosDePerfilEDocumentosComOnProfile()
    {
        Escrever("application.yaml", "spring:", "  application:", "    name: api", "---", "spring:", "  config:", "    activate:", "      on-profile: docker");
        Escrever("application-local.properties", "server.port=8081");
        Escrever("application-hml.yml", "spring:", "  config:", "    activate:", "      on-profile: \"hml, qa\"");
        Escrever("application-dev.yaml");
        Escrever("logback-spring.xml");

        var perfis = DetectorDePerfis.Detectar(raiz);

        Assert.Equal(["dev", "docker", "hml", "local", "qa"], perfis.Disponiveis);
        Assert.Null(perfis.AtivoPorPadrao);
    }

    [Fact]
    public void LeOPerfilAtivoDasPropriedades()
    {
        Escrever("application.properties", "spring.application.name=api", "spring.profiles.active=local,dev");

        Assert.Equal("local, dev", DetectorDePerfis.Detectar(raiz).AtivoPorPadrao);
    }

    [Fact]
    public void PreferePropriedadesAoYamlQuandoAmbosDefinemOPerfilAtivo()
    {
        Escrever("application.yml", "spring:", "  profiles:", "    active: yaml");
        Escrever("application.properties", "spring.profiles.active=propriedades");

        Assert.Equal("propriedades", DetectorDePerfis.Detectar(raiz).AtivoPorPadrao);
    }

    [Fact]
    public void AceitaPerfilComPontoNoNomeDoArquivo()
    {
        Escrever("application-dev.local.yml");

        Assert.Equal(["dev.local"], DetectorDePerfis.Detectar(raiz).Disponiveis);
    }

    [Fact]
    public void LeOPerfilAtivoDoYamlComValorPadraoDeVariavel()
    {
        Escrever("application.yml", "spring:", "  profiles:", "    active: ${SPRING_PROFILES_ACTIVE:local}", "server:", "  port: 8080");

        Assert.Equal("local", DetectorDePerfis.Detectar(raiz).AtivoPorPadrao);
    }

    [Fact]
    public void IgnoraChaveActiveForaDoBlocoDePerfis()
    {
        Escrever("application.yml", "spring:", "  profiles:", "    include: base", "management:", "  active: nada");

        Assert.Null(DetectorDePerfis.Detectar(raiz).AtivoPorPadrao);
    }

    [Theory]
    [InlineData("local", true)]
    [InlineData("hml-2.v1_x", true)]
    [InlineData("local dev", false)]
    [InlineData("a&b", false)]
    [InlineData("", false)]
    public void ValidaONomeDoPerfil(string perfil, bool valido)
    {
        Assert.Equal(valido, DetectorDePerfis.NomeValido(perfil));
    }
}
