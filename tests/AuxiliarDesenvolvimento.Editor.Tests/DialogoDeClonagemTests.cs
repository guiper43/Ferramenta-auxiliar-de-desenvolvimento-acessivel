using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.App.Servicos;
using AuxiliarDesenvolvimento.App.Views;

namespace AuxiliarDesenvolvimento.Editor.Tests;

public sealed class DialogoDeClonagemTests
{
    [Fact]
    public void SoEntregaPastaDepoisDeClonarEBloqueiaNovoPedidoDuranteExecucao()
    {
        ExecutarEmSta(() =>
        {
            var termino = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var chamadas = 0;
            var dialogo = CriarDialogo(new ClonadorSimulado((pedido, _) =>
            {
                chamadas++;
                Assert.Equal("https://servidor/projeto.git", pedido.Endereco);
                return termino.Task;
            }));
            Exception? falha = null;
            dialogo.Loaded += async (_, _) =>
            {
                try
                {
                    Preencher(dialogo);
                    Botao(dialogo, "BotaoClonar").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    Assert.False(((FrameworkElement)dialogo.FindName("Campos")).IsEnabled);
                    Assert.False(Botao(dialogo, "BotaoClonar").IsEnabled);
                    Assert.Null(dialogo.PastaClonada);
                    Botao(dialogo, "BotaoClonar").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.Equal(1, chamadas);
                    termino.SetResult();
                }
                catch (Exception ex)
                {
                    falha = ex;
                    termino.TrySetCanceled();
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    dialogo.Close();
                }
            };
            var resultado = dialogo.ShowDialog();
            if (falha is not null) throw falha;
            Assert.True(resultado);
            Assert.Equal(@"C:\repositorios\nova-copia", dialogo.PastaClonada);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancelarOuFecharAguardaEncerramentoSemEntregarPasta(bool fechar)
    {
        ExecutarEmSta(() =>
        {
            var termino = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            CancellationToken token = default;
            var dialogo = CriarDialogo(new ClonadorSimulado((_, cancelamento) =>
            {
                token = cancelamento;
                return termino.Task;
            }));
            Exception? falha = null;
            dialogo.Loaded += async (_, _) =>
            {
                try
                {
                    Preencher(dialogo);
                    Botao(dialogo, "BotaoClonar").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    if (fechar) dialogo.Close();
                    else Botao(dialogo, "BotaoCancelar").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.True(token.IsCancellationRequested);
                    Assert.True(dialogo.IsVisible);
                    Assert.False(Botao(dialogo, "BotaoCancelar").IsEnabled);
                    Assert.Null(dialogo.PastaClonada);
                    termino.SetCanceled(token);
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    Assert.True(Botao(dialogo, "BotaoCancelar").IsEnabled);
                    Assert.True(Botao(dialogo, "BotaoClonar").IsEnabled);
                    Assert.Null(dialogo.PastaClonada);
                    Assert.Contains("Clonagem cancelada", ((TextBox)dialogo.FindName("CampoSituacao")).Text);
                }
                catch (Exception ex) { falha = ex; }
                finally
                {
                    termino.TrySetCanceled();
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    dialogo.Close();
                }
            };
            Assert.False(dialogo.ShowDialog());
            if (falha is not null) throw falha;
        });
    }

    private static DialogoDeClonagem CriarDialogo(IClonadorDeRepositorio clonador) => new(clonador, new AnunciadorSilencioso()) { Opacity = 0 };

    private static Button Botao(DialogoDeClonagem dialogo, string nome) => (Button)dialogo.FindName(nome);

    private static void Preencher(DialogoDeClonagem dialogo)
    {
        ((TextBox)dialogo.FindName("CampoEndereco")).Text = "https://servidor/projeto.git";
        ((TextBox)dialogo.FindName("CampoDestino")).Text = @"C:\repositorios\nova-copia";
    }

    private static void ExecutarEmSta(Action acao)
    {
        Exception? falha = null;
        var thread = new Thread(() =>
        {
            try { acao(); }
            catch (Exception ex) { falha = ex; }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "O teste WPF não terminou em 30 segundos.");
        if (falha is not null) throw new AggregateException("Falha no teste WPF STA.", falha);
    }

    private sealed class ClonadorSimulado(Func<PedidoDeClonagem, CancellationToken, Task> clonar) : IClonadorDeRepositorio
    {
        public Task ClonarAsync(PedidoDeClonagem pedido, CancellationToken cancelamento = default) => clonar(pedido, cancelamento);
    }

    private sealed class AnunciadorSilencioso : IAnunciador
    {
        public void Anunciar(string mensagem) { }
    }
}
