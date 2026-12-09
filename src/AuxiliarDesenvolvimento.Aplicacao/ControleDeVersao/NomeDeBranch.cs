namespace AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;

public static class NomeDeBranch
{
    private const string CaracteresProibidos = " ~^:?*[\\";

    public static string? Validar(string nome, IEnumerable<string> existentes)
    {
        if (nome.Length == 0)
        {
            return "Escreva o nome da branch.";
        }

        if (!EhValido(nome))
        {
            return $"\"{nome}\" não é um nome válido de branch. Use letras, números, hífen, sublinhado e barra, sem espaços, sem começar com hífen ou ponto e sem terminar com barra ou ponto.";
        }

        return existentes.Contains(nome, StringComparer.OrdinalIgnoreCase) ? $"Já existe uma branch chamada {nome}." : null;
    }

    private static bool EhValido(string nome) =>
        nome != "@"
        && !nome.StartsWith('-')
        && !nome.StartsWith('/')
        && !nome.EndsWith('/')
        && !nome.EndsWith('.')
        && !nome.Contains("..", StringComparison.Ordinal)
        && !nome.Contains("//", StringComparison.Ordinal)
        && !nome.Contains("@{", StringComparison.Ordinal)
        && !nome.Any(caractere => char.IsControl(caractere) || CaracteresProibidos.Contains(caractere))
        && nome.Split('/').All(parte => !parte.StartsWith('.') && !parte.EndsWith(".lock", StringComparison.Ordinal));
}
