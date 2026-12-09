using System.Security.Cryptography;
using System.Text;

namespace AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

public enum CodificacaoDoArquivo
{
    Utf8,
    Utf8ComBom,
    Utf16LittleEndianComBom,
    NaoIdentificada,
}

public enum QuebraDeLinha
{
    Nenhuma,
    Crlf,
    Lf,
    CrIsolado,
    Mista,
}

public sealed record FormatoDoArquivo(CodificacaoDoArquivo Codificacao, QuebraDeLinha QuebraDeLinha)
{
    public bool Editavel => MotivoSomenteLeitura is null;

    public string? MotivoSomenteLeitura => (Codificacao, QuebraDeLinha) switch
    {
        (CodificacaoDoArquivo.NaoIdentificada, _) => "A codificação do arquivo não foi identificada com segurança, e o FADDA não converte codificações automaticamente.",
        (_, QuebraDeLinha.Mista) => "O arquivo mistura tipos de quebra de linha, e o editor converteria todas para um único tipo.",
        (_, QuebraDeLinha.CrIsolado) => "O arquivo usa quebras de linha CR isoladas, que o editor não preserva.",
        _ => null,
    };

    public string NomeDaCodificacao => Codificacao switch
    {
        CodificacaoDoArquivo.Utf8 => "UTF-8",
        CodificacaoDoArquivo.Utf8ComBom => "UTF-8 com BOM",
        CodificacaoDoArquivo.Utf16LittleEndianComBom => "UTF-16 LE com BOM",
        _ => "codificação não identificada",
    };

    public static QuebraDeLinha DetectarQuebraDeLinha(string texto)
    {
        var crlf = 0;
        var lf = 0;
        var cr = 0;
        for (var indice = 0; indice < texto.Length; indice++)
        {
            if (texto[indice] == '\r' && indice + 1 < texto.Length && texto[indice + 1] == '\n')
            {
                crlf++;
                indice++;
            }
            else if (texto[indice] == '\n')
            {
                lf++;
            }
            else if (texto[indice] == '\r')
            {
                cr++;
            }
        }

        return (crlf > 0, lf > 0, cr > 0) switch
        {
            (false, false, false) => QuebraDeLinha.Nenhuma,
            (true, false, false) => QuebraDeLinha.Crlf,
            (false, true, false) => QuebraDeLinha.Lf,
            (false, false, true) => QuebraDeLinha.CrIsolado,
            _ => QuebraDeLinha.Mista,
        };
    }

    public string AplicarQuebraDeLinha(string texto) => QuebraDeLinha switch
    {
        QuebraDeLinha.Crlf => Unificar(texto, "\r\n"),
        QuebraDeLinha.Lf => Unificar(texto, "\n"),
        _ => texto,
    };

    private static string Unificar(string texto, string quebra)
    {
        var resultado = new StringBuilder(texto.Length);
        for (var indice = 0; indice < texto.Length; indice++)
        {
            if (texto[indice] == '\r')
            {
                if (indice + 1 < texto.Length && texto[indice + 1] == '\n')
                {
                    indice++;
                }

                resultado.Append(quebra);
            }
            else if (texto[indice] == '\n')
            {
                resultado.Append(quebra);
            }
            else
            {
                resultado.Append(texto[indice]);
            }
        }

        return resultado.ToString();
    }
}

public sealed record ImpressaoDoConteudo(long Tamanho, string Sha256)
{
    public static ImpressaoDoConteudo Ausente { get; } = new(-1, string.Empty);

    public static ImpressaoDoConteudo De(byte[] bytes) => new(bytes.LongLength, Convert.ToHexString(SHA256.HashData(bytes)));
}

public sealed record ConteudoEmDisco(string Texto, FormatoDoArquivo Formato, ImpressaoDoConteudo Impressao, string Local);
