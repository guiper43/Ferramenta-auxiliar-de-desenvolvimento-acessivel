using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;
using AuxiliarDesenvolvimento.Infraestrutura.Arquivos;

namespace AuxiliarDesenvolvimento.Infraestrutura.Tests.Arquivos;

public sealed class ArquivoDeTextoNoDiscoTests : IDisposable
{
    private static readonly byte[] BomUtf8 = Encoding.UTF8.Preamble.ToArray();
    private static readonly byte[] BomUtf16 = Encoding.Unicode.Preamble.ToArray();
    private readonly PastaTemporaria pasta = new();
    private readonly ArquivoDeTextoNoDisco arquivos = new();

    public void Dispose() => pasta.Dispose();

    private string Gravar(string nome, byte[] bytes)
    {
        var caminho = pasta.Combinar(nome);
        File.WriteAllBytes(caminho, bytes);
        return caminho;
    }

    private static byte[] Utf8(string texto) => Encoding.UTF8.GetBytes(texto);

    private static byte[] Utf16(string texto) => Encoding.Unicode.GetBytes(texto);

    public static TheoryData<string, byte[], CodificacaoDoArquivo, QuebraDeLinha, string, byte[]> FormatosPreservados => new()
    {
        { "utf8-crlf.java", Utf8("class A {\r\n  // ação\r\n}\r\n"), CodificacaoDoArquivo.Utf8, QuebraDeLinha.Crlf, "class B {\r\n  // ação\r\n}\r\n", Utf8("class B {\r\n  // ação\r\n}\r\n") },
        { "utf8-lf.java", Utf8("class A {\n}"), CodificacaoDoArquivo.Utf8, QuebraDeLinha.Lf, "class B {\n}", Utf8("class B {\n}") },
        { "utf8-bom.java", [.. BomUtf8, .. Utf8("class A {\r\n}\r\n")], CodificacaoDoArquivo.Utf8ComBom, QuebraDeLinha.Crlf, "class Ç {\r\n}\r\n", [.. BomUtf8, .. Utf8("class Ç {\r\n}\r\n")] },
        { "utf16.txt", [.. BomUtf16, .. Utf16("ação\r\n")], CodificacaoDoArquivo.Utf16LittleEndianComBom, QuebraDeLinha.Crlf, "edição\r\n\tfim\r\n", [.. BomUtf16, .. Utf16("edição\r\n\tfim\r\n")] },
        { "uma-linha.txt", Utf8("sem quebra"), CodificacaoDoArquivo.Utf8, QuebraDeLinha.Nenhuma, "sem quebra editado", Utf8("sem quebra editado") },
    };

    [Theory]
    [MemberData(nameof(FormatosPreservados))]
    public async Task LeEGravaPreservandoCodificacaoBomEQuebras(string nome, byte[] original, CodificacaoDoArquivo codificacao, QuebraDeLinha quebra, string editado, byte[] esperado)
    {
        var caminho = Gravar(nome, original);

        var conteudo = await arquivos.LerAsync(caminho);
        Assert.Equal(new FormatoDoArquivo(codificacao, quebra), conteudo.Formato);
        Assert.Equal(ImpressaoDoConteudo.De(original), conteudo.Impressao);
        Assert.EndsWith(Path.DirectorySeparatorChar + nome, conteudo.Local, StringComparison.OrdinalIgnoreCase);

        var resultado = await arquivos.GravarAsync(caminho, conteudo.Local, editado, conteudo.Formato, conteudo.Impressao);

        Assert.Equal(SituacaoDoSalvamento.Gravado, resultado.Situacao);
        Assert.Equal(esperado, File.ReadAllBytes(caminho));
        Assert.Equal(ImpressaoDoConteudo.De(esperado), resultado.NovaImpressao);
        AssertSemTemporarios();
    }

    [Fact]
    public async Task AplicaAQuebraDoArquivoAoTextoRecebido()
    {
        var caminho = Gravar("crlf.java", Utf8("a\r\nb\r\n"));
        var conteudo = await arquivos.LerAsync(caminho);

        await arquivos.GravarAsync(caminho, conteudo.Local, "a\nb\nc\n", conteudo.Formato, conteudo.Impressao);

        Assert.Equal(Utf8("a\r\nb\r\nc\r\n"), File.ReadAllBytes(caminho));
    }

    [Fact]
    public async Task NaoRegravaQuandoOConteudoNaoMudou()
    {
        var caminho = Gravar("igual.java", Utf8("class A {}\n"));
        var conteudo = await arquivos.LerAsync(caminho);
        var dataAnterior = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(caminho, dataAnterior);

        var resultado = await arquivos.GravarAsync(caminho, conteudo.Local, conteudo.Texto, conteudo.Formato, conteudo.Impressao);

        Assert.Equal(SituacaoDoSalvamento.Gravado, resultado.Situacao);
        Assert.Equal(dataAnterior, File.GetLastWriteTimeUtc(caminho));
    }

    [Theory]
    [InlineData("mista.java", new byte[] { 0x61, 0x0D, 0x0A, 0x62, 0x0A })]
    [InlineData("cr.java", new byte[] { 0x61, 0x0D, 0x62 })]
    [InlineData("latin1.properties", new byte[] { 0x61, 0xE7, 0xE3, 0x6F })]
    [InlineData("bom-invalido.java", new byte[] { 0xEF, 0xBB, 0xBF, 0x61, 0xC3, 0x28 })]
    [InlineData("utf16-invalido.txt", new byte[] { 0xFF, 0xFE, 0x00, 0xD8, 0x41, 0x00 })]
    [InlineData("utf32.txt", new byte[] { 0xFF, 0xFE, 0x00, 0x00, 0x61, 0x00, 0x00, 0x00 })]
    public async Task MarcaComoNaoEditavelERecusaGravar(string nome, byte[] bytes)
    {
        var caminho = Gravar(nome, bytes);
        var conteudo = await arquivos.LerAsync(caminho);

        Assert.False(conteudo.Formato.Editavel);
        Assert.NotNull(conteudo.Formato.MotivoSomenteLeitura);

        var resultado = await arquivos.GravarAsync(caminho, conteudo.Local, "novo", conteudo.Formato, conteudo.Impressao);

        Assert.Equal(SituacaoDoSalvamento.FormatoNaoEditavel, resultado.Situacao);
        Assert.Equal(bytes, File.ReadAllBytes(caminho));
    }

    [Fact]
    public async Task DetectaAlteracaoExternaComOMesmoTamanho()
    {
        var caminho = Gravar("externo.java", Utf8("versao A\n"));
        var conteudo = await arquivos.LerAsync(caminho);
        File.WriteAllBytes(caminho, Utf8("versao B\n"));

        var resultado = await arquivos.GravarAsync(caminho, conteudo.Local, "minha versao\n", conteudo.Formato, conteudo.Impressao);

        Assert.Equal(SituacaoDoSalvamento.AlteradoExternamente, resultado.Situacao);
        Assert.Equal(Utf8("versao B\n"), File.ReadAllBytes(caminho));
        AssertSemTemporarios();
    }

    [Fact]
    public async Task SobrescreveAlteracaoExternaQuandoConfirmado()
    {
        var caminho = Gravar("externo.java", Utf8("versao A\n"));
        var conteudo = await arquivos.LerAsync(caminho);
        File.WriteAllBytes(caminho, Utf8("versao B\n"));

        var resultado = await arquivos.GravarAsync(caminho, conteudo.Local, "minha versao\n", conteudo.Formato, impressaoEsperada: null);

        Assert.Equal(SituacaoDoSalvamento.Gravado, resultado.Situacao);
        Assert.Equal(Utf8("minha versao\n"), File.ReadAllBytes(caminho));
    }

    [Fact]
    public async Task InformaArquivoRemovidoSemRecriar()
    {
        var caminho = Gravar("removido.java", Utf8("a\n"));
        var conteudo = await arquivos.LerAsync(caminho);
        File.Delete(caminho);

        var resultado = await arquivos.GravarAsync(caminho, conteudo.Local, "b\n", conteudo.Formato, conteudo.Impressao);

        Assert.Equal(SituacaoDoSalvamento.Removido, resultado.Situacao);
        Assert.False(File.Exists(caminho));
        AssertSemTemporarios();
    }

    [Fact]
    public async Task RecriaArquivoRemovidoQuandoConfirmado()
    {
        var caminho = Gravar("removido.java", Utf8("a\n"));
        var conteudo = await arquivos.LerAsync(caminho);
        File.Delete(caminho);

        var resultado = await arquivos.GravarAsync(caminho, conteudo.Local, "b\n", conteudo.Formato, impressaoEsperada: null);

        Assert.Equal(SituacaoDoSalvamento.Gravado, resultado.Situacao);
        Assert.Equal(Utf8("b\n"), File.ReadAllBytes(caminho));
    }

    [Fact]
    public async Task RecriaArquivoAusenteQuandoEsperadoAusente()
    {
        var caminho = Gravar("ausente.java", Utf8("a\n"));
        var conteudo = await arquivos.LerAsync(caminho);
        File.Delete(caminho);

        var resultado = await arquivos.GravarAsync(caminho, conteudo.Local, "b\n", conteudo.Formato, ImpressaoDoConteudo.Ausente);

        Assert.Equal(SituacaoDoSalvamento.Gravado, resultado.Situacao);
        Assert.Equal(Utf8("b\n"), File.ReadAllBytes(caminho));
    }

    [Fact]
    public async Task NaoSobrescreveArquivoQueReapareceuQuandoEsperadoAusente()
    {
        var caminho = Gravar("reapareceu.java", Utf8("a\n"));
        var conteudo = await arquivos.LerAsync(caminho);
        File.Delete(caminho);
        File.WriteAllBytes(caminho, Utf8("de outro processo\n"));

        var resultado = await arquivos.GravarAsync(caminho, conteudo.Local, "b\n", conteudo.Formato, ImpressaoDoConteudo.Ausente);

        Assert.Equal(SituacaoDoSalvamento.AlteradoExternamente, resultado.Situacao);
        Assert.Equal(Utf8("de outro processo\n"), File.ReadAllBytes(caminho));
        AssertSemTemporarios();
    }

    [Fact]
    public async Task PreservaArquivoSomenteLeitura()
    {
        var caminho = Gravar("somente-leitura.java", Utf8("a\n"));
        var conteudo = await arquivos.LerAsync(caminho);
        File.SetAttributes(caminho, FileAttributes.ReadOnly);
        try
        {
            var resultado = await arquivos.GravarAsync(caminho, conteudo.Local, "b\n", conteudo.Formato, conteudo.Impressao);

            Assert.Equal(SituacaoDoSalvamento.SomenteLeitura, resultado.Situacao);
            Assert.True(new FileInfo(caminho).IsReadOnly);
            Assert.Equal(Utf8("a\n"), File.ReadAllBytes(caminho));
        }
        finally
        {
            File.SetAttributes(caminho, FileAttributes.Normal);
        }
    }

    [Fact]
    public async Task InformaFalhaComArquivoBloqueadoSemAlterarOConteudo()
    {
        var caminho = Gravar("bloqueado.java", Utf8("a\n"));
        var conteudo = await arquivos.LerAsync(caminho);

        ResultadoDaGravacao resultado;
        using (new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            resultado = await arquivos.GravarAsync(caminho, conteudo.Local, "b\n", conteudo.Formato, conteudo.Impressao);
        }

        Assert.Equal(SituacaoDoSalvamento.Falha, resultado.Situacao);
        Assert.False(string.IsNullOrWhiteSpace(resultado.Detalhe));
        Assert.Equal(Utf8("a\n"), File.ReadAllBytes(caminho));
        AssertSemTemporarios();
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    public async Task InformaFaltaDePermissaoNaPasta()
    {
        var subpasta = pasta.Combinar("protegida");
        Directory.CreateDirectory(subpasta);
        var caminho = Path.Combine(subpasta, "App.java");
        File.WriteAllBytes(caminho, Utf8("a\n"));
        var conteudo = await arquivos.LerAsync(caminho);
        var pastaInfo = new DirectoryInfo(subpasta);
        var regra = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.CreateFiles, AccessControlType.Deny);
        var acesso = pastaInfo.GetAccessControl();
        acesso.AddAccessRule(regra);
        pastaInfo.SetAccessControl(acesso);
        try
        {
            var resultado = await arquivos.GravarAsync(caminho, conteudo.Local, "b\n", conteudo.Formato, conteudo.Impressao);

            Assert.Equal(SituacaoDoSalvamento.SemPermissao, resultado.Situacao);
            Assert.Equal(Utf8("a\n"), File.ReadAllBytes(caminho));
        }
        finally
        {
            acesso.RemoveAccessRule(regra);
            pastaInfo.SetAccessControl(acesso);
        }

        Assert.Empty(Directory.EnumerateFiles(subpasta, "*.fadda-tmp", new EnumerationOptions { AttributesToSkip = 0 }));
    }

    [Fact]
    public async Task RecusaGravarAcimaDoLimite()
    {
        var caminho = Gravar("limite.txt", Utf8("a"));
        var conteudo = await arquivos.LerAsync(caminho);

        var resultado = await arquivos.GravarAsync(caminho, conteudo.Local, new string('x', LeitorDeCodigoNoDisco.TamanhoMaximoEmBytes + 1), conteudo.Formato, conteudo.Impressao);

        Assert.Equal(SituacaoDoSalvamento.AcimaDoLimite, resultado.Situacao);
        Assert.Equal(Utf8("a"), File.ReadAllBytes(caminho));
    }

    [Fact]
    public async Task RecusaCaractereQueACodificacaoNaoRepresenta()
    {
        var caminho = Gravar("surrogate.java", Utf8("a"));
        var conteudo = await arquivos.LerAsync(caminho);

        var resultado = await arquivos.GravarAsync(caminho, conteudo.Local, "a\uD800b", conteudo.Formato, conteudo.Impressao);

        Assert.Equal(SituacaoDoSalvamento.CaractereNaoRepresentavel, resultado.Situacao);
        Assert.Equal(Utf8("a"), File.ReadAllBytes(caminho));
    }

    [Fact]
    public async Task RecusaGravarOCaractereNulo()
    {
        var caminho = Gravar("nulo.java", Utf8("a"));
        var conteudo = await arquivos.LerAsync(caminho);

        var resultado = await arquivos.GravarAsync(caminho, conteudo.Local, "a\0b", conteudo.Formato, conteudo.Impressao);

        Assert.Equal(SituacaoDoSalvamento.CaractereNulo, resultado.Situacao);
        Assert.Equal(Utf8("a"), File.ReadAllBytes(caminho));
    }

    [Fact]
    public async Task RecusaGravarQuandoAJuncaoPassaAoIrmaoQueDifereSoEmMaiusculas()
    {
        var sensivel = pasta.Combinar("sensivel");
        Directory.CreateDirectory(sensivel);
        Executar("fsutil.exe", "file", "setCaseSensitiveInfo", sensivel, "enable");
        var original = Path.Combine(sensivel, "Dados");
        var irmao = Path.Combine(sensivel, "dados");
        Directory.CreateDirectory(original);
        Directory.CreateDirectory(irmao);
        File.WriteAllBytes(Path.Combine(original, "App.java"), Utf8("a\n"));
        File.WriteAllBytes(Path.Combine(irmao, "App.java"), Utf8("a\n"));
        var juncao = pasta.Combinar("src");
        CriarJuncao(juncao, original);
        var caminho = Path.Combine(juncao, "App.java");
        var conteudo = await arquivos.LerAsync(caminho);
        Directory.Delete(juncao);
        CriarJuncao(juncao, irmao);

        var normal = await arquivos.GravarAsync(caminho, conteudo.Local, "b\n", conteudo.Formato, conteudo.Impressao);
        var sobrescrita = await arquivos.GravarAsync(caminho, conteudo.Local, "b\n", conteudo.Formato, impressaoEsperada: null);

        Assert.Equal(SituacaoDoSalvamento.LocalAlterado, normal.Situacao);
        Assert.Equal(SituacaoDoSalvamento.LocalAlterado, sobrescrita.Situacao);
        Assert.Equal(Utf8("a\n"), File.ReadAllBytes(Path.Combine(irmao, "App.java")));
        Assert.Equal(Utf8("a\n"), File.ReadAllBytes(Path.Combine(original, "App.java")));
        AssertSemTemporarios();
        Directory.Delete(juncao);
    }

    [Fact]
    public async Task GravaQuandoOCaminhoUsaOutraGrafiaDeMaiusculas()
    {
        Directory.CreateDirectory(pasta.Combinar("Fonte"));
        File.WriteAllBytes(pasta.Combinar("Fonte", "App.java"), Utf8("a"));
        var caminho = pasta.Combinar("FONTE", "app.JAVA");
        var conteudo = await arquivos.LerAsync(caminho);

        var resultado = await arquivos.GravarAsync(caminho, conteudo.Local, "b", conteudo.Formato, conteudo.Impressao);

        Assert.Equal(SituacaoDoSalvamento.Gravado, resultado.Situacao);
        Assert.Equal(Utf8("b"), File.ReadAllBytes(pasta.Combinar("Fonte", "App.java")));
        AssertSemTemporarios();
    }

    [Fact]
    public async Task CancelamentoNaoAlteraOArquivoNemDeixaResiduos()
    {
        var caminho = Gravar("cancelado.java", Utf8("a"));
        var conteudo = await arquivos.LerAsync(caminho);

        var resultado = await arquivos.GravarAsync(caminho, conteudo.Local, "b", conteudo.Formato, conteudo.Impressao, new CancellationToken(canceled: true));

        Assert.Equal(SituacaoDoSalvamento.Falha, resultado.Situacao);
        Assert.Contains("cancelado", resultado.Detalhe);
        Assert.Null(resultado.Aviso);
        Assert.Equal(Utf8("a"), File.ReadAllBytes(caminho));
        AssertSemTemporarios();
    }

    [Fact]
    public async Task PreservaOOriginalQuandoASubstituicaoFalhaDepoisDoTemporario()
    {
        var caminho = Gravar("sem-exclusao.java", Utf8("a\n"));
        var conteudo = await arquivos.LerAsync(caminho);

        ResultadoDaGravacao resultado;
        using (new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            resultado = await arquivos.GravarAsync(caminho, conteudo.Local, "b\n", conteudo.Formato, conteudo.Impressao);
        }

        Assert.Equal(SituacaoDoSalvamento.Falha, resultado.Situacao);
        Assert.Null(resultado.Aviso);
        Assert.Equal(Utf8("a\n"), File.ReadAllBytes(caminho));
        AssertSemTemporarios();
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    public async Task ArquivoSemPermissaoDeLeituraNaoEConfundidoComRemovido()
    {
        var caminho = Gravar("sem-leitura.java", Utf8("a\n"));
        var conteudo = await arquivos.LerAsync(caminho);
        var arquivo = new FileInfo(caminho);
        var regra = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.ReadData, AccessControlType.Deny);
        var acesso = arquivo.GetAccessControl();
        acesso.AddAccessRule(regra);
        arquivo.SetAccessControl(acesso);
        try
        {
            var resultado = await arquivos.GravarAsync(caminho, conteudo.Local, "b\n", conteudo.Formato, conteudo.Impressao);

            Assert.Equal(SituacaoDoSalvamento.SemPermissao, resultado.Situacao);
        }
        finally
        {
            acesso.RemoveAccessRule(regra);
            arquivo.SetAccessControl(acesso);
        }

        Assert.Equal(Utf8("a\n"), File.ReadAllBytes(caminho));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RecusaGravarQuandoUmaJuncaoMudaDepoisDaAbertura(bool recriar)
    {
        var original = pasta.Combinar("original");
        var outra = pasta.Combinar("outra");
        var juncao = pasta.Combinar("src");
        Directory.CreateDirectory(original);
        Directory.CreateDirectory(outra);
        File.WriteAllBytes(Path.Combine(original, "App.java"), Utf8("a\n"));
        File.WriteAllBytes(Path.Combine(outra, "App.java"), Utf8("a\n"));
        CriarJuncao(juncao, original);
        var caminho = Path.Combine(juncao, "App.java");
        var conteudo = await arquivos.LerAsync(caminho);
        Directory.Delete(juncao);
        CriarJuncao(juncao, outra);
        if (recriar)
        {
            File.Delete(Path.Combine(outra, "App.java"));
        }

        var resultado = await arquivos.GravarAsync(caminho, conteudo.Local, "b\n", conteudo.Formato, recriar ? null : conteudo.Impressao);

        Assert.Equal(SituacaoDoSalvamento.LocalAlterado, resultado.Situacao);
        Assert.Equal(Utf8("a\n"), File.ReadAllBytes(Path.Combine(original, "App.java")));
        Assert.Equal(!recriar, File.Exists(Path.Combine(outra, "App.java")));
        AssertSemTemporarios();
        Directory.Delete(juncao);
    }

    [Fact]
    public async Task LeituraMantemOsLimitesDoVisualizador()
    {
        var binario = Gravar("App.class", [0xCA, 0xFE, 0xBA, 0xBE, 0x00, 0x00]);
        var grande = Gravar("grande.log", new byte[LeitorDeCodigoNoDisco.TamanhoMaximoEmBytes + 1]);

        await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => arquivos.LerAsync(binario));
        await Assert.ThrowsAsync<FalhaDeOperacaoException>(() => arquivos.LerAsync(grande));
    }

    private void AssertSemTemporarios() =>
        Assert.Empty(Directory.EnumerateFiles(pasta.Caminho, "*.fadda-*", new EnumerationOptions { AttributesToSkip = 0, RecurseSubdirectories = true }));

    private static void CriarJuncao(string juncao, string alvo) =>
        Executar("cmd.exe", "/d", "/c", "mklink", "/J", juncao, alvo);

    private static void Executar(string programa, params string[] argumentos)
    {
        var inicio = new System.Diagnostics.ProcessStartInfo(programa)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        };
        foreach (var argumento in argumentos)
        {
            inicio.ArgumentList.Add(argumento);
        }

        using var processo = System.Diagnostics.Process.Start(inicio)!;
        processo.StandardOutput.ReadToEnd();
        processo.WaitForExit();
        Assert.Equal(0, processo.ExitCode);
    }
}
