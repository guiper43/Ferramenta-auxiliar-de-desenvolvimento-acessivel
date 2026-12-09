namespace AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

public sealed record PosicaoTextual(
    int Linha,
    int Coluna,
    int TotalLinhas,
    string TextoDaLinha);

public sealed record ResultadoBusca(
    bool Encontrou,
    int IndiceInicio,
    int Comprimento);

public sealed record ResultadoIndentacao(
    string TextoResultante,
    int NovoInicioSelecao,
    int NovoComprimentoSelecao,
    bool Alterou);

public static class AnalisadorDePosicaoTextBox
{
    public static PosicaoTextual CalcularPosicao(string texto, int indiceCursor)
    {
        var seguro = Math.Clamp(indiceCursor, 0, texto.Length);
        var linha = 1;
        var inicioDaLinha = 0;

        for (var i = 0; i < seguro; i++)
        {
            if (texto[i] == '\n')
            {
                linha++;
                inicioDaLinha = i + 1;
            }
        }

        var fimDaLinha = texto.IndexOf('\n', inicioDaLinha);
        if (fimDaLinha < 0)
        {
            fimDaLinha = texto.Length;
        }
        else if (fimDaLinha > inicioDaLinha && texto[fimDaLinha - 1] == '\r')
        {
            fimDaLinha--;
        }

        var totalLinhas = 1;
        for (var i = 0; i < texto.Length; i++)
        {
            if (texto[i] == '\n')
            {
                totalLinhas++;
            }
        }

        var coluna = (seguro - inicioDaLinha) + 1;
        var trecho = texto[inicioDaLinha..fimDaLinha];
        return new PosicaoTextual(linha, coluna, totalLinhas, trecho);
    }

    public static int IndiceDaLinha(string texto, int numeroLinhaDesejada)
    {
        if (numeroLinhaDesejada <= 1)
        {
            return 0;
        }

        var linhaAtual = 1;
        for (var i = 0; i < texto.Length; i++)
        {
            if (texto[i] == '\n')
            {
                linhaAtual++;
                if (linhaAtual == numeroLinhaDesejada)
                {
                    return i + 1;
                }
            }
        }

        return texto.Length;
    }

    public static ResultadoBusca Buscar(string texto, string termo, int indiceInicial, bool reverso)
    {
        if (string.IsNullOrEmpty(termo) || string.IsNullOrEmpty(texto))
        {
            return new ResultadoBusca(false, -1, 0);
        }

        if (!reverso)
        {
            var inicio = Math.Clamp(indiceInicial, 0, texto.Length);
            var encontrado = texto.IndexOf(termo, inicio, StringComparison.OrdinalIgnoreCase);
            if (encontrado < 0 && inicio > 0)
            {
                encontrado = texto.IndexOf(termo, 0, StringComparison.OrdinalIgnoreCase);
            }

            return encontrado >= 0
                ? new ResultadoBusca(true, encontrado, termo.Length)
                : new ResultadoBusca(false, -1, 0);
        }

        var fim = Math.Clamp(indiceInicial, 0, texto.Length);
        var buscaAntes = fim > 0
            ? texto.LastIndexOf(termo, fim - 1, StringComparison.OrdinalIgnoreCase)
            : -1;
        if (buscaAntes < 0)
        {
            buscaAntes = texto.LastIndexOf(termo, texto.Length - 1, StringComparison.OrdinalIgnoreCase);
        }

        return buscaAntes >= 0
            ? new ResultadoBusca(true, buscaAntes, termo.Length)
            : new ResultadoBusca(false, -1, 0);
    }

    public static ResultadoIndentacao AjustarIndentacao(
        string texto,
        int inicioSelecao,
        int comprimentoSelecao,
        bool desindentar,
        string unidadeIndentacao = "    ")
    {
        var inicioSeguro = Math.Clamp(inicioSelecao, 0, texto.Length);
        var fimSeguro = Math.Clamp(inicioSeguro + Math.Max(0, comprimentoSelecao), 0, texto.Length);

        var inicioLinha = texto.LastIndexOf('\n', Math.Max(0, inicioSeguro - 1));
        inicioLinha = inicioLinha < 0 ? 0 : inicioLinha + 1;

        var fimBusca = fimSeguro > inicioLinha && fimSeguro > 0 && texto[fimSeguro - 1] == '\n'
            ? fimSeguro - 1
            : fimSeguro;
        var fimLinha = texto.IndexOf('\n', fimBusca);
        fimLinha = fimLinha < 0 ? texto.Length : fimLinha;

        var bloco = texto[inicioLinha..fimLinha];
        var linhas = bloco.Split('\n');
        var alterou = false;

        for (var i = 0; i < linhas.Length; i++)
        {
            if (!desindentar)
            {
                linhas[i] = unidadeIndentacao + linhas[i];
                alterou = true;
            }
            else if (linhas[i].StartsWith('\t'))
            {
                linhas[i] = linhas[i][1..];
                alterou = true;
            }
            else
            {
                var espacos = 0;
                while (espacos < unidadeIndentacao.Length && espacos < linhas[i].Length && linhas[i][espacos] == ' ')
                {
                    espacos++;
                }

                if (espacos > 0)
                {
                    linhas[i] = linhas[i][espacos..];
                    alterou = true;
                }
            }
        }

        if (!alterou)
        {
            return new ResultadoIndentacao(texto, inicioSeguro, comprimentoSelecao, false);
        }

        var blocoNovo = string.Join('\n', linhas);
        var textoNovo = string.Concat(texto[..inicioLinha], blocoNovo, texto[fimLinha..]);
        var novoComprimento = comprimentoSelecao == 0 ? 0 : blocoNovo.Length;
        var novoInicio = comprimentoSelecao == 0
            ? Math.Clamp(inicioSeguro + (desindentar ? -Math.Min(unidadeIndentacao.Length, inicioSeguro - inicioLinha) : unidadeIndentacao.Length), inicioLinha, inicioLinha + blocoNovo.Length)
            : inicioLinha;

        return new ResultadoIndentacao(textoNovo, novoInicio, novoComprimento, true);
    }
}
