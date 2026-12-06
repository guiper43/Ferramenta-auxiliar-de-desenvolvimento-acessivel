using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

namespace AuxiliarDesenvolvimento.Editor.Tests;

public sealed class FocoECicloDeVidaWpfTests
{
    [Fact]
    public void TextBoxReferenciaPreservaModoTabBuscaSubstituicaoEDesfazerEmMemoria()
    {
        ExecutarEmSta(() =>
        {
            var editor = CriarTextBoxReferencia();
            var janela = new Window
            {
                Width = 600,
                Height = 400,
                ShowInTaskbar = false,
                WindowStyle = WindowStyle.None,
                Opacity = 0,
                Content = editor
            };

            try
            {
                janela.Show();
                ProcessarFila();

                var exemplo = ExemplosDeCodigo.ObterPorId("classe-java").GerarConteudo();
                var documento = new DocumentoEmMemoria("tb-1", "classe-java", "Classe Java", "PedidoService.java", "java", exemplo);
                editor.Text = documento.TextoAtual;
                editor.CaretIndex = 0;

                Assert.False(editor.AcceptsTab);

                editor.AcceptsTab = true;
                Assert.True(editor.AcceptsTab);

                var indiceLinha10 = AnalisadorDePosicaoTextBox.IndiceDaLinha(editor.Text, 10);
                editor.CaretIndex = indiceLinha10;
                var posicao = AnalisadorDePosicaoTextBox.CalcularPosicao(editor.Text, editor.CaretIndex);
                Assert.Equal(10, posicao.Linha);

                var busca = AnalisadorDePosicaoTextBox.Buscar(editor.Text, "PedidoService", 0, reverso: false);
                Assert.True(busca.Encontrou);
                editor.Select(busca.IndiceInicio, busca.Comprimento);
                editor.SelectedText = "PedidoServiceEditado";
                documento.AtualizarTexto(editor.Text);
                Assert.True(documento.Modificado);
                Assert.Contains("PedidoServiceEditado", editor.Text, StringComparison.Ordinal);

                Assert.True(editor.CanUndo);
                editor.Undo();
                documento.AtualizarTexto(editor.Text);
                Assert.False(documento.Modificado);
                Assert.DoesNotContain("PedidoServiceEditado", editor.Text, StringComparison.Ordinal);

                Assert.True(editor.CanRedo);
                editor.Redo();
                Assert.Contains("PedidoServiceEditado", editor.Text, StringComparison.Ordinal);
            }
            finally
            {
                janela.Close();
                ProcessarFila();
            }
        });
    }

    [Fact]
    public void TextBoxReferenciaCarregaEEditaArquivoGrandeProximoDe4MiB()
    {
        ExecutarEmSta(() =>
        {
            var editor = CriarTextBoxReferencia();
            var medicoes = new RegistroDeMedicoes();
            var grande = ExemplosDeCodigo.ObterPorId("arquivo-grande").GerarConteudo();

            var cronometroAbertura = Stopwatch.StartNew();
            editor.Text = grande;
            cronometroAbertura.Stop();
            medicoes.Adicionar("TextBox WPF", "ArquivoGrande4MiB.java", "Abertura", cronometroAbertura.Elapsed.TotalMilliseconds, grande.Length);

            var cronometroEdicao = Stopwatch.StartNew();
            editor.Select(0, 0);
            editor.SelectedText = " ";
            cronometroEdicao.Stop();
            medicoes.Adicionar("TextBox WPF", "ArquivoGrande4MiB.java", "Edição", cronometroEdicao.Elapsed.TotalMilliseconds, editor.Text.Length);

            Assert.Equal(grande.Length + 1, editor.Text.Length);
            Assert.Equal(2, medicoes.Registros.Count);
        });
    }

    private static TextBox CriarTextBoxReferencia() =>
        new()
        {
            AcceptsReturn = true,
            AcceptsTab = false,
            TextWrapping = TextWrapping.NoWrap,
            IsUndoEnabled = true
        };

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
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join(TimeSpan.FromSeconds(30));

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
