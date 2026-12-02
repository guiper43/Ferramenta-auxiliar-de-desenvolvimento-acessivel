using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Execucoes;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Infraestrutura.Processos;

public sealed partial class ScriptDeSincronizacaoNaPasta(string pastaDoAplicativo) : IScriptDeSincronizacao
{
    public const string NomeDoArquivo = "build-copilot-context.ps1";
    public const string NomeDaVersaoAnterior = "build-copilot-context.anterior.ps1";

    private const string VersaoNaoIdentificada = "não identificada";
    private const string ValidacaoDoContrato = """
        $erros = $null
        $tokens = $null
        $arquivo = [System.Management.Automation.Language.Parser]::ParseFile(
            $env:AUXILIAR_SCRIPT_CANDIDATO, [ref]$tokens, [ref]$erros)
        if ($erros.Count -gt 0 -or $null -eq $arquivo.ParamBlock) { exit 2 }
        $nomes = @($arquivo.ParamBlock.Parameters | ForEach-Object { $_.Name.VariablePath.UserPath })
        if ($nomes -notcontains 'Repository' -or $nomes -notcontains 'Output') { exit 2 }
        exit 0
        """;

    private readonly string pastaDosScripts = Path.Combine(pastaDoAplicativo, "scripts");
    private readonly Lock instalacao = new();

    public string Caminho => Path.Combine(pastaDosScripts, NomeDoArquivo);

    private string CaminhoDaVersaoAnterior => Path.Combine(pastaDosScripts, NomeDaVersaoAnterior);

    public string Descrever()
    {
        try
        {
            return File.Exists(Caminho)
                ? $"Versão {LerVersao(File.ReadAllText(Caminho)) ?? VersaoNaoIdentificada}, em {Caminho}"
                : $"Script não encontrado em {Caminho}. Use Instalar nova versão do script.";
        }
        catch (Exception erro) when (erro is IOException or UnauthorizedAccessException)
        {
            return $"Não foi possível ler o script em {Caminho}: {erro.Message}";
        }
    }

    public Resultado InstalarNovaVersao(string arquivo)
    {
        if (!File.Exists(arquivo) || !string.Equals(Path.GetExtension(arquivo), ".ps1", StringComparison.OrdinalIgnoreCase))
        {
            return Resultado.Falha("Escolha um arquivo .ps1 existente.");
        }

        lock (instalacao)
        {
            return Instalar(arquivo);
        }
    }

    private Resultado Instalar(string arquivo)
    {
        var temporario = Path.Combine(pastaDosScripts, $".{Guid.NewGuid():N}.ps1");
        try
        {
            if (Caminhos.SaoIguais(arquivo, Caminho))
            {
                return Resultado.Falha("Selecione um arquivo diferente do script instalado.");
            }

            Directory.CreateDirectory(pastaDosScripts);
            File.Copy(arquivo, temporario);
            if (!AtendeAoContrato(temporario))
            {
                return Resultado.Falha("O arquivo precisa ser um script PowerShell válido e declarar os parâmetros Repository e Output. O script atual foi mantido.");
            }

            var versaoNova = LerVersao(File.ReadAllText(temporario)) ?? VersaoNaoIdentificada;
            if (!File.Exists(Caminho))
            {
                File.Move(temporario, Caminho);
                return Resultado.Ok($"Script de sincronização instalado na versão {versaoNova}.");
            }

            var versaoAtual = LerVersao(File.ReadAllText(Caminho)) ?? VersaoNaoIdentificada;
            File.Replace(temporario, Caminho, CaminhoDaVersaoAnterior);
            return Resultado.Ok($"Script de sincronização atualizado da versão {versaoAtual} para a versão {versaoNova}. A anterior foi guardada em {CaminhoDaVersaoAnterior}.");
        }
        catch (Exception erro) when (erro is IOException or UnauthorizedAccessException or Win32Exception or TimeoutException)
        {
            return Resultado.Falha($"Não foi possível instalar o script: {erro.Message}");
        }
        finally
        {
            try
            {
                File.Delete(temporario);
            }
            catch (Exception erro) when (erro is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private static bool AtendeAoContrato(string temporario)
    {
        var powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        var inicio = new ProcessStartInfo(powershell) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var argumento in (string[])
        [
            "-NoProfile", "-NonInteractive", "-EncodedCommand",
            Convert.ToBase64String(Encoding.Unicode.GetBytes(ValidacaoDoContrato)),
        ])
        {
            inicio.ArgumentList.Add(argumento);
        }

        inicio.Environment["AUXILIAR_SCRIPT_CANDIDATO"] = temporario;
        using var processo = Process.Start(inicio) ?? throw new IOException("Não foi possível iniciar a validação do PowerShell.");
        if (!processo.WaitForExit(10000))
        {
            if (!processo.HasExited)
            {
                processo.Kill();
            }

            throw new TimeoutException("A validação do PowerShell excedeu o tempo limite.");
        }

        return processo.ExitCode switch
        {
            0 => true,
            2 => false,
            _ => throw new IOException($"A validação do PowerShell falhou com o código {processo.ExitCode}."),
        };
    }

    private static string? LerVersao(string conteudo) =>
        VersaoDoGerador().Match(conteudo) is { Success: true } encontrada ? encontrada.Groups[1].Value : null;

    [GeneratedRegex(@"\$generatorVersion\s*=\s*['""]([^'""]+)['""]", RegexOptions.IgnoreCase)]
    private static partial Regex VersaoDoGerador();
}
