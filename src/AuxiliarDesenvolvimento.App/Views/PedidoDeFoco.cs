using System.Windows;
using System.Windows.Input;

namespace AuxiliarDesenvolvimento.App.Views;

public sealed class PedidoDeFoco
{
    private readonly IInputElement? origem = Keyboard.FocusedElement;
    private bool vigente = true;

    public PedidoDeFoco()
    {
        if (origem is not null)
        {
            origem.LostKeyboardFocus += AoPerderOFoco;
        }
    }

    public bool Vigente => vigente && ReferenceEquals(Keyboard.FocusedElement, origem);

    public void Encerrar()
    {
        if (!vigente)
        {
            return;
        }

        vigente = false;
        if (origem is not null)
        {
            origem.LostKeyboardFocus -= AoPerderOFoco;
        }
    }

    private void AoPerderOFoco(object sender, KeyboardFocusChangedEventArgs e) => Encerrar();
}
