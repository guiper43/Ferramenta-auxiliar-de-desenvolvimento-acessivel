namespace AuxiliarDesenvolvimento.Aplicacao;

public sealed record Resultado(bool Sucesso, string Mensagem)
{
    public static Resultado Ok(string mensagem) => new(true, mensagem);

    public static Resultado Falha(string mensagem) => new(false, mensagem);
}

public sealed record Resultado<T>(bool Sucesso, T? Valor, string Mensagem)
{
    public static Resultado<T> Ok(T valor, string mensagem) => new(true, valor, mensagem);

    public static Resultado<T> Falha(string mensagem, T? valor = default) => new(false, valor, mensagem);
}
