using System.Runtime.InteropServices;
using AuxiliarDesenvolvimento.Aplicacao;

namespace AuxiliarDesenvolvimento.Infraestrutura.Arquivos;

public static class LixeiraDoWindows
{
    private const uint OperacaoDeExclusao = 0x0003;
    private const ushort PermitirDesfazer = 0x0040;
    private const ushort SemConfirmacao = 0x0010;
    private const ushort Silenciosa = 0x0004;
    private const ushort SemInterfaceDeErro = 0x0400;
    private const ushort AvisarExclusaoDefinitiva = 0x4000;

    public static void Enviar(string caminho)
    {
        if (!File.Exists(caminho))
        {
            throw new FalhaDeOperacaoException($"{caminho} não foi encontrado.");
        }

        var operacao = new OperacaoDeArquivo
        {
            Funcao = OperacaoDeExclusao,
            Origem = caminho + '\0' + '\0',
            Opcoes = (ushort)(PermitirDesfazer | SemConfirmacao | Silenciosa | SemInterfaceDeErro | AvisarExclusaoDefinitiva),
        };
        var codigo = SHFileOperation(ref operacao);
        if (codigo != 0 || operacao.Abortada || File.Exists(caminho))
        {
            throw new FalhaDeOperacaoException($"Não foi possível enviar {caminho} para a Lixeira (código {codigo}).");
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct OperacaoDeArquivo
    {
        public IntPtr Janela;
        public uint Funcao;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string Origem;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string? Destino;
        public ushort Opcoes;
        [MarshalAs(UnmanagedType.Bool)]
        public bool Abortada;
        public IntPtr Mapeamentos;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string? Titulo;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHFileOperationW")]
    private static extern int SHFileOperation(ref OperacaoDeArquivo operacao);
}
