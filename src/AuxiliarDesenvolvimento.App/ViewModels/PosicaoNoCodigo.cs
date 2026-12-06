namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed record PosicaoNoCodigo(int Indice, Func<bool> AindaValida, Func<bool>? PodeMoverFoco = null)
{
    public static PosicaoNoCodigo Fixa(int indice) => new(indice, () => true);

    public bool DeveMoverFoco() => AindaValida() && (PodeMoverFoco?.Invoke() ?? true);
}
