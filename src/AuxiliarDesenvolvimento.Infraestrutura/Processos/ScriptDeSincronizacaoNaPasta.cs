using System.Text.RegularExpressions;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Execucoes;

namespace AuxiliarDesenvolvimento.Infraestrutura.Processos;

public sealed partial class ScriptDeSincronizacaoNaPasta(string pastaDoAplicativo) : IScriptDeSincronizacao
{
    public const string NomeDoArquivo = "build-copilot-context.ps1";
    public const string NomeDaVersaoAnterior = "build-copilot-context.anterior.ps1";

    private const string VersaoNaoIdentificada = "não identificada";

    private readonly string pastaDosScripts = Path.Combine(pastaDoAplicativo, "scripts");

    public string Caminho => Path.Combine(pastaDosScripts, NomeDoArquivo);

    private string CaminhoDaVersaoAnterior => Path.Combine(pastaDosScripts, NomeDaVersaoAnterior);

    public string Descrever() => File.Exists(Caminho)
        ? $"Versão {LerVersao(File.ReadAllText(Caminho)) ?? VersaoNaoIdentificada}, em {Caminho}"
        : $"Script não encontrado em {Caminho}. Use Instalar nova versão do script.";

    public Resultado InstalarNovaVersao(string arquivo)
    {
        if (!File.Exists(arquivo) || !string.Equals(Path.GetExtension(arquivo), ".ps1", StringComparison.OrdinalIgnoreCase))
        {
            return Resultado.Falha("Escolha um arquivo .ps1 existente.");
        }

        try
        {
            var conteudo = File.ReadAllText(arquivo);
            if (!AtendeAoContrato(conteudo))
            {
                return Resultado.Falha("O arquivo escolhido não declara os parâmetros Repository e Output usados pelo aplicativo. O script atual foi mantido.");
            }

            var versaoAtual = File.Exists(Caminho) ? LerVersao(File.ReadAllText(Caminho)) ?? VersaoNaoIdentificada : null;
            Substituir(arquivo);
            var versaoNova = LerVersao(conteudo) ?? VersaoNaoIdentificada;
            return Resultado.Ok(versaoAtual is null
                ? $"Script de sincronização instalado na versão {versaoNova}."
                : $"Script de sincronização atualizado da versão {versaoAtual} para a versão {versaoNova}. A anterior foi guardada em {CaminhoDaVersaoAnterior}.");
        }
        catch (Exception erro) when (erro is IOException or UnauthorizedAccessException)
        {
            return Resultado.Falha($"Não foi possível instalar o script: {erro.Message} O script atual foi mantido.");
        }
    }

    private void Substituir(string arquivo)
    {
        Directory.CreateDirectory(pastaDosScripts);
        var temporario = Caminho + ".novo";
        File.Copy(arquivo, temporario, overwrite: true);
        if (File.Exists(Caminho))
        {
            File.Replace(temporario, Caminho, CaminhoDaVersaoAnterior);
        }
        else
        {
            File.Move(temporario, Caminho);
        }
    }

    private static bool AtendeAoContrato(string conteudo) =>
        ParametroRepository().IsMatch(conteudo) && ParametroOutput().IsMatch(conteudo);

    private static string? LerVersao(string conteudo) =>
        VersaoDoGerador().Match(conteudo) is { Success: true } encontrada ? encontrada.Groups[1].Value : null;

    [GeneratedRegex(@"\$Repository\b", RegexOptions.IgnoreCase)]
    private static partial Regex ParametroRepository();

    [GeneratedRegex(@"\$Output\b", RegexOptions.IgnoreCase)]
    private static partial Regex ParametroOutput();

    [GeneratedRegex(@"\$generatorVersion\s*=\s*['""]([^'""]+)['""]", RegexOptions.IgnoreCase)]
    private static partial Regex VersaoDoGerador();
}
