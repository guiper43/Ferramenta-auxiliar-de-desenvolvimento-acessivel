using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using AuxiliarDesenvolvimento.App.ViewModels;

namespace AuxiliarDesenvolvimento.App.Views;

public partial class PainelDeCodigo : UserControl
{
    public PainelDeCodigo()
    {
        InitializeComponent();
        Margem.Acompanhar(Editor);
    }

    private CodigoViewModel ViewModel => (CodigoViewModel)DataContext;

    public void FocarEditor() => Dispatcher.BeginInvoke(DispatcherPriority.Input, () => Editor.Focus());

    public void Posicionar(PosicaoNoCodigo posicao)
    {
        if (!posicao.AindaValida())
        {
            return;
        }

        Editor.CaretIndex = Math.Clamp(posicao.Indice, 0, Editor.Text.Length);
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (posicao.AindaValida())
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
