using System.Windows.Automation.Peers;
using System.Windows.Threading;
using AuxiliarDesenvolvimento.App.Views;

namespace AuxiliarDesenvolvimento.Editor.Tests;

public sealed class ItemDeMenuDeEstadoTests
{
    [Fact]
    public void TrocaORotuloPeloEstadoSemSeApresentarComoItemDeMarcar()
    {
        ExecutarEmSta(() =>
        {
            var item = new ItemDeMenuDeEstado
            {
                RotuloParado = "E_xecutar o método deve__somar",
                RotuloEmExecucao = "Parar o método deve__somar",
                AtalhoParado = "Shift+F10",
                AtalhoEmExecucao = "Ctrl+F2",
            };
            var peer = UIElementAutomationPeer.CreatePeerForElement(item);

            Assert.Equal("Executar o método deve_somar", peer.GetName());
            Assert.Equal("Shift+F10", item.InputGestureText);
            Assert.Null(peer.GetPattern(PatternInterface.Toggle));
            Assert.NotNull(peer.GetPattern(PatternInterface.Invoke));

            item.EmExecucao = true;
            Assert.Equal("Parar o método deve_somar", peer.GetName());
            Assert.Equal("Ctrl+F2", item.InputGestureText);

            item.EmExecucao = false;
            Assert.Equal("Executar o método deve_somar", peer.GetName());
            Assert.Equal("Shift+F10", item.InputGestureText);
        });
    }

    [Fact]
    public void MantemORotuloParadoQuandoFaltaORotuloDeParar()
    {
        ExecutarEmSta(() =>
        {
            var item = new ItemDeMenuDeEstado { RotuloParado = "Executar _clean install", EmExecucao = true };

            Assert.Equal("Executar _clean install", item.Header);
        });
    }

    private static void ExecutarEmSta(Action acao)
    {
        Exception? falha = null;
        var thread = new Thread(() =>
        {
            try
            {
                acao();
            }
            catch (Exception ex)
            {
                falha = ex;
            }
            finally
            {
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        })
        {
            IsBackground = true,
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "O teste WPF não terminou em 30 segundos.");
        if (falha is not null)
        {
            throw new AggregateException("Falha no teste WPF STA.", falha);
        }
    }
}
