using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using AuxiliarDesenvolvimento.App.Views;

namespace AuxiliarDesenvolvimento.Editor.Tests;

public sealed class AbasDoRepositorioTests
{
    [Theory]
    [InlineData(Key.Home, 1)]
    [InlineData(Key.End, 0)]
    public void TeclaVindaDoConteudoDaAbaNaoTrocaDeAbaNemEhConsumida(Key tecla, int abaComFoco)
    {
        ExecutarEmSta(() =>
        {
            var (abas, primeira, segunda) = CriarAbas();
            var aba = abaComFoco == 0 ? primeira : segunda;
            var conteudo = new Button();
            aba.Content = conteudo;
            ExibirEmJanela(abas, () =>
            {
                abas.SelectedItem = aba;
                ProcessarFila();

                var evento = Pressionar(conteudo, tecla);

                Assert.Same(aba, abas.SelectedItem);
                Assert.False(evento.Handled);
            });
        });
    }

    [Fact]
    public void HomeNoCabecalhoDaAbaVaiParaAPrimeiraAba()
    {
        ExecutarEmSta(() =>
        {
            var (abas, primeira, segunda) = CriarAbas();
            ExibirEmJanela(abas, () =>
            {
                abas.SelectedIndex = 1;
                ProcessarFila();

                var evento = Pressionar(segunda, Key.Home);

                Assert.Same(primeira, abas.SelectedItem);
                Assert.True(evento.Handled);
            });
        });
    }

    private static (AbasDoRepositorio Abas, TabItem Primeira, TabItem Segunda) CriarAbas()
    {
        var primeira = new TabItem { Header = "Build" };
        var segunda = new TabItem { Header = "Código" };
        var abas = new AbasDoRepositorio();
        abas.Items.Add(primeira);
        abas.Items.Add(segunda);
        return (abas, primeira, segunda);
    }

    private static KeyEventArgs Pressionar(System.Windows.UIElement origem, Key tecla)
    {
        var evento = new KeyEventArgs(Keyboard.PrimaryDevice, new FonteDeTeste(), 0, tecla)
        {
            RoutedEvent = Keyboard.KeyDownEvent
        };
        origem.RaiseEvent(evento);
        return evento;
    }

    private static void ExibirEmJanela(System.Windows.UIElement conteudo, Action verificar)
    {
        var janela = new System.Windows.Window
        {
            Width = 600,
            Height = 400,
            ShowInTaskbar = false,
            WindowStyle = System.Windows.WindowStyle.None,
            Opacity = 0,
            Content = conteudo
        };

        try
        {
            janela.Show();
            ProcessarFila();
            verificar();
        }
        finally
        {
            janela.Close();
            ProcessarFila();
        }
    }

    private static void ProcessarFila()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(
            DispatcherPriority.Background,
            new DispatcherOperationCallback(_ =>
            {
                frame.Continue = false;
                return null;
            }),
            null);
        Dispatcher.PushFrame(frame);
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
            IsBackground = true
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "O teste WPF não terminou em 30 segundos.");

        if (falha is not null)
        {
            throw new AggregateException("Falha no teste WPF STA.", falha);
        }
    }

    private sealed class FonteDeTeste : System.Windows.PresentationSource
    {
        public override System.Windows.Media.Visual? RootVisual { get; set; }

        public override bool IsDisposed => false;

        protected override System.Windows.Media.CompositionTarget? GetCompositionTargetCore() => null;
    }
}
