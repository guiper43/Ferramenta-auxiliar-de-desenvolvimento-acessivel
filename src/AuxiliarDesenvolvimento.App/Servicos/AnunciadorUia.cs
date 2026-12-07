using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Threading;

namespace AuxiliarDesenvolvimento.App.Servicos;

public interface IAnunciador
{
    void Anunciar(string mensagem);
}

public interface IDestinoDeAnuncio
{
    bool TentarAnunciar(string mensagem);
}

public sealed class AnunciadorUia : IAnunciador
{
    private IDestinoDeAnuncio? destinoComFoco;

    public void DefinirDestinoComFoco(IDestinoDeAnuncio destino) => destinoComFoco = destino;

    public void Anunciar(string mensagem)
    {
        var aplicacao = Application.Current;
        aplicacao.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => DispararNotificacao(aplicacao, mensagem));
    }

    private void DispararNotificacao(Application aplicacao, string mensagem)
    {
        if (destinoComFoco?.TentarAnunciar(mensagem) == true)
        {
            return;
        }

        var origem = aplicacao.Windows.OfType<Window>().FirstOrDefault(janela => janela.IsActive) ?? aplicacao.MainWindow;
        if (origem is null)
        {
            return;
        }

        var peer = UIElementAutomationPeer.FromElement(origem) ?? UIElementAutomationPeer.CreatePeerForElement(origem);
        peer?.RaiseNotificationEvent(
            AutomationNotificationKind.ActionCompleted,
            AutomationNotificationProcessing.ImportantMostRecent,
            mensagem,
            "auxiliar-status");
    }
}
