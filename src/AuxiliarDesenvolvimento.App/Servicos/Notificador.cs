using CommunityToolkit.Mvvm.ComponentModel;

namespace AuxiliarDesenvolvimento.App.Servicos;

public sealed partial class Notificador(IAnunciador anunciador) : ObservableObject
{
    [ObservableProperty]
    private string ultimoStatus = string.Empty;

    public void Informar(string mensagem)
    {
        UltimoStatus = mensagem;
        anunciador.Anunciar(mensagem);
    }
}
