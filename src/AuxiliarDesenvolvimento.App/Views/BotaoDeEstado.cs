using System.Windows.Controls.Primitives;

namespace AuxiliarDesenvolvimento.App.Views;

public sealed class BotaoDeEstado : ToggleButton
{
    private bool clicando;

    protected override void OnClick()
    {
        clicando = true;
        try
        {
            base.OnClick();
        }
        finally
        {
            clicando = false;
        }
    }

    protected override void OnToggle()
    {
        if (!clicando)
        {
            OnClick();
        }
    }
}
