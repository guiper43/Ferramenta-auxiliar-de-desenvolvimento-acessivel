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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DesfazerVariavelPreservaRascunhoEPermiteTentarDepois(bool semNome)
    {
        ExecutarEmSta(() =>
        {
            var dialogo = new AuxiliarDesenvolvimento.App.Views.DialogoDeVariaveisDeAmbiente("teste",
                [new("A", "primeiro"), new("B", "segundo")]);
            var lista = (ListBox)dialogo.FindName("Lista");
            lista.SelectedIndex = 0;
            var tipo = dialogo.GetType();
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            tipo.GetMethod("AoRemover", flags)!.Invoke(dialogo, [dialogo, new RoutedEventArgs()]);
            lista.SelectedIndex = 0;
            Campo(dialogo, "CampoValor").Text = "rascunho";
            if (semNome)
            {
                Campo(dialogo, "CampoNome").Clear();
            }

            tipo.GetMethod("DesfazerRemocao", flags)!.Invoke(dialogo, null);

            Assert.Single(lista.Items.Cast<object>());
            Assert.Equal("rascunho", Campo(dialogo, "CampoValor").Text);
            Campo(dialogo, "CampoNome").Clear();
            Campo(dialogo, "CampoValor").Clear();
            tipo.GetMethod("DesfazerRemocao", flags)!.Invoke(dialogo, null);
            Assert.Equal(2, lista.Items.Count);
            Assert.Equal("A", Campo(dialogo, "CampoNome").Text);
            Assert.Equal("primeiro", Campo(dialogo, "CampoValor").Text);
            dialogo.Close();
        });
    }

    [Fact]
    public void EstruturaDescartaFiltroAntigoEExibeHierarquiaNaAutomacao()
    {
        ExecutarEmSta(() =>
        {
            var primeira = new TaskCompletionSource<MensagemDoEditor?>();
            var segunda = new TaskCompletionSource<MensagemDoEditor?>();
            var iniciouPrimeira = new TaskCompletionSource();
            var iniciouSegunda = new TaskCompletionSource();
            var chamadas = 0;
            var dialogo = new AuxiliarDesenvolvimento.App.Views.DialogoDeEstruturaJava((_, _) =>
            {
                if (++chamadas == 1)
                {
                    iniciouPrimeira.SetResult();
                    return primeira.Task;
                }
                iniciouSegunda.SetResult();
                return segunda.Task;
            }) { Opacity = 0 };
            Exception? falha = null;
            dialogo.Loaded += async (_, _) =>
            {
                try
                {
                    await iniciouPrimeira.Task.WaitAsync(TimeSpan.FromSeconds(5));
                    Campo(dialogo, "CampoFiltro").Text = "novo";
                    await iniciouSegunda.Task.WaitAsync(TimeSpan.FromSeconds(5));
                    var alvo = new DeclaracaoJava(2, "novo(int x)", "Método", "A > B", 8, 10);
                    segunda.SetResult(new MensagemDoEditor("estruturaJava", Situacao: "pronta", Itens: [alvo], Total: 1, IdAtual: 2));
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    primeira.SetResult(new MensagemDoEditor("estruturaJava", Situacao: "pronta", Itens: [], Total: 0));
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    var lista = Assert.IsType<ListBox>(dialogo.FindName("Lista"));
                    Assert.Same(alvo, lista.SelectedItem);
                    lista.UpdateLayout();
                    var item = Assert.IsType<ListBoxItem>(lista.ItemContainerGenerator.ContainerFromItem(alvo));
                    Assert.Equal("Método novo(int x), linha 8, em A > B", System.Windows.Automation.AutomationProperties.GetName(item));
                    Assert.Null(dialogo.Escolhida);
                }
                catch (Exception ex)
                {
                    falha = ex;
                }
                finally
                {
                    dialogo.Close();
                }
            };
            dialogo.ShowDialog();
            if (falha is not null)
            {
                throw falha;
            }
        });
    }

    [Fact]
    public void EstruturaPedeEsperaNoEnterPendenteEIgnoraResultadoTardioAposFechar()
    {
        ExecutarEmSta(() =>
        {
            var pendente = new TaskCompletionSource<MensagemDoEditor?>();
            var iniciou = new TaskCompletionSource();
            var dialogo = new AuxiliarDesenvolvimento.App.Views.DialogoDeEstruturaJava((_, _) =>
            {
                iniciou.TrySetResult();
                return pendente.Task;
            }) { Opacity = 0 };
            Exception? falha = null;
            dialogo.Loaded += async (_, _) =>
            {
                try
                {
                    var campo = Campo(dialogo, "CampoFiltro");
                    Assert.Same(campo, System.Windows.Input.FocusManager.GetFocusedElement(dialogo));
                    var estado = Assert.IsType<TextBlock>(dialogo.FindName("Estado"));
                    Assert.Equal("Analisando estrutura Java…", estado.Text);
                    Assert.True(PressionarEnter(campo));
                    Assert.Equal(AuxiliarDesenvolvimento.App.Views.DialogoDeEstruturaJava.MensagemDePesquisaPendente, estado.Text);
                    await iniciou.Task.WaitAsync(TimeSpan.FromSeconds(5));
                    Assert.True(PressionarEnter(campo));
                    Assert.Null(dialogo.Escolhida);
                    Assert.True(dialogo.IsVisible);
                }
                catch (Exception ex)
                {
                    falha = ex;
                }
                finally
                {
                    dialogo.Close();
                }
            };
            dialogo.ShowDialog();
            pendente.SetResult(new MensagemDoEditor("estruturaJava", Situacao: "pronta",
                Itens: [new DeclaracaoJava(1, "A", "Classe", "", 1, 7)], Total: 1, IdAtual: 1));
            ProcessarFila();
            if (falha is not null)
            {
                throw falha;
            }
            Assert.Null(Assert.IsType<ListBox>(dialogo.FindName("Lista")).ItemsSource);
            Assert.Null(dialogo.Resultado);
            Assert.Null(dialogo.Escolhida);
        });
    }

    [Fact]
    public void EstruturaInformaRecorteSemFiltroEOrientaNovaTentativaQuandoIndisponivel()
    {
        ExecutarEmSta(() =>
        {
            var atual = new DeclaracaoJava(300, "executar()", "Método", "A", 900, 10);
            var dialogo = new AuxiliarDesenvolvimento.App.Views.DialogoDeEstruturaJava((filtro, _) =>
                Task.FromResult<MensagemDoEditor?>(filtro == string.Empty
                    ? new MensagemDoEditor("estruturaJava", Situacao: "pronta", Itens: [atual], Total: 500, IdAtual: 300)
                    : filtro == "m"
                        ? new MensagemDoEditor("estruturaJava", Situacao: "pronta", Itens: [atual], Total: 400)
                        : new MensagemDoEditor("estruturaJava", Situacao: "indisponivel", Itens: [], Total: 0))) { Opacity = 0 };
            Exception? falha = null;
            dialogo.Loaded += async (_, _) =>
            {
                try
                {
                    var estado = Assert.IsType<TextBlock>(dialogo.FindName("Estado"));
                    var campo = Campo(dialogo, "CampoFiltro");
                    await AguardarEstado(estado, "Mostrando");
                    Assert.Equal("Mostrando 1 de 500 declarações, incluindo a declaração atual quando reconhecida. Digite parte do nome para pesquisar no índice completo.", estado.Text);
                    Assert.Same(atual, Assert.IsType<ListBox>(dialogo.FindName("Lista")).SelectedItem);
                    Assert.Equal(estado.Text, System.Windows.Automation.AutomationProperties.GetHelpText((ListBox)dialogo.FindName("Lista")));
                    Assert.False(PressionarEnter(campo));
                    campo.Text = "m";
                    await AguardarEstado(estado, "encontradas");
                    Assert.DoesNotContain("declaração atual", estado.Text, StringComparison.Ordinal);
                    Assert.DoesNotContain("primeiras", estado.Text, StringComparison.Ordinal);
                    campo.Text = "falha";
                    await AguardarEstado(estado, "Não foi possível");
                    Assert.Equal(AuxiliarDesenvolvimento.App.Views.DialogoDeEstruturaJava.MensagemDeEstruturaIndisponivel, estado.Text);
                    Assert.Contains("Altere a pesquisa para tentar de novo", estado.Text, StringComparison.Ordinal);
                    Assert.Null(dialogo.Escolhida);
                }
                catch (Exception ex)
                {
                    falha = ex;
                }
                finally
                {
                    dialogo.Close();
                }
            };
            dialogo.ShowDialog();
            if (falha is not null)
            {
                throw falha;
            }
        });
    }

    [Fact]
    public void ConsultaDeEstruturaCanceladaOuSubstituidaPorOutroDocumentoRetornaNulo()
    {
        ExecutarEmSta(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var painel = new PainelMonacoWebView2();
            Assert.Null(Aguardar(painel.ConsultarEstruturaAsync("A", CancellationToken.None)));

            var tipo = typeof(PainelMonacoWebView2);
            const System.Reflection.BindingFlags acesso = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            painel.CarregarArquivo("arquivo", "class A {}", "java", false, "A.java");
            tipo.GetField("editorPronto", acesso)!.SetValue(painel, true);
            var pendentes = (System.Collections.IDictionary)tipo.GetField("pedidosDeEstrutura", acesso)!.GetValue(painel)!;

            using var cancelamento = new CancellationTokenSource();
            var cancelada = painel.ConsultarEstruturaAsync("A", cancelamento.Token);
            Assert.False(cancelada.IsCompleted);
            Assert.Single(pendentes);
            cancelamento.Cancel();
            Assert.Null(Aguardar(cancelada));
            Assert.Empty(pendentes);

            var substituida = painel.ConsultarEstruturaAsync("A", CancellationToken.None);
            ProcessarFila();
            Assert.False(substituida.IsCompleted);
            painel.CarregarArquivo("outro", "class B {}", "java", false, "B.java");
            Assert.Null(Aguardar(substituida));
            Assert.Empty(pendentes);
        });
    }

    [Fact]
    public void EstruturaConfirmadaDevolveFocoSeODestinoFicouIndisponivelSemMudarAltSetas()
    {
        ExecutarEmSta(() =>
        {
            var painel = new PainelMonacoWebView2();
            var tipo = typeof(PainelMonacoWebView2);
            const System.Reflection.BindingFlags acesso = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var pendente = tipo.GetField("navegacaoComFocoPendente", acesso)!;
            var pedidoDeFoco = tipo.GetField("pedidoDeFoco", acesso)!;
            var registrar = tipo.GetMethod("RegistrarResultadoDeNavegacao", acesso)!;
            var indisponivel = new MensagemDoEditor("navegacaoDeclaracao", IdDocumento: "arquivo",
                Versao: 1, Revisao: 1, Pedido: 1, Situacao: "indisponivel", OrigemAtalho: false);
            int Focos() => (int)pedidoDeFoco.GetValue(painel)!;
            painel.CarregarArquivo("arquivo", "class A {}", "java", false, "A.java");
            VinculoDeCarga? retorno = painel.CargaVigente;

            pendente.SetValue(painel, (1, "arquivo", true, (VinculoDeCarga?)null));
            registrar.Invoke(painel, [indisponivel]);
            Assert.Equal(0, Focos());

            pendente.SetValue(painel, (2, "arquivo", true, retorno));
            registrar.Invoke(painel, [indisponivel with { Pedido = 1 }]);
            Assert.Equal(0, Focos());
            registrar.Invoke(painel, [indisponivel with { Pedido = 2, Situacao = "analisando" }]);
            Assert.Equal(0, Focos());
            registrar.Invoke(painel, [indisponivel with { Pedido = 2 }]);
            Assert.Equal(1, Focos());
            Assert.Null(pendente.GetValue(painel));

            pendente.SetValue(painel, (3, "arquivo", true, retorno));
            painel.CancelarFocoPendente();
            var focosAposCancelar = Focos();
            registrar.Invoke(painel, [indisponivel with { Pedido = 3 }]);
            Assert.Equal(focosAposCancelar, Focos());

            pendente.SetValue(painel, (4, "anterior", true, retorno));
            registrar.Invoke(painel, [indisponivel with { Pedido = 4 }]);
            Assert.Equal(focosAposCancelar, Focos());
        });
    }

    [Theory]
    [InlineData("troca")]
    [InlineData("recarga")]
    [InlineData("fechamento")]
    [InlineData("valido")]
    public void RetornoDaEstruturaSoFocaACargaCapturadaMesmoComFocoDiferido(string cenario)
    {
        ExecutarEmSta(() =>
        {
            var tipo = typeof(PainelMonacoWebView2);
            const System.Reflection.BindingFlags acesso = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var focoPendente = tipo.GetField("focoPendente", acesso)!;
            var pendente = tipo.GetField("navegacaoComFocoPendente", acesso)!;
            var registrar = tipo.GetMethod("RegistrarResultadoDeNavegacao", acesso)!;
            var encontrada = new MensagemDoEditor("navegacaoDeclaracao", IdDocumento: "arquivo", Versao: 1, Revisao: 1, Pedido: 1,
                Situacao: "encontrada", TipoDeclaracao: "Método", NomeDeclaracao: "executar()", Linha: 3, OrigemAtalho: false);
            void AlterarCarga(PainelMonacoWebView2 painel)
            {
                switch (cenario)
                {
                    case "troca":
                        painel.CarregarArquivo("outro", "class B {}", "java", false, "B.java");
                        break;
                    case "recarga":
                        painel.CarregarArquivo("arquivo", "class A { }", "java", false, "A.java");
                        break;
                    case "fechamento":
                        painel.CarregarArquivo("sem-arquivo", "Nenhum arquivo", "plaintext", true, "Código");
                        break;
                }
            }
            var esperaFoco = cenario == "valido";

            var escape = new PainelMonacoWebView2();
            escape.CarregarArquivo("arquivo", "class A {}", "java", false, "A.java");
            var vinculoDoEscape = escape.CargaVigente;
            escape.FocarEditor(vinculoDoEscape);
            AlterarCarga(escape);
            ProcessarFila();
            Assert.Equal(esperaFoco, (bool)focoPendente.GetValue(escape)!);

            var confirmacao = new PainelMonacoWebView2();
            confirmacao.CarregarArquivo("arquivo", "class A {}", "java", false, "A.java");
            VinculoDeCarga? vinculoDaConfirmacao = confirmacao.CargaVigente;
            pendente.SetValue(confirmacao, (1, "arquivo", true, vinculoDaConfirmacao));
            registrar.Invoke(confirmacao, [encontrada]);
            AlterarCarga(confirmacao);
            ProcessarFila();
            Assert.Equal(esperaFoco, (bool)focoPendente.GetValue(confirmacao)!);

            var tardia = new PainelMonacoWebView2();
            tardia.CarregarArquivo("arquivo", "class A {}", "java", false, "A.java");
            var vinculoTardio = tardia.CargaVigente;
            AlterarCarga(tardia);
            tardia.FocarEditor(vinculoTardio);
            tardia.IrParaDeclaracao(new MensagemDoEditor("estruturaJava", IdDocumento: "arquivo", Pedido: 1),
                new DeclaracaoJava(1, "A", "Classe", "", 1, 7), vinculoTardio);
            ProcessarFila();
            Assert.Equal(esperaFoco, (bool)focoPendente.GetValue(tardia)!);
            Assert.Equal(esperaFoco, pendente.GetValue(tardia) is not null);

            var aguardando = new PainelMonacoWebView2();
            aguardando.CarregarArquivo("arquivo", "class A {}", "java", false, "A.java");
            aguardando.FocarEditor(aguardando.CargaVigente);
            ProcessarFila();
            Assert.True((bool)focoPendente.GetValue(aguardando)!);
            var pedidoDeFoco = tipo.GetField("pedidoDeFoco", acesso)!;
            var pedidosAntes = (int)pedidoDeFoco.GetValue(aguardando)!;
            AlterarCarga(aguardando);
            tipo.GetMethod("MostrarIndisponivel", acesso)!.Invoke(aguardando, ["WebView2 indisponível."]);
            Assert.Equal(esperaFoco ? pedidosAntes + 1 : pedidosAntes, (int)pedidoDeFoco.GetValue(aguardando)!);
        });
    }

    [Fact]
    public void RetornoDaEstruturaObsoletoNaoCancelaFocoLegitimoDaAbertura()
    {
        ExecutarEmSta(() =>
        {
            var tipo = typeof(PainelMonacoWebView2);
            const System.Reflection.BindingFlags acesso = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var focoPendente = tipo.GetField("focoPendente", acesso)!;
            var painel = new PainelMonacoWebView2();
            painel.CarregarArquivo("arquivo", "class A {}", "java", false, "A.java");
            var vinculoAntigo = painel.CargaVigente;

            painel.FocarEditor();
            painel.CarregarArquivo("outro", "class B {}", "java", false, "B.java");
            painel.FocarEditor(vinculoAntigo);
            ProcessarFila();

            Assert.True((bool)focoPendente.GetValue(painel)!);
            Assert.Null(tipo.GetField("vinculoDoFocoPendente", acesso)!.GetValue(painel));
        });
    }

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
            campo.SetValue(painel, (1, "arquivo", false, (VinculoDeCarga?)null));
            var resultado = new MensagemDoEditor("navegacaoDeclaracao", IdDocumento: "arquivo",
                Versao: 1, Revisao: 1, Pedido: 1, Situacao: "semProxima", OrigemAtalho: true);

            registrar.Invoke(painel, [resultado]);
            Assert.NotNull(campo.GetValue(painel));
            Assert.Single(recebidos);

            registrar.Invoke(painel, [resultado with { OrigemAtalho = false }]);
            Assert.Null(campo.GetValue(painel));
            Assert.Equal(2, recebidos.Count);

            campo.SetValue(painel, (2, "arquivo", false, (VinculoDeCarga?)null));
            painel.CancelarFocoPendente();
            registrar.Invoke(painel, [resultado with { Pedido = 2, OrigemAtalho = false }]);
            Assert.Equal(2, recebidos.Count);

            campo.SetValue(painel, (3, "arquivo", false, (VinculoDeCarga?)null));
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

    private static bool PressionarEnter(UIElement alvo)
    {
        var tecla = new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
            PresentationSource.FromVisual(alvo)!, 0, System.Windows.Input.Key.Enter)
        {
            RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent
        };
        alvo.RaiseEvent(tecla);
        return tecla.Handled;
    }

    private static async Task AguardarEstado(TextBlock estado, string trecho)
    {
        var limite = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (!estado.Text.Contains(trecho, StringComparison.Ordinal))
        {
            Assert.True(DateTime.UtcNow < limite, $"Estado não chegou a '{trecho}': {estado.Text}");
            await Task.Delay(20);
        }
    }

    private static T Aguardar<T>(Task<T> tarefa)
    {
        var limite = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (!tarefa.IsCompleted)
        {
            Assert.True(DateTime.UtcNow < limite, "A tarefa não terminou a tempo.");
            ProcessarFila();
            Thread.Sleep(10);
        }
        return tarefa.Result;
    }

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
