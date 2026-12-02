using System.Text.RegularExpressions;

namespace AuxiliarDesenvolvimento.Aplicacao.Execucoes;

public static partial class InterpretadorDeBuild
{
    private static readonly string[] RuidoDoMaven =
    [
        "-> [Help",
        "Re-run Maven",
        "To see the full stack trace",
        "For more information about the errors",
        "After correcting the problems",
        "mvn <args> -rf",
    ];

    public static ResumoDaExecucao Interpretar(string nomeDoRepositorio, ResultadoDoProcesso resultado, IReadOnlyList<LinhaDeSaida> linhas)
    {
        switch (resultado.Termino)
        {
            case TerminoDoProcesso.FalhaAoIniciar:
                return new ResumoDaExecucao(SituacaoDaExecucao.FalhaAoIniciar, $"Não foi possível iniciar o build de {nomeDoRepositorio}: {resultado.MotivoDaFalhaAoIniciar}");
            case TerminoDoProcesso.Cancelado:
                return new ResumoDaExecucao(SituacaoDaExecucao.Cancelada, $"Build de {nomeDoRepositorio} cancelado.");
        }

        if (resultado.CodigoDeSaida == 0)
        {
            return new ResumoDaExecucao(SituacaoDaExecucao.Concluida, $"Build de {nomeDoRepositorio} concluído com sucesso.");
        }

        var inicio = $"Build de {nomeDoRepositorio} falhou com código {resultado.CodigoDeSaida}.";
        if (LocalizarCausa(linhas) is { } indice)
        {
            return new ResumoDaExecucao(
                SituacaoDaExecucao.Falhou,
                $"{inicio} Causa na linha {indice + 1} do log: {linhas[indice].Texto.Trim()}",
                indice + 1);
        }

        var ultima = linhas.LastOrDefault(linha => !string.IsNullOrWhiteSpace(linha.Texto));
        return new ResumoDaExecucao(
            SituacaoDaExecucao.Falhou,
            ultima is null ? $"{inicio} O build não produziu saída." : $"{inicio} Última mensagem: {ultima.Texto.Trim()}");
    }

    private static int? LocalizarCausa(IReadOnlyList<LinhaDeSaida> linhas)
    {
        for (var indice = 0; indice < linhas.Count; indice++)
        {
            var texto = linhas[indice].Texto;
            if (ErroDeCompilacao().IsMatch(texto) || EhErroDoMaven(texto))
            {
                return indice;
            }

            if (texto.Trim() == "* What went wrong:")
            {
                var proxima = Enumerable.Range(indice + 1, linhas.Count - indice - 1)
                    .FirstOrDefault(candidata => !string.IsNullOrWhiteSpace(linhas[candidata].Texto), -1);
                return proxima >= 0 ? proxima : indice;
            }
        }

        return null;
    }

    private static bool EhErroDoMaven(string texto)
    {
        if (!texto.StartsWith("[ERROR] ", StringComparison.Ordinal))
        {
            return false;
        }

        var conteudo = texto["[ERROR] ".Length..].Trim();
        return conteudo.Length > 0 && !RuidoDoMaven.Any(ruido => conteudo.StartsWith(ruido, StringComparison.Ordinal));
    }

    [GeneratedRegex(@"\.(java|kt|groovy):\[?\d+(,\d+\]?)?:? (error|erro)\b|^e: ", RegexOptions.IgnoreCase)]
    private static partial Regex ErroDeCompilacao();
}
