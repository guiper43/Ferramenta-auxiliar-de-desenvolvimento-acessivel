namespace AuxiliarDesenvolvimento.Aplicacao.Codigo;

public sealed class TextoDeCodigo
{
    private readonly int[] iniciosDasLinhas;

    public TextoDeCodigo(string conteudo)
    {
        Conteudo = conteudo;
        iniciosDasLinhas = LocalizarIniciosDasLinhas(conteudo);
    }

    public string Conteudo { get; }

    public int TotalDeLinhas => iniciosDasLinhas.Length;

    public int InicioDaLinha(int linha) => iniciosDasLinhas[Math.Clamp(linha, 1, TotalDeLinhas) - 1];

    public string TextoDaLinha(int linha)
    {
        var limitada = Math.Clamp(linha, 1, TotalDeLinhas);
        var fim = limitada < TotalDeLinhas ? iniciosDasLinhas[limitada] : Conteudo.Length;
        return Conteudo[iniciosDasLinhas[limitada - 1]..fim].TrimEnd('\r', '\n');
    }

    public PosicaoNoCodigo Posicao(int indice)
    {
        var limitado = Math.Clamp(indice, 0, Conteudo.Length);
        var busca = Array.BinarySearch(iniciosDasLinhas, limitado);
        var indiceDaLinha = busca >= 0 ? busca : ~busca - 1;
        return new PosicaoNoCodigo(indiceDaLinha + 1, limitado - iniciosDasLinhas[indiceDaLinha] + 1);
    }

    private static int[] LocalizarIniciosDasLinhas(string conteudo)
    {
        var inicios = new List<int> { 0 };
        for (var indice = 0; indice < conteudo.Length; indice++)
        {
            if (conteudo[indice] == '\r' && indice + 1 < conteudo.Length && conteudo[indice + 1] == '\n')
            {
                indice++;
            }

            if (conteudo[indice] is '\r' or '\n')
            {
                inicios.Add(indice + 1);
            }
        }

        return [.. inicios];
    }
}

public sealed record PosicaoNoCodigo(int Linha, int Coluna);
