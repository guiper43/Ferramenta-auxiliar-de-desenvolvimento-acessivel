namespace AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;

public enum TipoDeAlteracao
{
    Modificado,
    Adicionado,
    Excluido,
    Renomeado,
    Copiado,
    TipoAlterado,
    NaoRastreado,
    EmConflito,
}

public enum AreaDaAlteracao
{
    Preparada,
    NaoPreparada,
}

public sealed record AlteracaoNoGit(string Caminho, TipoDeAlteracao Tipo, AreaDaAlteracao Area, string? CaminhoAnterior = null)
{
    public string Nome => Caminho[(Caminho.LastIndexOf('/') + 1)..];

    public string Pasta => Caminho.LastIndexOf('/') is var indice and > 0 ? Caminho[..indice] : string.Empty;

    public string DescricaoDoTipo => Tipo switch
    {
        TipoDeAlteracao.Modificado => "modificado",
        TipoDeAlteracao.Adicionado => "adicionado",
        TipoDeAlteracao.Excluido => "excluído",
        TipoDeAlteracao.Renomeado => $"renomeado de {CaminhoAnterior}",
        TipoDeAlteracao.Copiado => $"copiado de {CaminhoAnterior}",
        TipoDeAlteracao.TipoAlterado => "tipo alterado",
        TipoDeAlteracao.NaoRastreado => "não rastreado",
        _ => "em conflito",
    };

    public string DescricaoAcessivel => $"{Nome}, {DescricaoDoTipo}, {(Pasta.Length == 0 ? "na raiz" : $"em {Pasta}")}";

    public bool ExisteNaPasta => Tipo != TipoDeAlteracao.Excluido;
}

public sealed record SituacaoDoGit(
    string? Branch,
    string? Commit,
    string? Upstream,
    int Adiante,
    int Atras,
    IReadOnlyList<AlteracaoNoGit> Preparadas,
    IReadOnlyList<AlteracaoNoGit> NaoPreparadas)
{
    public bool SemCommits => Commit is null;

    public string? CommitAbreviado => Commit?[..Math.Min(7, Commit.Length)];

    public bool TemConflitos => NaoPreparadas.Any(alteracao => alteracao.Tipo == TipoDeAlteracao.EmConflito);

    public string DescricaoDaBranch
    {
        get
        {
            if (Branch is null)
            {
                return $"Nenhuma branch ativa: HEAD destacado no commit {CommitAbreviado}.";
            }

            if (SemCommits)
            {
                return $"Branch {Branch}, ainda sem commits.";
            }

            if (Upstream is null)
            {
                return $"Branch {Branch}, sem branch remota. Enviar publica a branch em origin.";
            }

            return (Adiante, Atras) switch
            {
                (0, 0) => $"Branch {Branch}, sincronizada com {Upstream}.",
                (_, 0) => $"Branch {Branch}, {Commits(Adiante)} a enviar para {Upstream}.",
                (0, _) => $"Branch {Branch}, {Commits(Atras)} a receber de {Upstream}.",
                _ => $"Branch {Branch}, {Commits(Adiante)} a enviar e {Commits(Atras)} a receber de {Upstream}.",
            };
        }
    }

    public string ResumoDasAlteracoes => (Preparadas.Count, NaoPreparadas.Count) switch
    {
        (0, 0) => "Nenhuma alteração.",
        (0, var naoPreparadas) => $"{Alteracoes(naoPreparadas)}, nenhuma preparada.",
        (var preparadas, 0) => $"{Alteracoes(preparadas)} preparada{(preparadas == 1 ? string.Empty : "s")} para o commit.",
        var (preparadas, naoPreparadas) => $"{Alteracoes(naoPreparadas)} e {preparadas} preparada{(preparadas == 1 ? string.Empty : "s")} para o commit.",
    };

    private static string Commits(int quantidade) => quantidade == 1 ? "1 commit" : $"{quantidade} commits";

    private static string Alteracoes(int quantidade) => quantidade == 1 ? "1 alteração" : $"{quantidade} alterações";
}
