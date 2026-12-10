namespace AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;

public sealed record CommitDoHistorico(string Hash, string Resumo, string Autor, DateTimeOffset Data, int TotalDePais, IReadOnlyList<string> Referencias)
{
    public string HashAbreviado => Hash.Length > 7 ? Hash[..7] : Hash;

    public bool EhMerge => TotalDePais > 1;

    public string Descricao
    {
        get
        {
            var referencias = Referencias.Count == 0 ? string.Empty : $", {string.Join(", ", Referencias)}";
            var merge = EhMerge ? ", merge" : string.Empty;
            return $"{Resumo}, {Autor}, {Data.ToLocalTime():dd/MM/yyyy HH:mm}, {HashAbreviado}{merge}{referencias}";
        }
    }
}

public sealed record BranchDoGit(string Nome, bool Remota, bool Atual, string? Upstream)
{
    public string NomeLocal => Remota && Nome.IndexOf('/') is var barra and > 0 ? Nome[(barra + 1)..] : Nome;

    public string Descricao
    {
        get
        {
            if (Remota)
            {
                return $"{Nome}, remota";
            }

            var atual = Atual ? ", atual" : string.Empty;
            var upstream = Upstream is null ? ", sem branch remota" : $", segue {Upstream}";
            return $"{Nome}{atual}{upstream}";
        }
    }
}

public sealed record DetalhesDoCommit(string Hash, string Mensagem, string Autor, DateTimeOffset Data, IReadOnlyList<AlteracaoNoGit> Arquivos);

public enum OperacaoInterrompida
{
    Nenhuma,
    Merge,
    Revert,
}
