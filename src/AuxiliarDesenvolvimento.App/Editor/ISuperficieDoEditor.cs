namespace AuxiliarDesenvolvimento.App.Editor;

public sealed record TextoDoEditor(string IdDocumento, string Texto, int Versao);

public sealed record PosicaoNoAtalho(string? IdDocumento, int? Versao, int Linha, int Coluna, int TotalDeLinhas, string TextoDaLinha, string? Contexto = null);

public readonly record struct VinculoDeCarga(string IdDocumento, int Carga);

public sealed record ResultadoDeNavegacaoDeDeclaracao(
    string IdDocumento,
    int Versao,
    int Revisao,
    int Pedido,
    string Situacao,
    string? TipoDeclaracao,
    string? NomeDeclaracao,
    int? Linha);

public interface ISuperficieDoEditor
{
    void Carregar(string idDocumento, string texto, string linguagem, bool somenteLeitura, string rotulo);

    void Esvaziar(string mensagem);

    Task<TextoDoEditor?> ObterTextoAsync();

    void MarcarSalvo(string idDocumento, int versao);

    void BloquearEdicao(bool bloqueada);

    void NavegarDeclaracao(string direcao, bool focar)
    {
    }
}
