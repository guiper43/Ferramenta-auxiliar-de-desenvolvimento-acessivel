using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using AuxiliarDesenvolvimento.App;
using AuxiliarDesenvolvimento.App.Servicos;
using AuxiliarDesenvolvimento.App.ViewModels;
using AuxiliarDesenvolvimento.Infraestrutura.Instalacao;
using AuxiliarDesenvolvimento.Infraestrutura.Processos;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;

namespace AuxiliarDesenvolvimento.Editor.Tests;

[CollectionDefinition("Foco dos menus do Git", DisableParallelization = true)]
public sealed class ColecaoDeFocoDoGit;

[Collection("Foco dos menus do Git")]
public sealed class AcoesDoGitWpfTests
{
    [Theory]
    [InlineData("Alteracoes", "ListaDeNaoPreparadas", 6)]
    [InlineData("Preparadas", "ListaDePreparadas", 5)]
    public void MenuPreservaParametrosEFocoEEncurtaPercurso(string secao, string nomeDaLista, int total)
    {
        ExecutarEmSta(() =>
        {
            var pasta = Path.Combine(Path.GetTempPath(), "fadda-menu-" + Guid.NewGuid().ToString("N"));
            var registrar = typeof(App.App).GetMethod("RegistrarServicos", BindingFlags.NonPublic | BindingFlags.Static)!;
            var servicos = (ServiceCollection)registrar.Invoke(null, [pasta, new PastasDoUsuario(pasta, false), new ScriptDeSincronizacaoNaPasta(Path.Combine(pasta, "scripts"))])!;
            servicos.AddSingleton<IAnunciador, AnunciadorSilencioso>();
            using var provedor = servicos.BuildServiceProvider();
            var janela = provedor.GetRequiredService<MainWindow>();
            janela.Opacity = 0;
            try
            {
                janela.Show();
                ProcessarEventos();
                foreach (var nome in new[] { "TelaDeRepositorios", "TelaCodigo", "SecaoAlteracoes", "SecaoPreparadas", "SecaoHistorico", "SecaoFuncoes" })
                {
                    if (janela.FindName(nome) is UIElement elemento) elemento.Visibility = Visibility.Collapsed;
                }
                ((UIElement)janela.FindName("AmbienteDoRepositorio")).Visibility = Visibility.Visible;
                ((UIElement)janela.FindName("TelaGit")).Visibility = Visibility.Visible;
                var painel = (Grid)janela.FindName("Secao" + secao);
                painel.Visibility = Visibility.Visible;
                var botao = (Button)janela.FindName("AcoesDas" + secao);
                var lista = (ListBox)janela.FindName(nomeDaLista);
                lista.ItemsSource = new[] { "arquivo.txt" };
                lista.SelectedIndex = 0;
                var naoPreparada = new object();
                var preparada = new object();
                var parametro = secao == "Preparadas" ? preparada : naoPreparada;
                string? acaoExecutada = null;
                object? recebido = null;
                var execucoes = 0;
                IInputElement? focoNaExecucao = null;
                RelayCommand<object> CriarComando(string acao) => new(valor =>
                {
                    acaoExecutada = acao;
                    execucoes++;
                    recebido = valor;
                    focoNaExecucao = Keyboard.FocusedElement;
                });
                botao.DataContext = new
                {
                    PrepararCommand = CriarComando("Preparar"),
                    RemoverDaPreparacaoCommand = CriarComando("RemoverDaPreparacao"),
                    PrepararTodasCommand = CriarComando("PrepararTodas"),
                    RemoverTodasDaPreparacaoCommand = CriarComando("RemoverTodasDaPreparacao"),
                    VerDiferencasCommand = CriarComando("VerDiferencas"),
                    AbrirArquivoCommand = CriarComando("AbrirArquivo"),
                    DescartarCommand = CriarComando("Descartar"),
                    AtualizarCommand = CriarComando("Atualizar"),
                    NaoPreparadaSelecionada = naoPreparada,
                    PreparadaSelecionada = preparada,
                };
                var emPrimeiroPlano = janela.Activate();
                janela.UpdateLayout();
                var itemDaLista = (ListBoxItem)lista.ItemContainerGenerator.ContainerFromIndex(0);
                itemDaLista.Focus();
                Assert.True(itemDaLista.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)));
                Assert.Same(botao, Keyboard.FocusedElement);
                botao.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                ProcessarEventos();
                var menu = botao.ContextMenu;
                Assert.True(menu.IsOpen);
                Assert.Equal(total, menu.Items.Count);
                var primeiro = (MenuItem)menu.Items[0];
                Assert.Same(primeiro, FocusManager.GetFocusedElement(menu));
                if (emPrimeiroPlano)
                {
                    Assert.Same(primeiro, Keyboard.FocusedElement);
                }
                string[] acoesEsperadas = secao == "Preparadas"
                    ? ["RemoverDaPreparacao", "RemoverTodasDaPreparacao", "VerDiferencas", "AbrirArquivo", "Descartar"]
                    : ["Preparar", "PrepararTodas", "VerDiferencas", "AbrirArquivo", "Descartar", "Atualizar"];
                for (var indice = 0; indice < total; indice++)
                {
                    if (indice > 0)
                    {
                        botao.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        ProcessarEventos();
                    }
                    var itemDoMenu = (MenuItem)menu.Items[indice];
                    Assert.NotNull(itemDoMenu.Command);
                    var peer = new MenuItemAutomationPeer(itemDoMenu);
                    ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
                    ProcessarEventos();
                    Assert.Equal(indice + 1, execucoes);
                    Assert.Equal(acoesEsperadas[indice], acaoExecutada);
                    Assert.False(menu.IsOpen);
                    Assert.Same(indice is 1 or 5 ? null : parametro, recebido);
                    Assert.Same(botao, focoNaExecucao);
                    Assert.Same(botao, Keyboard.FocusedElement);
                }
                Assert.True(botao.MoveFocus(new TraversalRequest(FocusNavigationDirection.Previous)));
                Assert.Same(itemDaLista, Keyboard.FocusedElement);
                botao.Focus();
                botao.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                ProcessarEventos();
                primeiro.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(primeiro), 0, Key.Escape)
                {
                    RoutedEvent = Keyboard.KeyDownEvent,
                });
                ProcessarEventos();
                Assert.False(menu.IsOpen);
                Assert.Same(botao, Keyboard.FocusedElement);
                if (secao == "Preparadas")
                {
                    Assert.True(botao.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)));
                    var amend = Assert.IsType<CheckBox>(Keyboard.FocusedElement);
                    Assert.Contains("amend", amend.Content.ToString());
                    Assert.True(amend.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)));
                    Assert.Same(janela.FindName("CampoMensagemDoCommit"), Keyboard.FocusedElement);
                    Assert.True(amend.Focus());
                    Assert.True(amend.MoveFocus(new TraversalRequest(FocusNavigationDirection.Previous)));
                    Assert.Same(botao, Keyboard.FocusedElement);
                    var mensagem = (TextBox)janela.FindName("CampoMensagemDoCommit");
                    mensagem.Text = "rascunho preservado";
                    AccessKeyManager.ProcessKey(PresentationSource.FromVisual(janela), "O", false);
                    Assert.Same(mensagem, Keyboard.FocusedElement);
                    Assert.Equal("rascunho preservado", mensagem.Text);
                    var percurso = new List<Control> { mensagem };
                    foreach (var rotulo in new[] { "Desativar _verificação (--no-verify)", "_Fazer commit", "Commit e e_nviar (push)", "Reset _soft para posição...", "Enviar (p_ush)" })
                    {
                        Assert.True(percurso[^1].MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)));
                        var controle = Assert.IsAssignableFrom<ContentControl>(Keyboard.FocusedElement);
                        Assert.Equal(rotulo, controle.Content);
                        percurso.Add(controle);
                    }
                    for (var indice = percurso.Count - 1; indice > 0; indice--)
                    {
                        Assert.True(percurso[indice].MoveFocus(new TraversalRequest(FocusNavigationDirection.Previous)));
                        Assert.Same(percurso[indice - 1], Keyboard.FocusedElement);
                    }
                }
            }
            finally
            {
                typeof(MainWindow).GetField("podeFechar", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(janela, true);
                janela.Close();
                provedor.Dispose();
                if (Directory.Exists(pasta))
                {
                    Directory.Delete(pasta, recursive: true);
                }
            }
        });
    }

    private static void ProcessarEventos()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => frame.Continue = false);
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
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "O teste WPF não terminou em 30 segundos.");
        if (falha is not null)
        {
            throw new AggregateException("Falha no teste WPF STA.", falha);
        }
    }

    private sealed class AnunciadorSilencioso : IAnunciador
    {
        public void Anunciar(string mensagem) { }
    }
}
