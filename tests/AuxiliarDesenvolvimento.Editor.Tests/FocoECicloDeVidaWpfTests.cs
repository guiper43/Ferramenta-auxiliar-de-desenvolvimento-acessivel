using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using AuxiliarDesenvolvimento.App.Editor.Views;
using AuxiliarDesenvolvimento.App.Editor;
using AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

namespace AuxiliarDesenvolvimento.Editor.Tests;

public sealed class FocoECicloDeVidaWpfTests
{
    private static readonly TimeSpan PrazoDoTesteWpf = TimeSpan.FromSeconds(30);

    [Fact]
    public void ResultadoDeAtalhoNaoConsomePedidoDoHostEResultadoCanceladoNaoAnuncia()
    {
        ExecutarEmSta(() =>
        {
            var painel = new PainelMonacoWebView2();
            var tipo = typeof(PainelMonacoWebView2);
            const System.Reflection.BindingFlags acesso = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var campo = tipo.GetField("navegacaoComFocoPendente", acesso)!;
            var registrar = tipo.GetMethod("RegistrarResultadoDeNavegacao", acesso)!;
            var recebidos = new List<ResultadoDeNavegacaoDeDeclaracao>();
            painel.NavegacaoDeDeclaracaoConcluida += (_, resultado) => recebidos.Add(resultado);
            campo.SetValue(painel, (1, "arquivo", false));
            var resultado = new MensagemDoEditor("navegacaoDeclaracao", IdDocumento: "arquivo",
                Versao: 1, Revisao: 1, Pedido: 1, Situacao: "semProxima", OrigemAtalho: true);

            registrar.Invoke(painel, [resultado]);
            Assert.NotNull(campo.GetValue(painel));
            Assert.Single(recebidos);

            registrar.Invoke(painel, [resultado with { OrigemAtalho = false }]);
            Assert.Null(campo.GetValue(painel));
            Assert.Equal(2, recebidos.Count);

            campo.SetValue(painel, (2, "arquivo", false));
            painel.CancelarFocoPendente();
            registrar.Invoke(painel, [resultado with { Pedido = 2, OrigemAtalho = false }]);
            Assert.Equal(2, recebidos.Count);

            campo.SetValue(painel, (3, "arquivo", false));
            registrar.Invoke(painel, [resultado with { Pedido = 2, OrigemAtalho = false }]);
            Assert.NotNull(campo.GetValue(painel));
            Assert.Equal(2, recebidos.Count);
        });
    }

    [Fact]
    public void PainelTextBoxPreservaModoTabBuscaSubstituicaoEDesfazer()
    {
        ExecutarEmSta(() =>
        {
            var painel = new PainelTextBoxReferencia();
            ExibirEmJanela(painel, () =>
            {
                var exemplo = ExemplosDeCodigo.ObterPorId("classe-java").GerarConteudo();
                var documento = new DocumentoEmMemoria("tb-1", "classe-java", "Classe Java", "PedidoService.java", "java", exemplo);
                painel.ConteudoAlterado += (_, texto) => documento.AtualizarTexto(texto);

                painel.CarregarDocumento(documento.TextoAtual, tabMoveFoco: true);
                Assert.True(painel.TabMoveFoco);

                painel.DefinirModoTab(tabMoveFoco: false, notificar: false);
                Assert.False(painel.TabMoveFoco);

                painel.IrParaLinha(10);
                Assert.Equal(10, painel.LinhaAtual);

                painel.AbrirBusca(comSubstituicao: true);
                Assert.True(painel.BuscaVisivel);
                Campo(painel, "CampoBusca").Text = "PedidoService";
                Campo(painel, "CampoSubstituicao").Text = "PedidoServiceEditado";
                Assert.True(painel.SubstituirOcorrenciaAtual());
                Assert.True(documento.Modificado);
                Assert.Contains("PedidoServiceEditado", painel.TextoAtual, StringComparison.Ordinal);

                painel.Desfazer();
                Assert.False(documento.Modificado);
                Assert.DoesNotContain("PedidoServiceEditado", painel.TextoAtual, StringComparison.Ordinal);

                painel.Refazer();
                Assert.Contains("PedidoServiceEditado", painel.TextoAtual, StringComparison.Ordinal);

                painel.FecharBuscaERetornarFoco();
                Assert.False(painel.BuscaVisivel);
            });
        });
    }

    [Fact]
    public void PainelTextBoxMedeCadaEdicaoAteOProximoQuadroSemEsperarDebounce()
    {
        ExecutarEmSta(() =>
        {
            var painel = new PainelTextBoxReferencia();
            ExibirEmJanela(painel, () =>
            {
                var medicoesDeEdicao = new List<(double DuracaoMs, int ComprimentoEmCaracteres)>();
                painel.MedicaoRegistrada += (_, medicao) =>
                {
                    if (medicao.Operacao == PainelTextBoxReferencia.OperacaoDeEdicao)
                    {
                        medicoesDeEdicao.Add((medicao.DuracaoMs, medicao.ComprimentoEmCaracteres));
                    }
                };

                painel.CarregarDocumento("linha 1\r\nlinha 2", tabMoveFoco: true);
                var editor = Campo(painel, "EditorTexto");
                editor.CaretIndex = 0;
                editor.SelectedText = "a";
                editor.SelectedText = "b";
                Assert.Empty(medicoesDeEdicao);

                ProcessarFila();
                Assert.Equal(painel.TextoAtual.Length, Assert.Single(medicoesDeEdicao).ComprimentoEmCaracteres);

                editor.SelectedText = "c";
                ProcessarFila();
                Assert.Equal(2, medicoesDeEdicao.Count);
                Assert.Equal(painel.TextoAtual.Length, medicoesDeEdicao[1].ComprimentoEmCaracteres);
                Assert.All(medicoesDeEdicao, medicao => Assert.True(medicao.DuracaoMs >= 0));

                editor.SelectedText = "d";
                painel.CarregarDocumento("outro exemplo", tabMoveFoco: true);
                editor.CaretIndex = 0;
                editor.SelectedText = "e";
                ProcessarFila();
                Assert.Equal(3, medicoesDeEdicao.Count);
                Assert.Equal(painel.TextoAtual.Length, medicoesDeEdicao[2].ComprimentoEmCaracteres);
            });
        });
    }

    [Fact]
    public void PainelTextBoxCarregaEEditaArquivoGrandeProximoDe4MiB()
    {
        ExecutarEmSta(() =>
        {
            var painel = new PainelTextBoxReferencia();
            ExibirEmJanela(painel, () =>
            {
                var operacoes = new List<string>();
                painel.MedicaoRegistrada += (_, medicao) => operacoes.Add(medicao.Operacao);
                var grande = ExemplosDeCodigo.ObterPorId("arquivo-grande").GerarConteudo();

                painel.CarregarDocumento(grande, tabMoveFoco: true);
                var editor = Campo(painel, "EditorTexto");
                editor.CaretIndex = 0;
                editor.SelectedText = " ";
                ProcessarFila();

                Assert.Equal(grande.Length + 1, painel.TextoAtual.Length);
                Assert.Contains("Abertura de exemplo", operacoes);
                Assert.Contains(PainelTextBoxReferencia.OperacaoDeEdicao, operacoes);
            });
        });
    }

    [Fact]
    public void PainelMonacoSemInicializarGuardaODocumentoEEncerraSemEnviarMensagens()
    {
        ExecutarEmSta(() =>
        {
            var painel = new PainelMonacoWebView2();
            ExibirEmJanela(painel, () =>
            {
                var documento = new DocumentoEmMemoria("mc-1", "classe-java", "Classe Java", "PedidoService.java", "java", "class A {}");

                painel.CarregarDocumento(documento, modoTabMoveFoco: false);
                painel.IrParaLinha(3);
                painel.AbrirBusca(comSubstituicao: false);
                painel.ExecutarAcao("desfazer");

                Assert.False(painel.EditorPronto);
                Assert.False(painel.TabMoveFoco);
                Assert.Equal(1, painel.LinhaAtual);
                Assert.Contains("Aguardando", Campo(painel, "CampoDiagnostico").Text, StringComparison.Ordinal);

                painel.Encerrar();
                painel.FocarEditor();
                ProcessarFila();
                Assert.False(painel.EditorPronto);
            });
        });
    }

    private static TextBox Campo(FrameworkElement painel, string nome) =>
        Assert.IsType<TextBox>(painel.FindName(nome));

    private static void ExibirEmJanela(UIElement conteudo, Action verificar)
    {
        var janela = new Window
        {
            Width = 600,
            Height = 400,
            ShowInTaskbar = false,
            WindowStyle = WindowStyle.None,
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

        Assert.True(thread.Join(PrazoDoTesteWpf), $"O teste WPF não terminou em {PrazoDoTesteWpf.TotalSeconds} segundos.");

        if (falha is not null)
        {
            throw new AggregateException("Falha no teste WPF STA.", falha);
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
}
