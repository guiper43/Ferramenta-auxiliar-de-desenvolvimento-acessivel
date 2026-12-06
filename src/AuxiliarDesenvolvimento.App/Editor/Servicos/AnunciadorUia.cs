using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Threading;

namespace AuxiliarDesenvolvimento.App.Editor.Servicos;

public interface IAnunciador
{
    void Anunciar(string mensagem);
}

public sealed class AnunciadorUia : IAnunciador
{
    public void Anunciar(string mensagem)
    {
        var aplicacao = Application.Current;
        if (aplicacao is null)
        {
            return;
        }

        aplicacao.Dispatcher.BeginInvoke(
            DispatcherPriority.ApplicationIdle,
            () => DispararNotificacao(aplicacao, mensagem));
    }

    private static void DispararNotificacao(Application aplicacao, string mensagem)
    {
        var origem = aplicacao.Windows.OfType<Window>().FirstOrDefault(janela => janela.IsActive)
            ?? aplicacao.MainWindow;
        if (origem is null)
        {
            return;
        }

        var peer = UIElementAutomationPeer.FromElement(origem)
            ?? UIElementAutomationPeer.CreatePeerForElement(origem);
        peer?.RaiseNotificationEvent(
            AutomationNotificationKind.ActionCompleted,
            AutomationNotificationProcessing.ImportantMostRecent,
            mensagem,
            "prototipo-editor-status");
    }
}
