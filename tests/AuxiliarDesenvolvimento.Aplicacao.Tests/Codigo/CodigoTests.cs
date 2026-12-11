using AuxiliarDesenvolvimento.Aplicacao.Codigo;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.Aplicacao.Tests.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Codigo;

public sealed class TextoDeCodigoTests
{
    [Theory]
    [InlineData("um\r\ndois\r\ntres", 3)]
    [InlineData("um\ndois\n", 3)]
    [InlineData("um\rdois", 2)]
    [InlineData("", 1)]
    public void ContaLinhasComoOTextBox(string conteudo, int linhas)
    {
        Assert.Equal(linhas, new TextoDeCodigo(conteudo).TotalDeLinhas);
    }

    [Fact]
    public void LocalizaLinhaEColunaPeloIndiceDoCursor()
    {
        var texto = new TextoDeCodigo("class A {\r\n\tint x;\r\n}");

        Assert.Equal(new PosicaoNoCodigo(1, 1), texto.Posicao(0));
        Assert.Equal(new PosicaoNoCodigo(1, 10), texto.Posicao(9));
        Assert.Equal(new PosicaoNoCodigo(2, 1), texto.Posicao(11));
        Assert.Equal(new PosicaoNoCodigo(2, 3), texto.Posicao(13));
        Assert.Equal(new PosicaoNoCodigo(3, 2), texto.Posicao(texto.Conteudo.Length));
    }

    [Fact]
    public void InformaOInicioDeCadaLinhaELimitaLinhasForaDoArquivo()
    {
        var texto = new TextoDeCodigo("a\nbb\nccc");

        Assert.Equal(0, texto.InicioDaLinha(1));
        Assert.Equal(2, texto.InicioDaLinha(2));
        Assert.Equal(5, texto.InicioDaLinha(3));
        Assert.Equal(5, texto.InicioDaLinha(99));
        Assert.Equal(0, texto.InicioDaLinha(0));
    }
}

public sealed class BuscaDeArquivosTests
{
    [Fact]
    public void IgnoraPastasDeSaidaDeBuildEDependencias()
    {
        var arquivos = BuscaDeArquivos.RemoverIgnorados(
        [
            "pom.xml",
            "target/classes/App.class",
            "servico/build/libs/app.jar",
            "web/node_modules/lib/index.js",
            ".git/config",
            "servico\\src\\main\\java\\br\\build\\Construtor.java",
            "src/main/java/br/App.java",
            "src/modulo/build/relatorio.txt",
            "src/modulo/target/gerado.java",
            "app/src/integrationTest/kotlin/br/target/AlvoIT.kt",
            "src/build/java/Gerado.java",
        ]);

        Assert.Equal(
            [
                "app/src/integrationTest/kotlin/br/target/AlvoIT.kt",
                "pom.xml",
                "servico/src/main/java/br/build/Construtor.java",
                "src/main/java/br/App.java",
            ],
            arquivos);
    }

    [Fact]
    public void PriorizaOCaminhoRelativoExato()
    {
        var arquivos = Enumerable.Range(0, 300).Select(indice => $"a{indice:D3}/src/main/java/App.java").Append("src/main/java/App.java");

        Assert.Equal("src/main/java/App.java", BuscaDeArquivos.Buscar(arquivos, "src\\main\\java\\App.java")[0]);
    }

    [Fact]
    public void OrdenaPorNomeExatoInicioDoNomeTrechoDoNomeECaminho()
    {
        string[] arquivos =
        [
            "src/app/ServicoDeApolice.java",
            "src/apolice/Regra.java",
            "src/app/Apolice.java",
            "src/app/ApoliceTest.java",
        ];

        Assert.Equal(
            ["src/app/Apolice.java", "src/app/ApoliceTest.java", "src/app/ServicoDeApolice.java", "src/apolice/Regra.java"],
            BuscaDeArquivos.Buscar(arquivos, "apolice"));
        Assert.Equal(["src/app/Apolice.java", "src/app/ServicoDeApolice.java"], BuscaDeArquivos.Buscar(arquivos, "apolice.java"));
        Assert.Equal(["src/apolice/Regra.java"], BuscaDeArquivos.Buscar(arquivos, "apolice\\regra"));
        Assert.Empty(BuscaDeArquivos.Buscar(arquivos, "inexistente"));
        Assert.Equal(4, BuscaDeArquivos.Buscar(arquivos, "  ").Count);
    }
}

public sealed class PontosDeParadaTests
{
    private static readonly Guid Repositorio = Guid.NewGuid();

    [Fact]
    public void AlternaOBreakpointDaLinha()
    {
        var pontos = new PontosDeParada();

        Assert.True(pontos.Alternar(Repositorio, "src/App.java", 10));
        Assert.Equal([10], pontos.LinhasDe(Repositorio, "src\\app.java"));
        Assert.False(pontos.Alternar(Repositorio, "src\\APP.java", 10));
        Assert.Empty(pontos.LinhasDe(Repositorio, "src/App.java"));
    }

    [Fact]
    public void SeparaBreakpointsPorRepositorioEArquivo()
    {
        var pontos = new PontosDeParada();
        var outro = Guid.NewGuid();
        pontos.Alternar(Repositorio, "src/B.java", 3);
        pontos.Alternar(Repositorio, "src/A.java", 7);
        pontos.Alternar(Repositorio, "src/A.java", 2);
        pontos.Alternar(outro, "src/A.java", 5);

        Assert.Equal([2, 7], pontos.LinhasDe(Repositorio, "src/A.java").Order());
        Assert.Equal(
            [new PontoDeParada(Repositorio, "src/A.java", 2), new PontoDeParada(Repositorio, "src/A.java", 7), new PontoDeParada(Repositorio, "src/B.java", 3)],
            pontos.DoRepositorio(Repositorio));
    }
}

public sealed class ArquivosDeCodigoTests : IDisposable
{
    private readonly string raiz = Path.Combine(Path.GetTempPath(), "auxiliar-codigo-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly GitSimulado git = new();
    private readonly LeitorSimulado leitor = new();
    private readonly Repositorio repositorio;
    private readonly ArquivosDeCodigo arquivos;

    public ArquivosDeCodigoTests()
    {
        Directory.CreateDirectory(raiz);
        repositorio = new Repositorio(Guid.NewGuid(), "servico", raiz, null, ConfiguracaoDeDebug.Padrao);
        arquivos = new ArquivosDeCodigo(git, leitor);
    }

    public void Dispose() => Directory.Delete(raiz, recursive: true);

    [Fact]
    public async Task ListaOsArquivosDoGitSemAsPastasIgnoradas()
    {
        git.Adicionar(raiz, raiz, null, 40, "src/main/java/App.java", "target/App.class", "README.md");

        Assert.Equal(["README.md", "src/main/java/App.java"], await arquivos.ListarAsync(repositorio));
    }

    [Fact]
    public async Task ListaOsLogsDeEvidenciaQueOGitIgnora()
    {
        CriarArquivo("copilot-build-evidence", "latest-gradle-build.txt");
        CriarArquivo("gradle-logs", "latest.txt");
        git.Adicionar(raiz, raiz, null, 40, "README.md");

        Assert.Equal(
            ["copilot-build-evidence/latest-gradle-build.txt", "gradle-logs/latest.txt", "README.md"],
            await arquivos.ListarAsync(repositorio));
    }

    [Fact]
    public async Task NaoRepeteOLogDeEvidenciaListadoPeloGit()
    {
        CriarArquivo("copilot-build-evidence", "latest-gradle-build.txt");
        git.Adicionar(raiz, raiz, null, 40, @"copilot-build-evidence\latest-gradle-build.txt");

        Assert.Equal(["copilot-build-evidence/latest-gradle-build.txt"], await arquivos.ListarAsync(repositorio));
    }

    [Fact]
    public async Task NaoRepeteOLogDeEvidenciaListadoPeloGitComOutraCapitalizacao()
    {
        CriarArquivo("gradle-logs", "latest.txt");
        git.Adicionar(raiz, raiz, null, 40, "gradle-logs/Latest.txt");

        Assert.Equal(["gradle-logs/Latest.txt"], await arquivos.ListarAsync(repositorio));
    }

    [Fact]
    public async Task NaoRepeteNoPacoteOLogDeEvidenciaDeUmMembro()
    {
        CriarArquivo("gradle-logs", "latest.txt");
        var membro = new Repositorio(Guid.NewGuid(), "gradle-logs", Path.Combine(raiz, "gradle-logs"), null, ConfiguracaoDeDebug.Padrao);
        var pacote = repositorio with { Membros = [repositorio.Id, membro.Id] };
        git.Adicionar(raiz, raiz, null, 40, "README.md");
        git.Adicionar(membro.CaminhoLocal, membro.CaminhoLocal, null, 40, "latest.txt");
        var espaco = EspacoDeTrabalho.De(pacote, id => id == membro.Id ? membro : id == repositorio.Id ? repositorio : null);

        Assert.Equal(["gradle-logs/latest.txt", "README.md"], [.. (await arquivos.ListarAsync(espaco)).Order(StringComparer.OrdinalIgnoreCase)]);
    }

    [Fact]
    public async Task NaoListaLogDeEvidenciaAusente()
    {
        Directory.CreateDirectory(Path.Combine(raiz, "copilot-build-evidence"));
        git.Adicionar(raiz, raiz, null, 40, "README.md");

        Assert.Equal(["README.md"], await arquivos.ListarAsync(repositorio));
    }

    [Fact]
    public async Task RecusaListarQuandoAPastaNaoExiste()
    {
        var movido = repositorio with { CaminhoLocal = Path.Combine(raiz, "inexistente") };

        var falha = await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => arquivos.ListarAsync(movido));
        Assert.Contains("Localizar repositório", falha.Message);
    }

    [Fact]
    public async Task AbreOArquivoEInformaNomeELinhas()
    {
        leitor.Conteudos[Path.Combine(raiz, "src", "App.java")] = "class App {\n}\n";

        var aberto = await arquivos.AbrirAsync(repositorio, "src/App.java");

        Assert.True(aberto.Sucesso);
        Assert.Equal("App.java aberto, 3 linhas.", aberto.Mensagem);
        Assert.Equal("src/App.java", aberto.Valor!.CaminhoRelativo);
        Assert.Equal(repositorio.Id, aberto.Valor.Repositorio);
    }

    [Theory]
    [InlineData("../fora.txt")]
    [InlineData("")]
    public async Task RecusaCaminhosForaDoRepositorio(string relativo)
    {
        var aberto = await arquivos.AbrirAsync(repositorio, relativo);

        Assert.False(aberto.Sucesso);
        Assert.Empty(leitor.Lidos);
    }

    [Fact]
    public async Task RecusaArquivoAlcancadoPorJuncaoParaForaDoRepositorio()
    {
        var externa = raiz + "-externa";
        Directory.CreateDirectory(externa);
        try
        {
            File.WriteAllText(Path.Combine(externa, "segredo.txt"), "externo");
            CriarJuncao(Path.Combine(raiz, "link"), externa);
            leitor.Conteudos[Path.Combine(raiz, "link", "segredo.txt")] = "externo";

            var aberto = await arquivos.AbrirAsync(repositorio, "link/segredo.txt");

            Assert.False(aberto.Sucesso);
            Assert.Contains("link que aponta para fora", aberto.Mensagem);
            Assert.Empty(leitor.Lidos);
        }
        finally
        {
            Directory.Delete(Path.Combine(raiz, "link"));
            Directory.Delete(externa, recursive: true);
        }
    }

    [Fact]
    public async Task AceitaJuncaoQueApontaParaDentroDoRepositorio()
    {
        Directory.CreateDirectory(Path.Combine(raiz, "real"));
        CriarJuncao(Path.Combine(raiz, "atalho"), Path.Combine(raiz, "real"));
        leitor.Conteudos[Path.Combine(raiz, "atalho", "App.java")] = "class App {}";

        var aberto = await arquivos.AbrirAsync(repositorio, "atalho/App.java");

        Assert.True(aberto.Sucesso);
        Directory.Delete(Path.Combine(raiz, "atalho"));
    }

    private static void CriarJuncao(string link, string destino)
    {
        using var processo = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe")
        {
            ArgumentList = { "/d", "/c", "mklink", "/J", link, destino },
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        })!;
        processo.StandardOutput.ReadToEnd();
        processo.WaitForExit();
        Assert.Equal(0, processo.ExitCode);
    }

    [Fact]
    public async Task InformaAFalhaDeLeitura()
    {
        var aberto = await arquivos.AbrirAsync(repositorio, "binario.bin");

        Assert.False(aberto.Sucesso);
        Assert.Equal("Não foi possível abrir binario.bin. Arquivo ausente.", aberto.Mensagem);
    }

    private void CriarArquivo(string pasta, string nome)
    {
        Directory.CreateDirectory(Path.Combine(raiz, pasta));
        File.WriteAllText(Path.Combine(raiz, pasta, nome), "BUILD SUCCESSFUL");
    }

    private sealed class LeitorSimulado : ILeitorDeCodigo
    {
        public Dictionary<string, string> Conteudos { get; } = new(StringComparer.OrdinalIgnoreCase);

        public List<string> Lidos { get; } = [];

        public Task<string> LerAsync(string caminho, CancellationToken cancelamento = default)
        {
            Lidos.Add(caminho);
            return Conteudos.TryGetValue(caminho, out var conteudo)
                ? Task.FromResult(conteudo)
                : throw new FalhaDeOperacaoException("Arquivo ausente.");
        }
    }
}
