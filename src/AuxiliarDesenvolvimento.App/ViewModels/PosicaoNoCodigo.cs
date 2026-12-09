namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed record PosicaoNoCodigo(int Linha, Func<bool> AindaValida, Func<bool>? PodeMoverFoco = null, (string IdDocumento, int? Versao)? VersaoDoTexto = null)
{
    public bool DeveMoverFoco() => AindaValida() && (PodeMoverFoco?.Invoke() ?? true);
}
