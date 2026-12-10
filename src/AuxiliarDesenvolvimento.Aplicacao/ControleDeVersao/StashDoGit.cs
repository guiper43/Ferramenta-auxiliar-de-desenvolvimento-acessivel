namespace AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;

public sealed record StashDoGit(string Referencia, string Hash, string Mensagem)
{
    public string Descricao => $"{Referencia}: {Mensagem}";
}
