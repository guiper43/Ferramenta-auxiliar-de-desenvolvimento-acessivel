using System.Diagnostics;
using AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;
using AuxiliarDesenvolvimento.Infraestrutura.Git;

namespace AuxiliarDesenvolvimento.Infraestrutura.Tests.Git;

public sealed class ArvoreDeProcessosTests
{
    [Fact]
    public async Task EncontraFilhoAtivoEReconheceQuandoEleTermina()
    {
        using var pai = Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 30 127.0.0.1 >nul") { CreateNoWindow = true, UseShellExecute = false })!;
        try
        {
            IReadOnlyList<ProcessoDoGit> filhos = [];
            for (var tentativa = 0; tentativa < 50 && filhos.Count == 0; tentativa++)
            {
                await Task.Delay(100);
                filhos = ArvoreDeProcessos.Descendentes(pai);
            }

            Assert.NotEmpty(filhos);
            Assert.All(filhos, filho => Assert.True(filho.Continua()));
            Assert.Equal(filhos, await ArvoreDeProcessos.AguardarEncerramentoAsync(filhos, TimeSpan.FromMilliseconds(200)));

            pai.Kill(entireProcessTree: true);
            Assert.Empty(await ArvoreDeProcessos.AguardarEncerramentoAsync(filhos, TimeSpan.FromSeconds(10)));
            Assert.All(filhos, filho => Assert.False(filho.Continua()));
        }
        finally
        {
            if (!pai.HasExited)
            {
                pai.Kill(entireProcessTree: true);
            }
        }
    }

    [Fact]
    public async Task PidReutilizadoPorOutroProcessoNaoContaComoGitAtivo()
    {
        using var atual = Process.GetCurrentProcess();
        var outraInstancia = new ProcessoDoGit(atual.Id, atual.StartTime.AddSeconds(-1));

        Assert.True(new ProcessoDoGit(atual.Id, atual.StartTime).Continua());
        Assert.False(outraInstancia.Continua());
        Assert.Empty(await ArvoreDeProcessos.AguardarEncerramentoAsync([outraInstancia], TimeSpan.FromSeconds(1)));
    }
}
