namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed class AmbienteDoRepositorio(Guid idDoRepositorio)
{
    public Guid IdDoRepositorio { get; } = idDoRepositorio;

    public bool Fechando { get; set; }
}
