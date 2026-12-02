using System.Text.RegularExpressions;

namespace AuxiliarDesenvolvimento.Aplicacao.Execucoes;

public static partial class InterpretadorDeSincronizacao
{
    public static ResumoDaExecucao Interpretar(string nomeDoRepositorio, ResultadoDoProcesso resultado, IReadOnlyList<LinhaDeSaida> linhas)
    {
        switch (resultado.Termino)
        {
            case TerminoDoProcesso.FalhaAoIniciar:
                return new ResumoDaExecucao(SituacaoDaExecucao.FalhaAoIniciar, $"Não foi possível iniciar a sincronização de {nomeDoRepositorio}: {resultado.MotivoDaFalhaAoIniciar}");
            case TerminoDoProcesso.Cancelado:
                return new ResumoDaExecucao(SituacaoDaExecucao.Cancelada, $"Sincronização de {nomeDoRepositorio} cancelada. A próxima sincronização reconstrói o pacote.");
        }

        return resultado.CodigoDeSaida == 0
            ? ResumirSucesso(nomeDoRepositorio, linhas)
            : ResumirFalha(nomeDoRepositorio, resultado.CodigoDeSaida, linhas);
    }

    private static ResumoDaExecucao ResumirSucesso(string nomeDoRepositorio, IReadOnlyList<LinhaDeSaida> linhas)
    {
        var mensagem = $"Sincronização de {nomeDoRepositorio} concluída.";
        if (Buscar(linhas, ArquivosPublicados()) is { } publicados)
        {
            mensagem = $"Sincronização de {nomeDoRepositorio} concluída: {publicados.Groups[1].Value} arquivos publicados, {publicados.Groups[2].Value} atualizados.";
        }

        if (Buscar(linhas, HistoricoPendente()) is { } pendentes && pendentes.Groups[1].Value != "0")
        {
            mensagem += $" Ainda há {pendentes.Groups[1].Value} commits do histórico pendentes. Sincronize novamente.";
        }

        if (Buscar(linhas, ArquivosIgnorados()) is { } ignorados && ignorados.Groups[1].Value != "0")
        {
            mensagem += $" {ignorados.Groups[1].Value} arquivo(s) ignorado(s). Veja o 08_SECURITY_REPORT.txt.";
        }

        return new ResumoDaExecucao(SituacaoDaExecucao.Concluida, mensagem);
    }

    private static ResumoDaExecucao ResumirFalha(string nomeDoRepositorio, int? codigoDeSaida, IReadOnlyList<LinhaDeSaida> linhas)
    {
        var inicio = $"Sincronização de {nomeDoRepositorio} falhou com código {codigoDeSaida}.";
        var indice = Enumerable.Range(0, linhas.Count)
            .FirstOrDefault(candidata => linhas[candidata].DaSaidaDeErro && !string.IsNullOrWhiteSpace(linhas[candidata].Texto), -1);
        if (indice >= 0)
        {
            return new ResumoDaExecucao(SituacaoDaExecucao.Falhou, $"{inicio} {linhas[indice].Texto.Trim()}", indice + 1);
        }

        var ultima = linhas.LastOrDefault(linha => !string.IsNullOrWhiteSpace(linha.Texto));
        return new ResumoDaExecucao(
            SituacaoDaExecucao.Falhou,
            ultima is null ? $"{inicio} O script não produziu saída." : $"{inicio} Última mensagem: {ultima.Texto.Trim()}");
    }

    private static Match? Buscar(IReadOnlyList<LinhaDeSaida> linhas, Regex expressao) =>
        linhas.Select(linha => expressao.Match(linha.Texto)).FirstOrDefault(resultado => resultado.Success);

    [GeneratedRegex(@"Published files: (\d+); source mirrors updated: (\d+)")]
    private static partial Regex ArquivosPublicados();

    [GeneratedRegex(@"; pending: (\d+)")]
    private static partial Regex HistoricoPendente();

    [GeneratedRegex(@"other skipped: (\d+)")]
    private static partial Regex ArquivosIgnorados();
}
