using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Depuracao;

namespace AuxiliarDesenvolvimento.Infraestrutura.Depuracao;

public sealed class FabricaDeDepuradorJava(string pastaDoAplicativo) : IFabricaDeDepurador
{
    public const string PastaDoAuxiliar = "depurador";
    public const string NomeDoJar = "depurador-java.jar";

    public IJavaDebugger Criar()
    {
        var jar = Path.Combine(pastaDoAplicativo, PastaDoAuxiliar, NomeDoJar);
        if (!File.Exists(jar))
        {
            throw new FalhaDeOperacaoException($"O auxiliar de depuração não foi encontrado em {jar}. Reinstale o aplicativo.");
        }

        return DepuradorJavaPorProcesso.Iniciar(LocalizarJava(), jar);
    }

    public static string LocalizarJava()
    {
        var javaHome = Environment.GetEnvironmentVariable("JAVA_HOME");
        if (!string.IsNullOrWhiteSpace(javaHome))
        {
            var java = Path.Combine(javaHome, "bin", "java.exe");
            if (File.Exists(java))
            {
                return java;
            }
        }

        return "java";
    }
}
