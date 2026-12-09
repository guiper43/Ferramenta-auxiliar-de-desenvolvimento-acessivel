using AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.ControleDeVersao;

public class DiferencaLegivelTests
{
    [Fact]
    public void DescreveCadaLinhaComNumeroEAcao()
    {
        var diff = string.Join("\n",
            "diff --git a/App.java b/App.java",
            "index 111..222 100644",
            "--- a/App.java",
            "+++ b/App.java",
            "@@ -10,3 +10,3 @@ class App {",
            " int a;",
            "-int b;",
            "+int c;",
            " int d;",
            "@@ -40,2 +40,3 @@",
            " x();",
            "+y();",
            " z();",
            "");

        var diferenca = DiferencaLegivel.DeDiffUnificado(diff);

        Assert.Equal("2 linhas adicionadas e 1 linha removida, em 2 trechos.", diferenca.Resumo);
        Assert.Equal(
            [
                "Trecho 1 de 2, a partir da linha 10: 1 linha adicionada e 1 linha removida.",
                "Linha 10: int a;",
                "Removida 11: int b;",
                "Adicionada 11: int c;",
                "Linha 12: int d;",
                "Trecho 2 de 2, a partir da linha 40: 1 linha adicionada.",
                "Linha 40: x();",
                "Adicionada 41: y();",
                "Linha 42: z();",
            ],
            diferenca.Texto.Split(Environment.NewLine));
        Assert.Equal([1, 6], diferenca.Trechos.Select(trecho => trecho.Linha));
    }

    [Fact]
    public void TrataArquivoBinarioESemDiferencas()
    {
        Assert.Equal(DiferencaLegivel.AvisoDeArquivoBinario, DiferencaLegivel.DeDiffUnificado("diff --git a/x.png b/x.png\nBinary files a/x.png and b/x.png differ\n").Resumo);
        Assert.Equal("Sem diferenças de conteúdo.", DiferencaLegivel.DeDiffUnificado("diff --git a/x b/x\nold mode 100644\nnew mode 100755\n").Resumo);
        Assert.Equal(DiferencaLegivel.AvisoDeArquivoBinario, DiferencaLegivel.DeArquivoNovo("a\0b").Resumo);
    }

    [Fact]
    public void MostraArquivoNovoComoLinhasAdicionadas()
    {
        var diferenca = DiferencaLegivel.DeArquivoNovo("primeira\r\nsegunda\r\n");

        Assert.Equal("2 linhas adicionadas, em 1 trecho.", diferenca.Resumo);
        Assert.EndsWith("Adicionada 1: primeira" + Environment.NewLine + "Adicionada 2: segunda", diferenca.Texto);
    }

    [Fact]
    public void MarcaCadaConflitoDoArquivo()
    {
        var diferenca = DiferencaLegivel.DeArquivoEmConflito("a\n<<<<<<< HEAD\nb\n=======\nc\n>>>>>>> outra\n");

        Assert.Equal("Arquivo em conflito, 1 conflito marcado.", diferenca.Resumo);
        var trecho = Assert.Single(diferenca.Trechos);
        Assert.Equal(2, trecho.Linha);
        Assert.Equal("Conflito 1 de 1, linha 2.", trecho.Descricao);
    }

    [Fact]
    public void ResumeErroDoGitSemDicasENormalizaMensagem()
    {
        Assert.Equal(
            "error: failed to push some refs to 'origin'",
            MensagemDoGit.Resumir("hint: Updates were rejected\nerror: failed to push some refs to 'origin'\nhint: use pull\n", string.Empty));
        Assert.Equal("O Git não informou o motivo.", MensagemDoGit.Resumir(string.Empty, "  "));
        Assert.Equal("feat: resumo\n\ncorpo", MensagemDoGit.NormalizarMensagemDeCommit("feat: resumo  \r\n\r\ncorpo\r\n\r\n"));
    }
}
