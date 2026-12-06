using System.Text;

namespace AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

public sealed class DocumentoEmMemoria
{
    private bool? modificadoExterno;
    private int? tamanhoExternoBytes;

    public DocumentoEmMemoria(string idDocumento, string idExemplo, string titulo, string nomeDoArquivo, string linguagem, string textoInicial)
    {
        IdDocumento = idDocumento;
        IdExemplo = idExemplo;
        Titulo = titulo;
        NomeDoArquivo = nomeDoArquivo;
        Linguagem = linguagem;
        TextoInicial = textoInicial;
        TextoAtual = textoInicial;
        Revisao = 1;
    }

    public string IdDocumento { get; }

    public string IdExemplo { get; }

    public string Titulo { get; }

    public string NomeDoArquivo { get; }

    public string Linguagem { get; }

    public string TextoInicial { get; }

    public string TextoAtual { get; private set; }

    public int Revisao { get; private set; }

    public bool SomenteEmMemoria => true;

    public bool Modificado => modificadoExterno ?? !string.Equals(TextoAtual, TextoInicial, StringComparison.Ordinal);

    public int TamanhoEmBytesUtf8 => tamanhoExternoBytes ?? Encoding.UTF8.GetByteCount(TextoAtual);

    public string DescricaoDeEstado => Modificado
        ? "Modificado (somente em memória, não salvo)"
        : "Sem alterações (somente em memória, sem salvamento)";

    public bool AtualizarTexto(string novoTexto)
    {
        if (string.Equals(TextoAtual, novoTexto, StringComparison.Ordinal))
        {
            return false;
        }

        modificadoExterno = null;
        tamanhoExternoBytes = null;
        TextoAtual = novoTexto;
        Revisao++;
        return true;
    }

    public void RegistrarEstadoExterno(bool modificado, int tamanhoEmBytes)
    {
        modificadoExterno = modificado;
        tamanhoExternoBytes = Math.Max(0, tamanhoEmBytes);
        Revisao++;
    }

    public void RecarregarOriginal()
    {
        modificadoExterno = null;
        tamanhoExternoBytes = null;
        TextoAtual = TextoInicial;
        Revisao++;
    }
}
