using System.Text;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;
using Microsoft.Win32.SafeHandles;

namespace AuxiliarDesenvolvimento.Infraestrutura.Arquivos;

internal static class LeituraDeTexto
{
    public const int TamanhoMaximoEmBytes = 4 * 1024 * 1024;
    private const int BytesVerificadosParaBinario = 8000;
    private static readonly byte[] PreambuloUtf32 = Encoding.UTF32.Preamble.ToArray();
    private static readonly UTF8Encoding Utf8Estrito = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly UnicodeEncoding Utf16Estrito = new(bigEndian: false, byteOrderMark: false, throwOnInvalidBytes: true);

    public static SafeFileHandle AbrirParaLeitura(string caminho) =>
        File.OpenHandle(caminho, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, FileOptions.Asynchronous);

    public static async Task<byte[]> LerBytesAsync(string caminho, CancellationToken cancelamento)
    {
        try
        {
            using var arquivo = AbrirParaLeitura(caminho);
            return await LerBytesAsync(arquivo, cancelamento);
        }
        catch (Exception excecao) when (excecao is IOException or UnauthorizedAccessException)
        {
            throw new FalhaDeOperacaoException(excecao.Message, excecao);
        }
    }

    public static async Task<byte[]> LerBytesAsync(SafeFileHandle arquivo, CancellationToken cancelamento)
    {
        var tamanho = RandomAccess.GetLength(arquivo);
        if (tamanho > TamanhoMaximoEmBytes)
        {
            throw new FalhaDeOperacaoException($"O arquivo tem {tamanho / 1024 / 1024} MiB, acima do limite de {TamanhoMaximoEmBytes / 1024 / 1024} MiB para abrir arquivos no FADDA.");
        }

        var bytes = new byte[tamanho];
        var lidos = 0;
        while (lidos < bytes.Length)
        {
            var parte = await RandomAccess.ReadAsync(arquivo, bytes.AsMemory(lidos), lidos, cancelamento);
            if (parte == 0)
            {
                return bytes[..lidos];
            }

            lidos += parte;
        }

        return bytes;
    }

    public static (string Texto, CodificacaoDoArquivo Codificacao) Decodificar(byte[] bytes)
    {
        if (bytes.AsSpan().StartsWith(PreambuloUtf32))
        {
            return (Encoding.UTF32.GetString(bytes, PreambuloUtf32.Length, bytes.Length - PreambuloUtf32.Length), CodificacaoDoArquivo.NaoIdentificada);
        }

        if (bytes.AsSpan().StartsWith(Encoding.Unicode.Preamble))
        {
            return DecodificarComPreambulo(bytes, Utf16Estrito, Encoding.Unicode, CodificacaoDoArquivo.Utf16LittleEndianComBom);
        }

        if (Array.IndexOf(bytes, (byte)0, 0, Math.Min(bytes.Length, BytesVerificadosParaBinario)) >= 0)
        {
            throw new FalhaDeOperacaoException("O arquivo parece ser binário.");
        }

        if (bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble))
        {
            return DecodificarComPreambulo(bytes, Utf8Estrito, Encoding.UTF8, CodificacaoDoArquivo.Utf8ComBom);
        }

        try
        {
            return (Utf8Estrito.GetString(bytes), CodificacaoDoArquivo.Utf8);
        }
        catch (DecoderFallbackException)
        {
            return (Encoding.Latin1.GetString(bytes), CodificacaoDoArquivo.NaoIdentificada);
        }
    }

    private static (string Texto, CodificacaoDoArquivo Codificacao) DecodificarComPreambulo(
        byte[] bytes,
        Encoding estrita,
        Encoding tolerante,
        CodificacaoDoArquivo codificacao)
    {
        var inicio = tolerante.Preamble.Length;
        try
        {
            return (estrita.GetString(bytes, inicio, bytes.Length - inicio), codificacao);
        }
        catch (DecoderFallbackException)
        {
            return (tolerante.GetString(bytes, inicio, bytes.Length - inicio), CodificacaoDoArquivo.NaoIdentificada);
        }
    }
}
