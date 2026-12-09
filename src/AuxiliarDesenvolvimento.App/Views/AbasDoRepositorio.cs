using System.Windows.Controls;
using System.Windows.Input;

namespace AuxiliarDesenvolvimento.App.Views;

public sealed class AbasDoRepositorio : TabControl
{
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key is Key.Home or Key.End && e.OriginalSource is not TabItem)
        {
            return;
        }

        base.OnKeyDown(e);
    }
}
