namespace AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

public static class LinguagemDoEditor
{
    private static readonly Dictionary<string, string> PorExtensao = new(StringComparer.OrdinalIgnoreCase)
    {
        [".java"] = "java",
        [".kt"] = "kotlin",
        [".js"] = "javascript",
        [".mjs"] = "javascript",
        [".ts"] = "typescript",
        [".json"] = "json",
        [".xml"] = "xml",
        [".xsd"] = "xml",
        [".wsdl"] = "xml",
        [".html"] = "html",
        [".htm"] = "html",
        [".jsp"] = "html",
        [".css"] = "css",
        [".scss"] = "scss",
        [".md"] = "markdown",
        [".sql"] = "sql",
        [".yml"] = "yaml",
        [".yaml"] = "yaml",
        [".properties"] = "ini",
        [".ini"] = "ini",
        [".ps1"] = "powershell",
        [".psm1"] = "powershell",
        [".bat"] = "bat",
        [".cmd"] = "bat",
        [".sh"] = "shell",
        [".py"] = "python",
        [".cs"] = "csharp",
    };

    public static string DoArquivo(string caminho) =>
        PorExtensao.TryGetValue(Path.GetExtension(caminho), out var linguagem) ? linguagem : "plaintext";
}
