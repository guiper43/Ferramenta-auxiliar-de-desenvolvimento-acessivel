namespace AuxiliarDesenvolvimento.Aplicacao.Repositorios;

public interface IClonadorDeRepositorio
{
    Task ClonarAsync(PedidoDeClonagem pedido, CancellationToken cancelamento = default);
}
