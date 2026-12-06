using AuxiliarDesenvolvimento.Aplicacao.Codigo;

namespace AuxiliarDesenvolvimento.Infraestrutura.Arquivos;

public sealed class LeitorDeCodigoNoDisco : ILeitorDeCodigo
{
    public const int TamanhoMaximoEmBytes = LeituraDeTexto.TamanhoMaximoEmBytes;

    public async Task<string> LerAsync(string caminho, CancellationToken cancelamento = default) =>
        LeituraDeTexto.Decodificar(await LeituraDeTexto.LerBytesAsync(caminho, cancelamento)).Texto;
}
