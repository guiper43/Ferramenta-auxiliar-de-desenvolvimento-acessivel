using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;
using AuxiliarDesenvolvimento.App.ViewModels;

namespace AuxiliarDesenvolvimento.App;

public partial class MainWindow
{
    private ListBox? listaDoGitComFoco;

    private ListBox[] ListasDoGit => [ListaDeNaoPreparadas, ListaDePreparadas, ListaDoHistorico, ListaDeArquivosDoCommit, ListaDeBranches, ListaDeStashes];

    private Func<bool> IniciarPedidoDeDiferencas()
    {
        var focoNoPedido = OrigemDoFoco();
        return () => IsActive && EstaNaTela(TelaGit) && TelaGit.IsKeyboardFocusWithin && ReferenceEquals(OrigemDoFoco(), focoNoPedido);
    }

    private object? OrigemDoFoco()
    {
        var foco = Keyboard.FocusedElement;
        return foco is DependencyObject elemento && ListasDoGit.FirstOrDefault(lista => PertenceAListaDoGit(lista, elemento)) is { } lista
            ? lista
            : foco;
    }

    private void ConectarTelaDeGit(GitViewModel git)
    {
        git.ListasAtualizadas += (_, _) => RestaurarFocoNaListaDoGit();
        git.IniciarPedidoDeDiferencas = IniciarPedidoDeDiferencas;
        git.IniciarPedidoDeResetSoft = IniciarPedidoDeDiferencas;
        git.FocoNaMensagemSolicitado += (_, _) => AbrirSecaoDoGit(SecaoDoGit.Preparadas, CampoMensagemDoCommit);
        git.SecaoSolicitada += (_, secao) => AbrirSecaoDoGit(secao);
        git.AberturaDeArquivoSolicitada += (_, caminho) => _ = ViewModel.Codigo.Editor.AbrirAsync(caminho);
        foreach (var botao in (Button[])[AcoesDasAlteracoes, AcoesDasPreparadas])
        {
            botao.ContextMenu?.AddHandler(KeyDownEvent, new KeyEventHandler(AoPressionarTeclaNasAcoesDoGit), handledEventsToo: true);
        }

        foreach (var lista in ListasDoGit)
        {
            lista.GotKeyboardFocus += (_, e) => AoReceberFocoNaListaDoGit(lista, e);
            lista.LostKeyboardFocus += (_, e) => AoPerderFocoNaListaDoGit(e);
        }

        Activated += (_, _) =>
        {
            if (ViewModel.TemRepositorioAberto && EstaNaTela(TelaGit))
            {
                _ = git.AtualizarAsync(anunciar: false);
            }
        };
    }

    private void AbrirTelaDeGit()
    {
        AbrirSecaoDoGit(SecaoDoGit.Alteracoes, anunciar: true);
    }

    private static SecaoDoGit? SecaoDoAtalho(Key tecla) => tecla switch
    {
        Key.D1 or Key.NumPad1 => SecaoDoGit.Alteracoes,
        Key.D2 or Key.NumPad2 => SecaoDoGit.Preparadas,
        Key.D3 or Key.NumPad3 => SecaoDoGit.Historico,
        Key.D4 or Key.NumPad4 => SecaoDoGit.Funcoes,
        _ => null,
    };

    private ListBox ListaPrincipal(SecaoDoGit secao) => secao switch
    {
        SecaoDoGit.Preparadas => ListaDePreparadas,
        SecaoDoGit.Historico => ListaDoHistorico,
        SecaoDoGit.Funcoes => ListaDeBranches,
        _ => ListaDeNaoPreparadas,
    };

    private void AbrirSecaoDoGit(SecaoDoGit secao, Control? foco = null, bool anunciar = false)
    {
        var mudouDeTela = !EstaNaTela(TelaGit);
        MostrarTela(TelaGit);
        if (ViewModel.Git.Secao != secao || mudouDeTela || anunciar)
        {
            ViewModel.Git.MostrarSecao(secao, anunciar);
        }

        var lista = ListaPrincipal(secao);
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (!ViewModel.TemRepositorioAberto || !EstaNaTela(TelaGit) || ViewModel.Git.Secao != secao)
            {
                return;
            }

            if (foco is { IsEnabled: true, IsVisible: true })
            {
                foco.Focus();
                return;
            }

            if (!FocarItemSelecionado(lista))
            {
                lista.Focus();
            }
        });
    }

    private void AoAbrirAcoesDoGit(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { ContextMenu: { } menu } botao)
        {
            return;
        }

        botao.Focus();
        menu.PlacementTarget = botao;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (menu.IsOpen && IsActive && botao.IsVisible)
            {
                menu.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
            }
        });
    }

    private void AoEscolherAcaoDoGit(object sender, RoutedEventArgs e)
    {
        if (sender is ContextMenu { PlacementTarget: Button botao } menu)
        {
            menu.IsOpen = false;
            if (IsActive && botao.IsVisible && botao.IsEnabled)
            {
                botao.Focus();
            }
        }
    }

    private void AoPressionarTeclaNasAcoesDoGit(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None && sender is ContextMenu { IsOpen: true } menu)
        {
            e.Handled = true;
            menu.IsOpen = false;
        }
    }

    private void AoFecharAcoesDoGit(object sender, RoutedEventArgs e)
    {
        if (sender is ContextMenu { PlacementTarget: Button botao } menu
            && IsActive && botao.IsVisible && botao.IsEnabled
            && (Keyboard.FocusedElement is null || ReferenceEquals(Keyboard.FocusedElement, menu)
                || (Keyboard.FocusedElement is DependencyObject foco && menu.IsAncestorOf(foco))))
        {
            botao.Focus();
        }
    }

    private void AoPressionarTeclaNaMensagem(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || (Keyboard.Modifiers & ModifierKeys.Control) == 0 || (Keyboard.Modifiers & ModifierKeys.Alt) != 0)
        {
            return;
        }

        e.Handled = true;
        if (e.IsRepeat)
        {
            return;
        }

        var comando = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? ViewModel.Git.FazerCommitEEnviarCommand : ViewModel.Git.FazerCommitCommand;
        comando.Execute(null);
    }

    private void AoPressionarTeclaNaListaDoGit(object sender, KeyEventArgs e)
    {
        if (sender is not ListBox { SelectedItem: AlteracaoItemViewModel item } || e.OriginalSource is not ListBoxItem)
        {
            return;
        }

        var git = ViewModel.Git;
        ICommand? comando = (e.Key, Keyboard.Modifiers) switch
        {
            (Key.Enter, ModifierKeys.None) => git.VerDiferencasCommand,
            (Key.Enter, ModifierKeys.Shift) => git.AbrirArquivoCommand,
            (Key.Space, ModifierKeys.None) => git.AlternarPreparacaoCommand,
            (Key.Delete, ModifierKeys.None) => git.DescartarCommand,
            _ => null,
        };
        ExecutarDaLista(e, comando, item);
    }

    private void AoPressionarTeclaNoHistorico(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || Keyboard.Modifiers != ModifierKeys.None || e.OriginalSource is not ListBoxItem || ListaDoHistorico.SelectedItem is null)
        {
            return;
        }

        e.Handled = true;
        if (!FocarItemSelecionado(ListaDeArquivosDoCommit))
        {
            ListaDeArquivosDoCommit.Focus();
        }
    }

    private void AoPressionarTeclaNosArquivosDoCommit(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            if (!FocarItemSelecionado(ListaDoHistorico))
            {
                ListaDoHistorico.Focus();
            }

            return;
        }

        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None && e.OriginalSource is ListBoxItem
            && ListaDeArquivosDoCommit.SelectedItem is AlteracaoItemViewModel arquivo)
        {
            ExecutarDaLista(e, ViewModel.Git.VerDiferencaNoCommitCommand, arquivo);
        }
    }

    private void AoPressionarTeclaNasBranches(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None && e.OriginalSource is ListBoxItem
            && ListaDeBranches.SelectedItem is BranchDoGit branch)
        {
            ExecutarDaLista(e, ViewModel.Git.TrocarDeBranchCommand, branch);
        }
    }

    private static void ExecutarDaLista(KeyEventArgs e, ICommand? comando, object parametro)
    {
        if (comando is null)
        {
            return;
        }

        e.Handled = true;
        if (!e.IsRepeat)
        {
            comando.Execute(parametro);
        }
    }

    private void AoReceberFocoNaListaDoGit(ListBox lista, KeyboardFocusChangedEventArgs e)
    {
        if (!ReferenceEquals(listaDoGitComFoco, lista))
        {
            ViewModel.Git.InvalidarDiferencasPendentes();
        }

        listaDoGitComFoco = lista;
        if (ReferenceEquals(e.OriginalSource, lista))
        {
            FocarItemSelecionado(lista);
        }
    }

    private void AoPerderFocoNaListaDoGit(KeyboardFocusChangedEventArgs e)
    {
        if (e.NewFocus is DependencyObject novo && !ListasDoGit.Any(lista => PertenceAListaDoGit(lista, novo)))
        {
            listaDoGitComFoco = null;
            ViewModel.Git.InvalidarDiferencasPendentes();
        }
    }

    private static bool PertenceAListaDoGit(ListBox lista, DependencyObject elemento) =>
        ReferenceEquals(elemento, lista)
        || lista.IsAncestorOf(elemento)
        || (lista.ContextMenu is { } menu && (ReferenceEquals(elemento, menu) || menu.IsAncestorOf(elemento)));

    private void RestaurarFocoNaListaDoGit()
    {
        if (listaDoGitComFoco is not { } lista)
        {
            return;
        }

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (!ViewModel.TemRepositorioAberto || !EstaNaTela(TelaGit) || !ReferenceEquals(listaDoGitComFoco, lista) || !IsActive || !lista.IsVisible)
            {
                return;
            }

            if (Keyboard.FocusedElement is ListBoxItem item && lista.IsAncestorOf(item))
            {
                return;
            }

            if (!FocarItemSelecionado(lista))
            {
                lista.Focus();
            }
        });
    }

    private bool FocarItemSelecionado(ListBox lista)
    {
        if (lista.SelectedItem is null && lista.Items.Count > 0 && !ReferenceEquals(lista, ListaDeStashes))
        {
            lista.SelectedIndex = 0;
        }

        if (lista.SelectedItem is not { } selecionado)
        {
            return false;
        }

        lista.ScrollIntoView(selecionado);
        lista.UpdateLayout();
        return lista.ItemContainerGenerator.ContainerFromItem(selecionado) is ListBoxItem container && container.Focus();
    }
}
