using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Infraestrutura.Git;

public sealed partial class GitCli : IClonadorDeRepositorio
{
    public async Task ClonarAsync(PedidoDeClonagem pedido, CancellationToken cancelamento = default)
    {
        cancelamento.ThrowIfCancellationRequested();
        var validacao = PedidoDeClonagem.Criar(pedido.Endereco, pedido.Destino);
        if (!validacao.Sucesso)
        {
            throw new FalhaDeOperacaoException(validacao.Mensagem);
        }
        pedido = validacao.Valor!;
        if (Directory.Exists(pedido.Destino) || File.Exists(pedido.Destino))
        {
            throw new FalhaDeOperacaoException("A pasta de destino já existe. Escolha uma nova pasta; nenhum arquivo foi substituído.");
        }
        var pai = Path.GetDirectoryName(pedido.Destino)!;
        if (!Directory.Exists(pai))
        {
            throw new FalhaDeOperacaoException("A pasta que receberá o repositório não existe. Escolha uma pasta existente e informe o nome da nova subpasta.");
        }

        var resultado = await ExecutarAsync(pai, null, TimeSpan.FromMinutes(30), subirAoRepositorioAcima: true,
            cancelamento, "clone", "--", pedido.Endereco, pedido.Destino);
        GarantirSucesso(resultado, "clonar o repositório");
    }
}
