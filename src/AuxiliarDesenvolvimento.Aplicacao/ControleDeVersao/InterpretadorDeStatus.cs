using System.Globalization;

namespace AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;

public static class InterpretadorDeStatus
{
    private const int CamposAntesDoCaminhoComum = 8;
    private const int CamposAntesDoCaminhoRenomeado = 9;
    private const int CamposAntesDoCaminhoEmConflito = 10;

    public static SituacaoDoGit Interpretar(string saidaPorcelainV2)
    {
        string? branch = null;
        string? commit = null;
        string? upstream = null;
        var adiante = 0;
        var atras = 0;
        var preparadas = new List<AlteracaoNoGit>();
        var naoPreparadas = new List<AlteracaoNoGit>();
        var registros = saidaPorcelainV2.Split('\0');

        for (var indice = 0; indice < registros.Length; indice++)
        {
            var registro = registros[indice];
            if (registro.Length < 2)
            {
                continue;
            }

            switch (registro[0])
            {
                case '#':
                    InterpretarCabecalho(registro, ref branch, ref commit, ref upstream, ref adiante, ref atras);
                    break;
                case '1':
                    AdicionarComum(Campos(registro, CamposAntesDoCaminhoComum), null, preparadas, naoPreparadas);
                    break;
                case '2':
                    var anterior = indice + 1 < registros.Length ? registros[++indice] : null;
                    AdicionarComum(Campos(registro, CamposAntesDoCaminhoRenomeado), anterior, preparadas, naoPreparadas);
                    break;
                case 'u':
                    naoPreparadas.Add(new AlteracaoNoGit(Campos(registro, CamposAntesDoCaminhoEmConflito)[^1], TipoDeAlteracao.EmConflito, AreaDaAlteracao.NaoPreparada));
                    break;
                case '?' when registro.EndsWith('/'):
                    break;
                case '?':
                    naoPreparadas.Add(new AlteracaoNoGit(registro[2..], TipoDeAlteracao.NaoRastreado, AreaDaAlteracao.NaoPreparada));
                    break;
            }
        }

        return new SituacaoDoGit(branch, commit, upstream, adiante, atras, Ordenar(preparadas), Ordenar(naoPreparadas));
    }

    private static void InterpretarCabecalho(string registro, ref string? branch, ref string? commit, ref string? upstream, ref int adiante, ref int atras)
    {
        var partes = registro.Split(' ', 3);
        if (partes.Length < 3)
        {
            return;
        }

        var valor = partes[2];
        switch (partes[1])
        {
            case "branch.oid":
                commit = valor == "(initial)" ? null : valor;
                break;
            case "branch.head":
                branch = valor == "(detached)" ? null : valor;
                break;
            case "branch.upstream":
                upstream = valor;
                break;
            case "branch.ab":
                var contagens = valor.Split(' ');
                if (contagens.Length == 2)
                {
                    adiante = int.Parse(contagens[0].TrimStart('+'), CultureInfo.InvariantCulture);
                    atras = int.Parse(contagens[1].TrimStart('-'), CultureInfo.InvariantCulture);
                }

                break;
        }
    }

    private static string[] Campos(string registro, int camposAntesDoCaminho) => registro.Split(' ', camposAntesDoCaminho + 1);

    private static void AdicionarComum(string[] campos, string? caminhoAnterior, List<AlteracaoNoGit> preparadas, List<AlteracaoNoGit> naoPreparadas)
    {
        var estado = campos[1];
        var caminho = campos[^1];
        if (Tipo(estado[0]) is { } tipoNoIndice)
        {
            var anterior = tipoNoIndice is TipoDeAlteracao.Renomeado or TipoDeAlteracao.Copiado ? caminhoAnterior : null;
            preparadas.Add(new AlteracaoNoGit(caminho, tipoNoIndice, AreaDaAlteracao.Preparada, anterior));
        }

        if (Tipo(estado[1]) is { } tipoNaPasta)
        {
            naoPreparadas.Add(new AlteracaoNoGit(caminho, tipoNaPasta, AreaDaAlteracao.NaoPreparada));
        }
    }

    public static TipoDeAlteracao? Tipo(char codigo) => codigo switch
    {
        'M' => TipoDeAlteracao.Modificado,
        'A' => TipoDeAlteracao.Adicionado,
        'D' => TipoDeAlteracao.Excluido,
        'R' => TipoDeAlteracao.Renomeado,
        'C' => TipoDeAlteracao.Copiado,
        'T' => TipoDeAlteracao.TipoAlterado,
        _ => null,
    };

    private static List<AlteracaoNoGit> Ordenar(List<AlteracaoNoGit> alteracoes) =>
        alteracoes
            .OrderBy(alteracao => alteracao.Tipo == TipoDeAlteracao.EmConflito ? 0 : 1)
            .ThenBy(alteracao => alteracao.Caminho, StringComparer.OrdinalIgnoreCase)
            .ToList();
}
