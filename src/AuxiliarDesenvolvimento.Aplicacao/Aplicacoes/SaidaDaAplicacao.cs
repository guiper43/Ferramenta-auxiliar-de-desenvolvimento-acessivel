using System.Globalization;
using System.Text.RegularExpressions;
using AuxiliarDesenvolvimento.Aplicacao.Execucoes;

namespace AuxiliarDesenvolvimento.Aplicacao.Aplicacoes;

public abstract record EventoDaAplicacao;

public sealed record PerfisAtivos(IReadOnlyList<string> Perfis, bool PorPadrao) : EventoDaAplicacao;

public sealed record DepuradorAguardando(int Porta) : EventoDaAplicacao;

public sealed record PortaHttpAberta(int Porta) : EventoDaAplicacao;

public sealed record AplicacaoIniciada(string Classe, double Segundos) : EventoDaAplicacao;

public sealed record AplicacaoNaoIniciou : EventoDaAplicacao;

public sealed record PortaDeDepuracaoOcupada : EventoDaAplicacao;

public static partial class SaidaDaAplicacao
{
    private const int LimiteDaDescricao = 300;

    public static EventoDaAplicacao? Ler(string linha)
    {
        if (PerfisDefinidos().Match(linha) is { Success: true } definidos)
        {
            return new PerfisAtivos(Separar(definidos.Groups[1].Value), PorPadrao: false);
        }

        if (PerfisPadrao().Match(linha) is { Success: true } padrao)
        {
            return new PerfisAtivos(Separar(padrao.Groups[1].Value), PorPadrao: true);
        }

        if (Escutando().Match(linha) is { Success: true } escutando)
        {
            return new DepuradorAguardando(int.Parse(escutando.Groups[1].Value, CultureInfo.InvariantCulture));
        }

        if (ServidorWeb().Match(linha) is { Success: true } servidor)
        {
            return new PortaHttpAberta(int.Parse(servidor.Groups[1].Value, CultureInfo.InvariantCulture));
        }

        if (Iniciada().Match(linha) is { Success: true } iniciada &&
            double.TryParse(iniciada.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var segundos))
        {
            return new AplicacaoIniciada(iniciada.Groups[1].Value, segundos);
        }

        if (linha.Contains("APPLICATION FAILED TO START", StringComparison.Ordinal))
        {
            return new AplicacaoNaoIniciou();
        }

        return linha.Contains("transport error 202", StringComparison.Ordinal) && linha.Contains("bind failed", StringComparison.Ordinal)
            ? new PortaDeDepuracaoOcupada()
            : null;
    }

    public static string DescreverPerfis(PerfisAtivos ativos)
    {
        var lista = string.Join(", ", ativos.Perfis);
        if (ativos.PorPadrao)
        {
            return ativos.Perfis.Count == 1 && ativos.Perfis[0] == "default"
                ? "Nenhum perfil ativo; a aplicação usa o perfil default."
                : $"Nenhum perfil ativo; a aplicação usa os perfis padrão: {lista}.";
        }

        return ativos.Perfis.Count == 1 ? $"Perfil ativo: {lista}." : $"Perfis ativos: {lista}.";
    }

    public static string DescreverInicio(AplicacaoIniciada iniciada, int? portaHttp) =>
        $"Aplicação iniciada em {iniciada.Segundos.ToString("0.#", CultureInfo.GetCultureInfo("pt-BR"))} segundos" +
        (portaHttp is { } porta ? $", na porta {porta}." : ".");

    public static ResumoDaExecucao Interpretar(string nome, string descricao, ResultadoDoProcesso resultado, IReadOnlyList<LinhaDeSaida> linhas, int portaDeDepuracao)
    {
        switch (resultado.Termino)
        {
            case TerminoDoProcesso.FalhaAoIniciar:
                return new ResumoDaExecucao(SituacaoDaExecucao.FalhaAoIniciar, $"Não foi possível iniciar a {descricao} de {nome}: {resultado.MotivoDaFalhaAoIniciar}");
            case TerminoDoProcesso.Cancelado:
                return new ResumoDaExecucao(SituacaoDaExecucao.Cancelada, $"A aplicação {nome} foi parada.");
        }

        if (resultado.CodigoDeSaida == 0)
        {
            return new ResumoDaExecucao(SituacaoDaExecucao.Concluida, $"A aplicação {nome} foi encerrada.");
        }

        if (linhas.Any(linha => Ler(linha.Texto) is PortaDeDepuracaoOcupada))
        {
            return new ResumoDaExecucao(SituacaoDaExecucao.Falhou, $"A aplicação {nome} não iniciou: a porta de depuração {portaDeDepuracao} já está em uso. Pare o outro processo ou troque a porta na aba Debug.");
        }

        if (DescricaoDaFalha(linhas) is { } motivo)
        {
            return new ResumoDaExecucao(SituacaoDaExecucao.Falhou, $"A aplicação {nome} não iniciou: {motivo}");
        }

        return InterpretadorDeBuild.Interpretar($"{descricao} de {nome}", resultado, linhas);
    }

    private static string? DescricaoDaFalha(IReadOnlyList<LinhaDeSaida> linhas)
    {
        var banner = -1;
        for (var indice = 0; indice < linhas.Count; indice++)
        {
            if (linhas[indice].Texto.Contains("APPLICATION FAILED TO START", StringComparison.Ordinal))
            {
                banner = indice;
            }
        }

        if (banner < 0)
        {
            return null;
        }

        var partes = new List<string>();
        var lendo = false;
        for (var indice = banner + 1; indice < linhas.Count; indice++)
        {
            var texto = linhas[indice].Texto.Trim();
            if (texto.StartsWith("Description:", StringComparison.Ordinal))
            {
                lendo = true;
                continue;
            }

            if (texto.StartsWith("Action:", StringComparison.Ordinal))
            {
                break;
            }

            if (lendo && texto.Length > 0)
            {
                partes.Add(texto);
            }
        }

        if (partes.Count == 0)
        {
            return "o Spring informou APPLICATION FAILED TO START. Veja a saída da aplicação.";
        }

        var descricao = string.Join(" ", partes);
        return descricao.Length <= LimiteDaDescricao ? descricao : $"{descricao[..LimiteDaDescricao]}…";
    }

    private static IReadOnlyList<string> Separar(string lista) =>
        [.. lista.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(perfil => perfil.Trim('"'))];

    [GeneratedRegex(@"The following (?:\d+ )?profiles? (?:is|are) active: (.+?)\s*\z")]
    private static partial Regex PerfisDefinidos();

    [GeneratedRegex(@"No active profile set, falling back to (?:\d+ )?default profiles?: (.+?)\s*\z")]
    private static partial Regex PerfisPadrao();

    [GeneratedRegex(@"Listening for transport dt_socket at address: (?:[^:\s]+:)?(\d+)")]
    private static partial Regex Escutando();

    [GeneratedRegex(@"(?:Tomcat|Netty|Jetty|Undertow) started on port(?:\(s\))?:? (\d+)")]
    private static partial Regex ServidorWeb();

    [GeneratedRegex(@"Started (\S+) in ([\d.]+) seconds")]
    private static partial Regex Iniciada();
}
