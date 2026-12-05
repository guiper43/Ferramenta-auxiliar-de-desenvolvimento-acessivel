using System.Diagnostics;
using System.Text;
using AuxiliarDesenvolvimento.Infraestrutura.Persistencia;

namespace AuxiliarDesenvolvimento.Infraestrutura.Tests.Distribuicao;

public sealed class AtualizacaoPortatilTests : IDisposable
{
    private const string Executavel = "AuxiliarDesenvolvimento.App.exe";
    private const string Script = @"scripts\build-copilot-context.ps1";
    private const string ScriptAnterior = @"scripts\build-copilot-context.anterior.ps1";
    private const string ScriptNaoAdotado = @"scripts\build-copilot-context.pacote.ps1";
    private const string Cadastro = @"dados\repositorios.json";

    private readonly PastaTemporaria pasta = new();
    private readonly string pacote;
    private readonly string instalacao;

    public AtualizacaoPortatilTests()
    {
        pacote = pasta.Combinar("nova versão");
        instalacao = pasta.Combinar("instalação em uso");
    }

    public void Dispose() => pasta.Dispose();

    [Fact]
    public void AtualizaPreservandoDadosERemovendoObsoletos()
    {
        CriarInstalacao("1.0", "4.0.1", comManifesto: true, @"lib\antiga.dll", @"lib\comum.dll");
        Escrever(instalacao, "anotacoes.txt", "do usuário");
        CriarPacote("2.0", "4.0.1", @"lib\comum.dll", @"lib\nova.dll");

        var resultado = Atualizar(instalacao);

        Assert.Equal(0, resultado.Codigo);
        Assert.Contains("da versão 1.0 para a versão 2.0", resultado.Saida);
        Assert.Contains("pasta dados foi preservada", resultado.Saida);
        Assert.Equal("cadastro original", Ler(instalacao, Cadastro));
        Assert.Equal(@"lib\comum.dll 2.0", Ler(instalacao, @"lib\comum.dll"));
        Assert.Equal(@"lib\nova.dll 2.0", Ler(instalacao, @"lib\nova.dll"));
        Assert.Equal("executável 2.0", Ler(instalacao, Executavel));
        Assert.False(File.Exists(Path.Combine(instalacao, @"lib\antiga.dll")));
        Assert.Equal("do usuário", Ler(instalacao, "anotacoes.txt"));
        Assert.Equal(File.ReadAllText(Path.Combine(pacote, "manifesto.txt")), File.ReadAllText(Path.Combine(instalacao, "manifesto.txt")));
    }

    [Fact]
    public void SemManifestoAnteriorNaoRemoveArquivos()
    {
        CriarInstalacao("1.0", "4.0.1", comManifesto: false, @"lib\antiga.dll");
        CriarPacote("2.0", "4.0.1");

        var resultado = Atualizar(instalacao);

        Assert.Equal(0, resultado.Codigo);
        Assert.Contains("0 arquivos obsoletos removidos", resultado.Saida);
        Assert.True(File.Exists(Path.Combine(instalacao, @"lib\antiga.dll")));
        Assert.Equal("executável 2.0", Ler(instalacao, Executavel));
    }

    [Fact]
    public void MantemOScriptInstaladoQuandoEleEMaisNovo()
    {
        CriarInstalacao("1.0", "4.1.0", comManifesto: true);
        CriarPacote("2.0", "4.0.2");

        var resultado = Atualizar(instalacao);

        Assert.Equal(0, resultado.Codigo);
        Assert.Contains("mantido na versão 4.1.0, porque a versão 4.0.2 do pacote não é mais nova", resultado.Saida);
        Assert.Contains("'4.1.0'", Ler(instalacao, Script));
        Assert.Contains("'4.0.2'", Ler(instalacao, ScriptNaoAdotado));
    }

    [Theory]
    [InlineData("4.0.3+local")]
    [InlineData("4.0.2")]
    public void MantemOScriptInstaladoComVersaoIgualOuComSufixo(string versaoInstalada)
    {
        CriarInstalacao("1.0", versaoInstalada, comManifesto: true);
        File.AppendAllText(Path.Combine(instalacao, Script), "# alteração local\r\n");
        CriarPacote("2.0", "4.0.2");

        var resultado = Atualizar(instalacao);

        Assert.Equal(0, resultado.Codigo);
        Assert.Contains($"mantido na versão {versaoInstalada}, porque a versão 4.0.2 do pacote não é mais nova", resultado.Saida);
        Assert.Contains("alteração local", Ler(instalacao, Script));
        Assert.Equal(Ler(pacote, Script), Ler(instalacao, ScriptNaoAdotado));
    }

    [Fact]
    public void MantemOScriptInstaladoQuandoAVersaoNaoPodeSerComparada()
    {
        CriarInstalacao("1.0", "local", comManifesto: true);
        CriarPacote("2.0", "4.0.2");

        var resultado = Atualizar(instalacao);

        Assert.Equal(0, resultado.Codigo);
        Assert.Contains("não foi possível compará-la com a versão 4.0.2", resultado.Saida);
        Assert.Contains("'local'", Ler(instalacao, Script));
        Assert.Contains("'4.0.2'", Ler(instalacao, ScriptNaoAdotado));
    }

    [Fact]
    public void RecusaPastaNoLugarDeUmArquivoDoPacote()
    {
        CriarInstalacao("1.0", "4.0.1", comManifesto: true);
        Directory.CreateDirectory(Path.Combine(instalacao, @"lib\nova.dll"));
        CriarPacote("2.0", "4.0.2", @"lib\nova.dll");

        var resultado = Atualizar(instalacao);

        Assert.Equal(1, resultado.Codigo);
        Assert.Contains("é uma pasta, mas deveria ser um arquivo", resultado.Erro);
        Assert.Equal("executável 1.0", Ler(instalacao, Executavel));
    }

    [Fact]
    public void RecusaJuncaoNosCaminhosDaAplicacao()
    {
        var externa = pasta.Combinar("externa");
        Escrever(externa, "antiga.dll", "arquivo externo");
        CriarInstalacao("1.0", "4.0.1", comManifesto: false);
        CriarJuncao(Path.Combine(instalacao, "lib"), externa);
        File.WriteAllLines(Path.Combine(instalacao, "manifesto.txt"), [Executavel, @"lib\antiga.dll"]);
        CriarPacote("2.0", "4.0.2");

        try
        {
            var resultado = Atualizar(instalacao);

            Assert.Equal(1, resultado.Codigo);
            Assert.Contains("é uma junção", resultado.Erro);
            Assert.Equal("arquivo externo", Ler(externa, "antiga.dll"));
            Assert.Equal("executável 1.0", Ler(instalacao, Executavel));
        }
        finally
        {
            Directory.Delete(Path.Combine(instalacao, "lib"));
        }
    }

    [Fact]
    public void OAtualizadorConheceOFormatoAtualDoCadastro()
    {
        var atualizador = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "distribuicao", "atualizar.ps1"));

        Assert.Contains($"$formatoDoCadastro = {RepositorioStoreJson.VersaoDoFormato}", atualizador);
    }

    [Fact]
    public void CancelaSemConfirmacaoQuandoOCadastroEMaisNovoQueOPacote()
    {
        CriarInstalacao("1.0", "4.0.1", comManifesto: true);
        Escrever(instalacao, Cadastro, """{ "versao": 99, "repositorios": [] }""");
        CriarPacote("2.0", "4.0.1");

        var resultado = Atualizar(instalacao);

        Assert.Equal(1, resultado.Codigo);
        Assert.Contains("usa a versão 99 do formato", resultado.Saida);
        Assert.Contains("repositorios.v1.json", resultado.Saida);
        Assert.Contains("-AceitarCadastroMaisNovo", resultado.Erro);
        Assert.Equal("executável 1.0", Ler(instalacao, Executavel));
    }

    [Fact]
    public void AtualizaComCadastroMaisNovoQuandoOUsuarioAceita()
    {
        CriarInstalacao("1.0", "4.0.1", comManifesto: true);
        Escrever(instalacao, Cadastro, """{ "versao": 99, "repositorios": [] }""");
        CriarPacote("2.0", "4.0.1");

        var resultado = Atualizar(instalacao, "-AceitarCadastroMaisNovo");

        Assert.Equal(0, resultado.Codigo);
        Assert.Contains("continua porque foi executada com -AceitarCadastroMaisNovo", resultado.Saida);
        Assert.Equal("executável 2.0", Ler(instalacao, Executavel));
        Assert.Contains("\"versao\": 99", Ler(instalacao, Cadastro));
    }

    [Fact]
    public void InstalaOScriptDoPacoteEGuardaOAnterior()
    {
        CriarInstalacao("1.0", "4.0.1", comManifesto: true);
        CriarPacote("2.0", "4.0.2");

        var resultado = Atualizar(instalacao);

        Assert.Equal(0, resultado.Codigo);
        Assert.Contains("atualizado da versão 4.0.1 para a versão 4.0.2", resultado.Saida);
        Assert.Contains("'4.0.2'", Ler(instalacao, Script));
        Assert.Contains("'4.0.1'", Ler(instalacao, ScriptAnterior));
    }

    [Fact]
    public void ScriptIgualAoDoPacoteNaoGeraVersaoAnterior()
    {
        CriarInstalacao("1.0", "4.0.2", comManifesto: true);
        CriarPacote("2.0", "4.0.2");

        var resultado = Atualizar(instalacao);

        Assert.Equal(0, resultado.Codigo);
        Assert.Contains("mantido na versão 4.0.2.", resultado.Saida);
        Assert.False(File.Exists(Path.Combine(instalacao, ScriptAnterior)));
        Assert.False(File.Exists(Path.Combine(instalacao, ScriptNaoAdotado)));
    }

    [Fact]
    public void VersaoForaDoIntervaloNumericoEhTratadaComoNaoComparavel()
    {
        CriarInstalacao("1.0", "4.0.2147483648", comManifesto: true);
        CriarPacote("2.0", "4.0.2");

        var resultado = Atualizar(instalacao);

        Assert.Equal(0, resultado.Codigo);
        Assert.Contains("não foi possível compará-la", resultado.Saida);
        Assert.Contains("'4.0.2147483648'", Ler(instalacao, Script));
    }

    [Theory]
    [InlineData(Executavel)]
    [InlineData(@"depurador\depurador-java.jar")]
    [InlineData(Script)]
    public void RecusaPacoteCujoManifestoNaoListaUmArquivoObrigatorio(string obrigatorio)
    {
        CriarInstalacao("1.0", "4.0.1", comManifesto: true, @"depurador\depurador-java.jar");
        CriarPacote("2.0", "4.0.2");
        var manifesto = Path.Combine(pacote, "manifesto.txt");
        File.WriteAllLines(manifesto, File.ReadAllLines(manifesto).Where(linha => linha != obrigatorio));

        var resultado = Atualizar(instalacao);

        Assert.Equal(1, resultado.Codigo);
        Assert.Contains($"o manifesto não lista {obrigatorio}", resultado.Erro);
        Assert.Equal("executável 1.0", Ler(instalacao, Executavel));
    }

    [Fact]
    public void RecusaPacoteComArquivoDoManifestoAusente()
    {
        CriarInstalacao("1.0", "4.0.1", comManifesto: true);
        CriarPacote("2.0", "4.0.2", @"lib\nova.dll");
        File.Delete(Path.Combine(pacote, @"lib\nova.dll"));

        var resultado = Atualizar(instalacao);

        Assert.Equal(1, resultado.Codigo);
        Assert.Contains(@"falta lib\nova.dll", resultado.Erro);
        Assert.Equal("executável 1.0", Ler(instalacao, Executavel));
    }

    [Fact]
    public void RecusaPacoteComArquivoForaDoManifesto()
    {
        CriarInstalacao("1.0", "4.0.1", comManifesto: true, @"lib\coreclr.dll");
        CriarPacote("2.0", "4.0.2", @"lib\coreclr.dll");
        var manifesto = Path.Combine(pacote, "manifesto.txt");
        File.WriteAllLines(manifesto, File.ReadAllLines(manifesto).Where(linha => linha != @"lib\coreclr.dll"));

        var resultado = Atualizar(instalacao);

        Assert.Equal(1, resultado.Codigo);
        Assert.Contains(@"o manifesto não lista lib\coreclr.dll", resultado.Erro);
        Assert.Equal(@"lib\coreclr.dll 1.0", Ler(instalacao, @"lib\coreclr.dll"));
    }

    [Fact]
    public void TrataBarrasDiferentesNosManifestosComoOMesmoArquivo()
    {
        CriarInstalacao("1.0", "4.0.1", comManifesto: false, @"depurador\depurador-java.jar");
        File.WriteAllLines(Path.Combine(instalacao, "manifesto.txt"), [Executavel, "depurador/depurador-java.jar"]);
        CriarPacote("2.0", "4.0.2");

        var resultado = Atualizar(instalacao);

        Assert.Equal(0, resultado.Codigo);
        Assert.Equal("depurador 2.0", Ler(instalacao, @"depurador\depurador-java.jar"));
    }

    [Fact]
    public void RecusaQuandoOutraAtualizacaoEstaEmAndamento()
    {
        CriarInstalacao("1.0", "4.0.1", comManifesto: true);
        CriarPacote("2.0", "4.0.2");
        using var outra = new FileStream(Path.Combine(instalacao, ".atualizacao.lock"), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);

        var resultado = Atualizar(instalacao);

        Assert.Equal(1, resultado.Codigo);
        Assert.Contains("Outra atualização está em andamento", resultado.Erro);
        Assert.Equal("executável 1.0", Ler(instalacao, Executavel));
    }

    [Fact]
    public void NaoDeixaOArquivoDeBloqueioAposAtualizar()
    {
        CriarInstalacao("1.0", "4.0.1", comManifesto: true);
        CriarPacote("2.0", "4.0.2");

        var resultado = Atualizar(instalacao);

        Assert.Equal(0, resultado.Codigo);
        Assert.False(File.Exists(Path.Combine(instalacao, ".atualizacao.lock")));
    }

    [Fact]
    public async Task ExplicaQueOModoRestritoImpedeAAtualizacao()
    {
        CriarInstalacao("1.0", "4.0.1", comManifesto: true);
        CriarPacote("2.0", "4.0.2");
        var inicio = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        var comando = $"$ExecutionContext.SessionState.LanguageMode = 'ConstrainedLanguage'; & '{Path.Combine(pacote, "atualizar.ps1").Replace("'", "''")}' -Destino '{instalacao.Replace("'", "''")}'; exit $LASTEXITCODE";
        foreach (var argumento in (string[])["-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(comando))])
        {
            inicio.ArgumentList.Add(argumento);
        }

        using var processo = Process.Start(inicio)!;
        var erro = processo.StandardError.ReadToEndAsync();
        var saida = await processo.StandardOutput.ReadToEndAsync();
        await processo.WaitForExitAsync();
        await erro;

        Assert.Equal(1, processo.ExitCode);
        Assert.Contains("modo restrito", saida);
        Assert.Equal("executável 1.0", Ler(instalacao, Executavel));
    }

    [Fact]
    public void RecusaPacoteComEntradaQueOWindowsNormalizaParaDados()
    {
        CriarInstalacao("1.0", "4.0.1", comManifesto: true);
        CriarPacote("2.0", "4.0.2");
        File.AppendAllLines(Path.Combine(pacote, "manifesto.txt"), [@"dados.\repositorios.json"]);

        var resultado = Atualizar(instalacao);

        Assert.Equal(1, resultado.Codigo);
        Assert.Contains("entrada inválida", resultado.Erro);
        Assert.Equal("cadastro original", Ler(instalacao, Cadastro));
    }

    [Fact]
    public void RecusaPastaSemOExecutavel()
    {
        Directory.CreateDirectory(instalacao);
        Escrever(instalacao, Cadastro, "cadastro original");
        CriarPacote("2.0", "4.0.2");

        var resultado = Atualizar(instalacao);

        Assert.Equal(1, resultado.Codigo);
        Assert.Contains("não contém o AuxiliarDesenvolvimento.App.exe", resultado.Erro);
        Assert.Equal(["dados"], Directory.EnumerateFileSystemEntries(instalacao).Select(Path.GetFileName));
    }

    [Fact]
    public void RecusaAPropriaPastaDoPacote()
    {
        CriarPacote("2.0", "4.0.2");

        var resultado = Atualizar(Path.Combine(pacote, "."));

        Assert.Equal(1, resultado.Codigo);
        Assert.Contains("precisam ser diferentes", resultado.Erro);
    }

    [Theory]
    [InlineData(@"..\fora.txt")]
    [InlineData(@"dados\repositorios.json")]
    [InlineData(@"dados.\repositorios.json")]
    [InlineData(@"dados \repositorios.json")]
    [InlineData(@"C:\Windows\win.ini")]
    public void RecusaManifestoAnteriorComEntradaForaDaAplicacao(string entrada)
    {
        CriarInstalacao("1.0", "4.0.1", comManifesto: true);
        File.AppendAllLines(Path.Combine(instalacao, "manifesto.txt"), [entrada]);
        Escrever(pasta.Caminho, "fora.txt", "fora");
        CriarPacote("2.0", "4.0.2");

        var resultado = Atualizar(instalacao);

        Assert.Equal(1, resultado.Codigo);
        Assert.Contains("entrada inválida", resultado.Erro);
        Assert.Equal("executável 1.0", Ler(instalacao, Executavel));
        Assert.Equal("cadastro original", Ler(instalacao, Cadastro));
        Assert.True(File.Exists(pasta.Combinar("fora.txt")));
    }

    [Fact]
    public void RecusaQuandoOAuxiliarEstaAberto()
    {
        CriarInstalacao("1.0", "4.0.1", comManifesto: true);
        File.Copy(Path.Combine(Environment.SystemDirectory, "PING.EXE"), Path.Combine(instalacao, Executavel), overwrite: true);
        CriarPacote("2.0", "4.0.2");
        using var aberto = Process.Start(new ProcessStartInfo(Path.Combine(instalacao, Executavel), "-n 60 127.0.0.1")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        })!;

        try
        {
            var resultado = Atualizar(instalacao);

            Assert.Equal(1, resultado.Codigo);
            Assert.Contains("Feche o aplicativo", resultado.Erro);
            Assert.Contains("'4.0.1'", Ler(instalacao, Script));
        }
        finally
        {
            aberto.Kill();
            aberto.WaitForExit();
        }
    }

    [Theory]
    [InlineData(Executavel)]
    [InlineData(@"depurador\depurador-java.jar")]
    public void RecusaQuandoUmArquivoDaAplicacaoEstaEmUso(string arquivo)
    {
        CriarInstalacao("1.0", "4.0.1", comManifesto: true, @"depurador\depurador-java.jar");
        CriarPacote("2.0", "4.0.2");
        using var emUso = new FileStream(Path.Combine(instalacao, arquivo), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

        var resultado = Atualizar(instalacao);

        Assert.Equal(1, resultado.Codigo);
        Assert.Contains("Feche o aplicativo", resultado.Erro);
        Assert.Contains("'4.0.1'", Ler(instalacao, Script));
    }

    private void CriarPacote(string versao, string versaoDoScript, params string[] arquivos)
    {
        Directory.CreateDirectory(pacote);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "distribuicao", "atualizar.ps1"), Path.Combine(pacote, "atualizar.ps1"));
        Escrever(pacote, Executavel, $"executável {versao}");
        Escrever(pacote, "versao.txt", versao);
        Escrever(pacote, Script, ScriptNaVersao(versaoDoScript));
        Escrever(pacote, @"depurador\depurador-java.jar", $"depurador {versao}");
        foreach (var arquivo in arquivos)
        {
            Escrever(pacote, arquivo, $"{arquivo} {versao}");
        }

        GravarManifesto(pacote);
    }

    private void CriarInstalacao(string versao, string versaoDoScript, bool comManifesto, params string[] arquivos)
    {
        Escrever(instalacao, Executavel, $"executável {versao}");
        Escrever(instalacao, "versao.txt", versao);
        Escrever(instalacao, Script, ScriptNaVersao(versaoDoScript));
        foreach (var arquivo in arquivos)
        {
            Escrever(instalacao, arquivo, $"{arquivo} {versao}");
        }

        if (comManifesto)
        {
            GravarManifesto(instalacao);
        }

        Escrever(instalacao, Cadastro, "cadastro original");
    }

    private static void CriarJuncao(string juncao, string alvo)
    {
        using var processo = Process.Start(new ProcessStartInfo("cmd.exe")
        {
            ArgumentList = { "/c", "mklink", "/J", juncao, alvo },
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        })!;
        processo.StandardOutput.ReadToEnd();
        processo.WaitForExit();
        Assert.Equal(0, processo.ExitCode);
    }

    private static string ScriptNaVersao(string versao) =>
        $"param([string]$Repository, [string]$Output)\r\n$generatorVersion = '{versao}'\r\n";

    private static void GravarManifesto(string raiz)
    {
        var entradas = Directory.EnumerateFiles(raiz, "*", SearchOption.AllDirectories)
            .Select(arquivo => Path.GetRelativePath(raiz, arquivo))
            .Where(entrada => entrada != "manifesto.txt")
            .Order();
        File.WriteAllLines(Path.Combine(raiz, "manifesto.txt"), entradas);
    }

    private static void Escrever(string raiz, string relativo, string conteudo)
    {
        var caminho = Path.Combine(raiz, relativo);
        Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
        File.WriteAllText(caminho, conteudo);
    }

    private static string Ler(string raiz, string relativo) => File.ReadAllText(Path.Combine(raiz, relativo));

    private (int Codigo, string Saida, string Erro) Atualizar(string destino, string opcoes = "")
    {
        static string Literal(string valor) => $"'{valor.Replace("'", "''")}'";
        var comando = $"[Console]::OutputEncoding = [Text.Encoding]::UTF8; & {Literal(Path.Combine(pacote, "atualizar.ps1"))} -Destino {Literal(destino)} {opcoes}; exit $LASTEXITCODE";
        var inicio = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var argumento in (string[])["-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(comando))])
        {
            inicio.ArgumentList.Add(argumento);
        }

        using var processo = Process.Start(inicio)!;
        var erro = processo.StandardError.ReadToEndAsync();
        var saida = processo.StandardOutput.ReadToEnd();
        processo.WaitForExit();
        return (processo.ExitCode, saida, erro.Result);
    }
}
