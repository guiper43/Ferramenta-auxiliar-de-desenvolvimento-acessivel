using System.Globalization;

namespace AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;

public static class InterpretadorDeHistorico
{
    public const char SeparadorDeCampos = '\u001f';
    public const char SeparadorDeRegistros = '\u001e';
    public const string FormatoDoLog = "%H%x1f%P%x1f%an%x1f%aI%x1f%D%x1f%s%x1e";
    public const string FormatoDasBranches = "%(refname)%1f%(refname:short)%1f%(upstream:short)%1f%(HEAD)";

    public static IReadOnlyList<CommitDoHistorico> Commits(string saida) =>
        [.. saida.Split(SeparadorDeRegistros, StringSplitOptions.RemoveEmptyEntries)
            .Select(registro => registro.Trim('\n', '\r').Split(SeparadorDeCampos))
            .Where(campos => campos.Length >= 6)
            .Select(campos => new CommitDoHistorico(
                campos[0],
                campos[5],
                campos[2],
                DateTimeOffset.Parse(campos[3], CultureInfo.InvariantCulture),
                campos[1].Split(' ', StringSplitOptions.RemoveEmptyEntries).Length,
                Referencias(campos[4])))];

    public static IReadOnlyList<BranchDoGit> Branches(string saida) =>
        [.. saida.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(linha => linha.Split(SeparadorDeCampos))
            .Where(campos => campos.Length >= 4 && !(campos[0].StartsWith("refs/remotes/", StringComparison.Ordinal) && campos[0].EndsWith("/HEAD", StringComparison.Ordinal)))
            .Select(campos => new BranchDoGit(
                campos[1],
                campos[0].StartsWith("refs/remotes/", StringComparison.Ordinal),
                campos[3] == "*",
                campos[2].Length == 0 ? null : campos[2]))
            .OrderBy(branch => branch.Remota)
            .ThenByDescending(branch => branch.Atual)
            .ThenBy(branch => branch.Nome, StringComparer.OrdinalIgnoreCase)];

    public static IReadOnlyList<AlteracaoNoGit> Arquivos(string saidaDoDiffTree)
    {
        var partes = saidaDoDiffTree.Split('\0', StringSplitOptions.RemoveEmptyEntries);
        var arquivos = new List<AlteracaoNoGit>();
        for (var indice = 0; indice < partes.Length; indice++)
        {
            var codigo = partes[indice].Trim();
            if (codigo.Length == 0 || InterpretadorDeStatus.Tipo(codigo[0]) is not { } tipo || indice + 1 >= partes.Length)
            {
                continue;
            }

            if (tipo is TipoDeAlteracao.Renomeado or TipoDeAlteracao.Copiado && indice + 2 < partes.Length)
            {
                arquivos.Add(new AlteracaoNoGit(partes[indice + 2], tipo, AreaDaAlteracao.Preparada, partes[indice + 1]));
                indice += 2;
            }
            else
            {
                arquivos.Add(new AlteracaoNoGit(partes[indice + 1], tipo, AreaDaAlteracao.Preparada));
                indice++;
            }
        }

        return arquivos;
    }

    private static IReadOnlyList<string> Referencias(string decoracao) =>
        [.. decoracao.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(referencia => referencia.StartsWith("HEAD -> ", StringComparison.Ordinal)
                ? $"atual, {referencia["HEAD -> ".Length..]}"
                : referencia == "HEAD" ? "atual" : referencia.StartsWith("tag: ", StringComparison.Ordinal) ? $"tag {referencia[5..]}" : referencia)];
}
