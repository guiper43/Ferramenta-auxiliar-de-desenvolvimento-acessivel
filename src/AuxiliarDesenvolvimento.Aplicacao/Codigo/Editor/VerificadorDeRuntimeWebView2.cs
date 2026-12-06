namespace AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

public sealed record DiagnosticoAmbienteMonaco(
    bool Disponivel,
    string? VersaoRuntimeWebView2,
    bool AssetsLocaisPresentes,
    string Mensagem);

public static class VerificadorDeRuntimeWebView2
{
    public static DiagnosticoAmbienteMonaco Avaliar(
        Func<string?> obterVersaoRuntime,
        string pastaWwwroot)
    {
        string? versao = null;
        try
        {
            versao = obterVersaoRuntime();
        }
        catch
        {
            versao = null;
        }

        var caminhoLoader = Path.Combine(pastaWwwroot, "monaco", "vs", "loader.js");
        var assetsPresentes = File.Exists(caminhoLoader);

        if (string.IsNullOrWhiteSpace(versao))
        {
            return new DiagnosticoAmbienteMonaco(
                false,
                null,
                assetsPresentes,
                "Runtime Microsoft Edge WebView2 não encontrado nesta máquina. Instale o Microsoft Edge WebView2 Runtime Evergreen ou forneça um runtime compatível. O controle TextBox WPF de referência continua disponível.");
        }

        if (!assetsPresentes)
        {
            return new DiagnosticoAmbienteMonaco(
                false,
                versao,
                false,
                $"WebView2 Runtime {versao} detectado, mas os arquivos locais do Monaco não foram encontrados em '{caminhoLoader}'. Execute npm ci --ignore-scripts e npm run preparar-monaco (scripts/preparar-monaco.ps1) em src/AuxiliarDesenvolvimento.App/Editor para empacotar o Monaco offline. O controle TextBox WPF continua disponível.");
        }

        return new DiagnosticoAmbienteMonaco(
            true,
            versao,
            true,
            $"WebView2 Runtime {versao} e arquivos locais do Monaco prontos para uso offline.");
    }
}
