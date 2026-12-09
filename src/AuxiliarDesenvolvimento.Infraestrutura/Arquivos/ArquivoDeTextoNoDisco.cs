using System.Text;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

namespace AuxiliarDesenvolvimento.Infraestrutura.Arquivos;

public sealed class ArquivoDeTextoNoDisco : IArquivoDeTexto
{
    public async Task<ConteudoEmDisco> LerAsync(string caminho, CancellationToken cancelamento = default)
    {
        try
        {
            using var arquivo = LeituraDeTexto.AbrirParaLeitura(caminho);
            var bytes = await LeituraDeTexto.LerBytesAsync(arquivo, cancelamento);
            var (texto, codificacao) = LeituraDeTexto.Decodificar(bytes);
            var formato = new FormatoDoArquivo(codificacao, FormatoDoArquivo.DetectarQuebraDeLinha(texto));
            return new ConteudoEmDisco(texto, formato, ImpressaoDoConteudo.De(bytes), CaminhosFisicosDoWindows.LocalDoArquivo(arquivo));
        }
        catch (Exception excecao) when (excecao is IOException or UnauthorizedAccessException)
        {
            throw new FalhaDeOperacaoException(excecao.Message, excecao);
        }
    }

    public async Task<ResultadoDaGravacao> GravarAsync(
        string caminho,
        string localEsperado,
        string texto,
        FormatoDoArquivo formato,
        ImpressaoDoConteudo? impressaoEsperada,
        CancellationToken cancelamento = default)
    {
        if (!formato.Editavel)
        {
            return new ResultadoDaGravacao(SituacaoDoSalvamento.FormatoNaoEditavel);
        }

        if (texto.Contains('\0'))
        {
            return new ResultadoDaGravacao(SituacaoDoSalvamento.CaractereNulo);
        }

        byte[] novos;
        try
        {
            novos = Codificar(formato.AplicarQuebraDeLinha(texto), formato.Codificacao);
        }
        catch (EncoderFallbackException)
        {
            return new ResultadoDaGravacao(SituacaoDoSalvamento.CaractereNaoRepresentavel);
        }

        if (novos.Length > LeituraDeTexto.TamanhoMaximoEmBytes)
        {
            return new ResultadoDaGravacao(SituacaoDoSalvamento.AcimaDoLimite, Detalhe: $"{LeituraDeTexto.TamanhoMaximoEmBytes / 1024 / 1024} MiB");
        }

        return await new GravacaoProtegida(caminho, localEsperado).ExecutarAsync(novos, impressaoEsperada, cancelamento);
    }

    private static byte[] Codificar(string texto, CodificacaoDoArquivo codificacao) => codificacao switch
    {
        CodificacaoDoArquivo.Utf8 => new UTF8Encoding(false, true).GetBytes(texto),
        CodificacaoDoArquivo.Utf8ComBom => [.. Encoding.UTF8.Preamble, .. new UTF8Encoding(false, true).GetBytes(texto)],
        CodificacaoDoArquivo.Utf16LittleEndianComBom => [.. Encoding.Unicode.Preamble, .. new UnicodeEncoding(false, false, true).GetBytes(texto)],
        _ => throw new InvalidOperationException($"Codificação sem suporte para gravação: {codificacao}."),
    };
}
