using Velopack;
using Velopack.Sources;

namespace AuxiliarDesenvolvimento.App.Servicos;

public sealed class AtualizacaoDoAplicativo(Notificador notificador)
{
    public const string EnderecoDasVersoes = "https://github.com/guiper43/FADDA";

    public async Task BaixarVersaoNovaAsync()
    {
        try
        {
            var gerenciador = new UpdateManager(new GithubSource(EnderecoDasVersoes, null, false));
            if (!gerenciador.IsInstalled || gerenciador.UpdatePendingRestart is not null)
            {
                return;
            }

            var versaoNova = await gerenciador.CheckForUpdatesAsync();
            if (versaoNova is null)
            {
                return;
            }

            await gerenciador.DownloadUpdatesAsync(versaoNova);
            notificador.Informar($"A versão {versaoNova.TargetFullRelease.Version} da FADDA foi baixada e será instalada na próxima vez que você abrir o aplicativo.");
        }
        catch (Exception erro) when (erro is not OutOfMemoryException)
        {
        }
    }
}
