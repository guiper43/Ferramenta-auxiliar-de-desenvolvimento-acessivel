using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Repositorios;

public sealed class PublicacaoDoContextPathTests
{
    [Theory]
    [InlineData(@"C:\OneDrive")]
    [InlineData(@"C:\OneDrive\servico-context-path")]
    [InlineData(@"C:\OneDrive\servico-context-path\repositorio")]
    public void RecusaOrigemEDestinoSobrepostos(string raiz)
    {
        var resultado = new PublicacaoDoContextPath(@"C:\OneDrive").DestinoDe("servico", raiz);

        Assert.False(resultado.Sucesso);
        Assert.Contains("precisam ficar separadas", resultado.Mensagem);
    }

    [Fact]
    public void AceitaPastasComPrefixoEmComum()
    {
        var resultado = new PublicacaoDoContextPath(@"C:\OneDrive")
            .DestinoDe("servico", @"C:\OneDrive\servico-context-path-extra");

        Assert.True(resultado.Sucesso);
        Assert.Equal(@"C:\OneDrive\servico-context-path", resultado.Valor);
    }

    [Fact]
    public void ContextPathExistenteNaoDependeDoOneDriveENaoRenomeiaAPasta()
    {
        var existente = Directory.CreateTempSubdirectory("ctx-existente").FullName;
        try
        {
            var resultado = new PublicacaoDoContextPath(null).DestinoDe("servico", @"C:\repos\servico", existente + @"\");

            Assert.True(resultado.Sucesso);
            Assert.Equal(existente, resultado.Valor);
        }
        finally
        {
            Directory.Delete(existente);
        }
    }

    [Theory]
    [InlineData(@"ctx\servico", "caminho completo")]
    [InlineData(@"C:\", "raiz de uma unidade")]
    [InlineData(@"\\?\C:\ctx\servico", "sem o prefixo")]
    [InlineData(@"\\.\C:\ctx\servico", "sem o prefixo")]
    [InlineData(@"C:\auxiliar-teste-pasta-inexistente-7f3a", "não está disponível. Reconecte a pasta ou desmarque Usar ContextPath existente")]
    public void RecusaContextPathExistenteInvalido(string caminho, string mensagem)
    {
        var resultado = new PublicacaoDoContextPath(@"C:\OneDrive").DestinoDe("servico", @"C:\repos\servico", caminho);

        Assert.False(resultado.Sucesso);
        Assert.Contains(mensagem, resultado.Mensagem);
    }

    [Fact]
    public void ValidaONomeTambemComContextPathExistente()
    {
        var resultado = new PublicacaoDoContextPath(null).DestinoDe("nome?", @"C:\repos\servico", Path.GetTempPath());

        Assert.False(resultado.Sucesso);
        Assert.Contains("nome original", resultado.Mensagem);
    }

    [Fact]
    public void RecusaContextPathExistenteDentroDoRepositorio()
    {
        var raiz = Directory.CreateTempSubdirectory("repo").FullName;
        var interna = Directory.CreateDirectory(Path.Combine(raiz, "ctx")).FullName;
        try
        {
            var resultado = new PublicacaoDoContextPath(null).DestinoDe("servico", raiz, interna);

            Assert.False(resultado.Sucesso);
            Assert.Contains("precisam ficar separadas", resultado.Mensagem);
        }
        finally
        {
            Directory.Delete(raiz, recursive: true);
        }
    }

    [Fact]
    public void RecusaContextPathExistenteQuePassaPorJuncao()
    {
        var pastaDoTeste = Directory.CreateTempSubdirectory("juncao").FullName;
        var alvo = Directory.CreateDirectory(Path.Combine(pastaDoTeste, "alvo")).FullName;
        Directory.CreateDirectory(Path.Combine(alvo, "ctx"));
        var juncao = Path.Combine(pastaDoTeste, "atalho");
        try
        {
            using (var processo = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe")
            {
                ArgumentList = { "/c", "mklink", "/J", juncao, alvo },
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
            })!)
            {
                processo.StandardOutput.ReadToEnd();
                processo.WaitForExit();
                Assert.Equal(0, processo.ExitCode);
            }

            var resultado = new PublicacaoDoContextPath(null).DestinoDe("servico", @"C:\repos\servico", Path.Combine(juncao, "ctx"));

            Assert.False(resultado.Sucesso);
            Assert.Contains($"link simbólico ou junção em {juncao}", resultado.Mensagem);
        }
        finally
        {
            Directory.Delete(juncao);
            Directory.Delete(pastaDoTeste, recursive: true);
        }
    }
}
