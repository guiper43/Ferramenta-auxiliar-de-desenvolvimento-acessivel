using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using AuxiliarDesenvolvimento.App.ViewModels;

namespace AuxiliarDesenvolvimento.App.Views;

public partial class PainelDeCodigo : UserControl
{
    private PedidoDeFoco? pedidoDaArvore;

    public PainelDeCodigo()
    {
        InitializeComponent();
        Margem.Acompanhar(Editor);
        ArvoreDeArquivos.ItemContainerGenerator.StatusChanged += AoGerarItensDaArvore;
        DataContextChanged += AoTrocarDeViewModel;
    }

    private void AoTrocarDeViewModel(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is CodigoViewModel anterior)
        {
            anterior.ArvoreCarregadaSemItens -= AoCarregarSemItens;
        }

        if (e.NewValue is CodigoViewModel atual)
        {
            atual.ArvoreCarregadaSemItens += AoCarregarSemItens;
        }
    }

    private void AoCarregarSemItens(object? sender, EventArgs e)
    {
        if (ReferenceEquals(Keyboard.FocusedElement, ArvoreDeArquivos))
        {
            ViewModel.RevelarNaArvore();
        }
    }

    private void AoGerarItensDaArvore(object? sender, EventArgs e)
    {
        if (ArvoreDeArquivos.ItemContainerGenerator.Status != GeneratorStatus.ContainersGenerated
            || !ReferenceEquals(Keyboard.FocusedElement, ArvoreDeArquivos))
        {
            return;
        }

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (ReferenceEquals(Keyboard.FocusedElement, ArvoreDeArquivos) && ViewModel.RevelarNaArvore() is { } alvo)
            {
                FocarNo(alvo);
            }
        });
    }

    private CodigoViewModel ViewModel => (CodigoViewModel)DataContext;

    public void FocarEditor() => Dispatcher.BeginInvoke(DispatcherPriority.Input, () => Editor.Focus());

    public async Task FocarArvoreAsync()
    {
        pedidoDaArvore?.Encerrar();
        pedidoDaArvore = null;
        if (!ArvoreDeArquivos.IsKeyboardFocusWithin)
        {
            var pedido = new PedidoDeFoco();
            pedidoDaArvore = pedido;
            var carregada = await ViewModel.CarregarArvoreAsync(() => !ArvoreDeArquivos.IsKeyboardFocusWithin);
            var vigente = pedido.Vigente;
            pedido.Encerrar();
            if (!carregada || !vigente || !IsVisible)
            {
                return;
            }
        }

        if (ViewModel.RevelarNaArvore() is { } alvo)
        {
            FocarNo(alvo);
        }
    }

    private void FocarNo(NoDaArvoreViewModel alvo)
    {
        ItemsControl pai = ArvoreDeArquivos;
        TreeViewItem? item = null;
        foreach (var no in alvo.Ancestrais().Reverse().Append(alvo))
        {
            pai.UpdateLayout();
            item = pai.ItemContainerGenerator.ContainerFromItem(no) as TreeViewItem;
            if (item is null)
            {
                ArvoreDeArquivos.Focus();
                return;
            }

            pai = item;
        }

        item?.BringIntoView();
        item?.Focus();
    }

    private void AoReceberFocoNaArvore(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, ArvoreDeArquivos) && ViewModel.RevelarNaArvore() is { } alvo)
        {
            FocarNo(alvo);
        }
    }

    private void AoPressionarTeclaNoPainel(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F4 && Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (!e.IsRepeat)
            {
                ViewModel.FecharArquivo();
            }

            e.Handled = true;
        }
    }

    private void AoPressionarTeclaNaArvore(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.None)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Escape:
                FocarEditor();
                break;
            case Key.Enter:
                if (!e.IsRepeat && ArvoreDeArquivos.SelectedItem is NoDaArvoreViewModel no)
                {
                    AbrirDaArvore(no);
                }

                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void AoClicarDuasVezesNaArvore(object sender, MouseButtonEventArgs e)
    {
        if (!e.Handled && sender is TreeViewItem { DataContext: NoDaArvoreViewModel { EhPasta: false } no })
        {
            e.Handled = true;
            AbrirDaArvore(no);
        }
    }

    private void AbrirDaArvore(NoDaArvoreViewModel no)
    {
        if (no.EhPasta)
        {
            no.EstaExpandida = !no.EstaExpandida;
            return;
        }

        _ = AbrirArquivoDaArvoreAsync(no);
    }

    private async Task AbrirArquivoDaArvoreAsync(NoDaArvoreViewModel no)
    {
        var pedido = new PedidoDeFoco();
        try
        {
            await ViewModel.AbrirDaArvoreAsync(no, () => pedido.Vigente);
        }
        finally
        {
            _ = Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, pedido.Encerrar);
        }
    }

    public void Posicionar(PosicaoNoCodigo posicao)
    {
        if (!posicao.AindaValida())
        {
            return;
        }

        Editor.CaretIndex = Math.Clamp(posicao.Indice, 0, Editor.Text.Length);
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (posicao.DeveMoverFoco())
            {
                Editor.Focus();
            }
        });
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            var linha = Editor.GetLineIndexFromCharacterIndex(Editor.CaretIndex);
            if (linha >= 0)
            {
                Editor.ScrollToLine(linha);
            }
        });
    }

    public void IrParaLinha()
    {
        if (!ViewModel.IrParaLinha(Editor.CaretIndex))
        {
            FocarEditor();
        }
    }

    private void AoPressionarTecla(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F9 && Keyboard.Modifiers == ModifierKeys.None)
        {
            _ = ViewModel.AlternarBreakpointAsync(Editor.CaretIndex);
        }
        else if (e.Key == Key.L && Keyboard.Modifiers == ModifierKeys.Control)
        {
            ViewModel.AnunciarLocalizacao(Editor.CaretIndex);
        }
        else
        {
            return;
        }

        e.Handled = true;
    }
}
