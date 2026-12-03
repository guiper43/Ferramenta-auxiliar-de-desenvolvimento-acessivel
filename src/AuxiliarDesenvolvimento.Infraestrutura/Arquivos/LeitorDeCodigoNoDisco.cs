using System.Text;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Codigo;

namespace AuxiliarDesenvolvimento.Infraestrutura.Arquivos;

public sealed class LeitorDeCodigoNoDisco : ILeitorDeCodigo
{
    public const int TamanhoMaximoEmBytes = 4 * 1024 * 1024;
    private const int BytesVerificadosParaBinario = 8000;
    private static readonly UTF8Encoding Utf8Estrito = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public async Task<string> LerAsync(string caminho, CancellationToken cancelamento = default)
    {
        byte[] bytes;
        try
        {
            var tamanho = new FileInfo(caminho).Length;
            if (tamanho > TamanhoMaximoEmBytes)
            {
                throw new FalhaDeOperacaoException($"O arquivo tem {tamanho / 1024 / 1024} MiB, acima do limite de {TamanhoMaximoEmBytes / 1024 / 1024} MiB do visualizador.");
            }

            bytes = await File.ReadAllBytesAsync(caminho, cancelamento);
        }
        catch (Exception excecao) when (excecao is IOException or UnauthorizedAccessException)
        {
            throw new FalhaDeOperacaoException(excecao.Message, excecao);
        }

        return Decodificar(bytes);
    }

    private static string Decodificar(byte[] bytes)
    {
        if (bytes.AsSpan().StartsWith(Encoding.Unicode.Preamble))
        {
            return Encoding.Unicode.GetString(bytes, Encoding.Unicode.Preamble.Length, bytes.Length - Encoding.Unicode.Preamble.Length);
        }

        if (Array.IndexOf(bytes, (byte)0, 0, Math.Min(bytes.Length, BytesVerificadosParaBinario)) >= 0)
        {
            throw new FalhaDeOperacaoException("O arquivo parece ser binário.");
        }

        if (bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble))
        {
            return Encoding.UTF8.GetString(bytes, Encoding.UTF8.Preamble.Length, bytes.Length - Encoding.UTF8.Preamble.Length);
        }

        try
        {
            return Utf8Estrito.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(bytes);
        }
    }
}
