using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Visualizador;

public sealed class Anunciador(UIElement origem, TextBox campoUltimoStatus)
{
    public void Anunciar(string mensagem)
    {
        campoUltimoStatus.Text = mensagem;
        var peer = UIElementAutomationPeer.FromElement(origem) ?? UIElementAutomationPeer.CreatePeerForElement(origem);
        peer?.RaiseNotificationEvent(
            AutomationNotificationKind.ActionCompleted,
            AutomationNotificationProcessing.ImportantMostRecent,
            mensagem,
            "visualizador-status");
    }

    public void AnunciarAposEstabilizarFoco(Func<string> obterMensagem)
    {
        origem.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => Anunciar(obterMensagem()));
    }
}
