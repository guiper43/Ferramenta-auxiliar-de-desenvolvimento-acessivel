using AuxiliarDesenvolvimento.Aplicacao.Codigo;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Codigo;

public sealed class ArvoreDeArquivosTests
{
    [Fact]
    public void MostraAsPastasAntesDosArquivosEmOrdemAlfabetica()
    {
        var arvore = ArvoreDeArquivos.Montar(["pom.xml", "README.md", "docs/b.md", "Config/a.yml", "docs/a.md", ".gitignore"]);

        Assert.Equal(["Config", "docs", ".gitignore", "pom.xml", "README.md"], arvore.Select(no => no.Nome));
        Assert.Equal([true, true, false, false, false], arvore.Select(no => no.EhPasta));
        Assert.Equal(["a.md", "b.md"], arvore[1].Filhos.Select(no => no.Nome));
    }

    [Fact]
    public void GuardaOCaminhoRelativoDeCadaArquivo()
    {
        var arvore = ArvoreDeArquivos.Montar(["docs/guia/uso.md", "docs/leia.md"]);

        var docs = Assert.Single(arvore);
        Assert.Equal("docs", docs.CaminhoRelativo);
        Assert.Equal(["docs/guia", "docs/leia.md"], docs.Filhos.Select(no => no.CaminhoRelativo));
        Assert.Equal("docs/guia/uso.md", Assert.Single(docs.Filhos[0].Filhos).CaminhoRelativo);
    }

    [Fact]
    public void JuntaAsPastasQueSoTemUmaSubpasta()
    {
        var arvore = ArvoreDeArquivos.Montar([
            "src/main/java/br/com/empresa/Aplicacao.java",
            "src/main/java/br/com/empresa/pedido/Pedido.java",
            "src/main/resources/application.yml",
        ]);

        var src = Assert.Single(arvore);
        Assert.Equal("src/main", src.Nome);
        Assert.Equal("src/main", src.CaminhoRelativo);
        Assert.Equal(["java/br/com/empresa", "resources"], src.Filhos.Select(no => no.Nome));
        var pacote = src.Filhos[0];
        Assert.Equal("src/main/java/br/com/empresa", pacote.CaminhoRelativo);
        Assert.Equal(["pedido", "Aplicacao.java"], pacote.Filhos.Select(no => no.Nome));
        Assert.Equal("src/main/java/br/com/empresa/pedido/Pedido.java", Assert.Single(pacote.Filhos[0].Filhos).CaminhoRelativo);
    }

    [Fact]
    public void UmaPastaJuntaRepresentaCadaPastaRealDoCaminho()
    {
        var juntas = Assert.Single(ArvoreDeArquivos.Montar(["src/main/App.java"]));
        var separadas = Assert.Single(ArvoreDeArquivos.Montar(["src/main/App.java", "src/README.md"]));

        Assert.Equal(["src", "src/main"], juntas.PastasReais);
        Assert.True(juntas.Representa("src"));
        Assert.True(juntas.Representa("src/main"));
        Assert.False(juntas.Representa("src/main/App.java"));
        Assert.Equal("src", separadas.Nome);
        Assert.True(separadas.Representa("src"));
        Assert.False(separadas.Representa("src/main"));
        Assert.True(separadas.Filhos[0].Representa("src/main"));
        Assert.True(separadas.Filhos[1].Representa("src/README.md"));
    }

    [Fact]
    public void NaoJuntaUmaPastaQueTemArquivo()
    {
        var arvore = ArvoreDeArquivos.Montar(["app/build.gradle", "app/src/Main.kt"]);

        var app = Assert.Single(arvore);
        Assert.Equal("app", app.Nome);
        Assert.Equal(["src", "build.gradle"], app.Filhos.Select(no => no.Nome));
    }

    [Fact]
    public void AceitaBarraInvertidaEIgnoraEntradasVaziasOuRepetidas()
    {
        var arvore = ArvoreDeArquivos.Montar([@"docs\a.md", "docs/a.md", "", "/"]);

        var docs = Assert.Single(arvore);
        Assert.Equal("docs/a.md", Assert.Single(docs.Filhos).CaminhoRelativo);
    }

    [Fact]
    public void SemArquivosAArvoreFicaVazia()
    {
        Assert.Empty(ArvoreDeArquivos.Montar([]));
    }
}
