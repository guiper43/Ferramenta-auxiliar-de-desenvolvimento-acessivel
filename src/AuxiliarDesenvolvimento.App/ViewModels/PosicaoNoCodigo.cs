namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed record PosicaoNoCodigo(int Indice, Func<bool> AindaValida)
{
    public static PosicaoNoCodigo Fixa(int indice) => new(indice, () => true);
}
