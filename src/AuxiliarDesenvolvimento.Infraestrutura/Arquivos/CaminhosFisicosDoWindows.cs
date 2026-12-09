using System.Runtime.InteropServices;
using System.Text;
using AuxiliarDesenvolvimento.Aplicacao;
using Microsoft.Win32.SafeHandles;

namespace AuxiliarDesenvolvimento.Infraestrutura.Arquivos;

public sealed class CaminhosFisicosDoWindows : ICaminhosFisicos
{
    private const uint CompartilharTudo = 0x1 | 0x2 | 0x4;
    private const uint AbrirExistente = 3;
    private const uint SemanticaDeBackup = 0x02000000;
    private const string PrefixoLocal = @"\\?\";
    private const string PrefixoDeRede = @"\\?\UNC\";

    public string? Resolver(string caminho)
    {
        var completo = Path.GetFullPath(caminho);
        var abaixo = new Stack<string>();
        for (var pasta = new DirectoryInfo(completo); pasta is not null; pasta = pasta.Parent)
        {
            if (pasta.Exists)
            {
                return CaminhoFinal(pasta.FullName) is { } final ? Path.Combine([final, .. abaixo]) : null;
            }

            abaixo.Push(pasta.Name);
        }

        return null;
    }

    private static string? CaminhoFinal(string pasta)
    {
        using var identificador = CreateFile(pasta, 0, CompartilharTudo, IntPtr.Zero, AbrirExistente, SemanticaDeBackup, IntPtr.Zero);
        return identificador.IsInvalid ? null : CaminhoFinal(identificador);
    }

    internal static string LocalDoArquivo(SafeFileHandle arquivo) =>
        CaminhoFinal(arquivo) ?? throw new IOException("Não foi possível identificar o local do arquivo no disco.");

    internal static bool MesmoLocal(string? primeiro, string? segundo) =>
        string.Equals(primeiro, segundo, StringComparison.Ordinal);

    private static string? CaminhoFinal(SafeFileHandle identificador)
    {
        var texto = new StringBuilder(260);
        var tamanho = GetFinalPathNameByHandle(identificador, texto, (uint)texto.Capacity, 0);
        if (tamanho >= texto.Capacity)
        {
            texto = new StringBuilder((int)tamanho + 1);
            tamanho = GetFinalPathNameByHandle(identificador, texto, (uint)texto.Capacity, 0);
        }

        if (tamanho == 0 || tamanho >= texto.Capacity)
        {
            return null;
        }

        var final = texto.ToString();
        return final.StartsWith(PrefixoDeRede, StringComparison.OrdinalIgnoreCase)
            ? @"\\" + final[PrefixoDeRede.Length..]
            : final.StartsWith(PrefixoLocal, StringComparison.Ordinal) ? final[PrefixoLocal.Length..] : final;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "CreateFileW")]
    private static extern SafeFileHandle CreateFile(string nome, uint acesso, uint compartilhamento, IntPtr seguranca, uint criacao, uint atributos, IntPtr modelo);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "GetFinalPathNameByHandleW")]
    private static extern uint GetFinalPathNameByHandle(SafeFileHandle identificador, StringBuilder caminho, uint tamanho, uint opcoes);
}
