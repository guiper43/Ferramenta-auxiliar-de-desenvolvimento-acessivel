using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Repositorios;

public class LimitesDeCaminhoTests
{
    [Theory]
    [InlineData(40, 137)]
    [InlineData(64, 113)]
    public void CalculaMaximoDoDestinoMedidoNaFaseZero(int tamanhoDoHash, int maximo)
    {
        Assert.Equal(maximo, LimitesDeCaminho.MaximoDoDestino(tamanhoDoHash));
    }

    [Fact]
    public void AceitaDestinoNoLimiteERecusaUmCaractereAMais()
    {
        var noLimite = @"C:\" + new string('a', 134);
        var acima = noLimite + "a";

        Assert.Null(LimitesDeCaminho.ValidarDestino(noLimite, 40));
        Assert.Contains("138 caracteres e o máximo é 137", LimitesDeCaminho.ValidarDestino(acima, 40));
    }

    [Fact]
    public void MontaDestinoComSufixoContextPathDoFluxoAtual()
    {
        Assert.Equal(
            @"C:\ctx\seguros-auto-simulacao-context-path",
            LimitesDeCaminho.MontarDestino(@"C:\ctx", "seguros-auto-simulacao"));
    }

    [Fact]
    public void ContaArquivosAcimaDe259CaracteresEInformaOMaior()
    {
        var raiz = @"C:\r";
        var noLimite = new string('a', 259 - raiz.Length - 1);
        var acima = new string('b', 260 - raiz.Length - 1);
        var maior = "pasta/" + new string('c', 270 - raiz.Length - 7);

        var verificacao = LimitesDeCaminho.VerificarOrigem(raiz, [noLimite, acima, maior, "curto.java"]);

        Assert.Equal(2, verificacao.QuantidadeAcimaDoLimite);
        Assert.Equal(270, verificacao.MaiorCaminho!.Length);
        Assert.Contains("2 arquivo(s)", verificacao.DescreverAviso());
    }

    [Fact]
    public void NaoAvisaQuandoTodosOsCaminhosCabem()
    {
        var verificacao = LimitesDeCaminho.VerificarOrigem(@"C:\r", ["src/Main.java"]);

        Assert.False(verificacao.TemCaminhosLongos);
        Assert.Null(verificacao.DescreverAviso());
    }
}
