namespace AuxiliarDesenvolvimento.App.Editor;

public sealed record TextoDoEditor(string IdDocumento, string Texto, int Versao);

public sealed record PosicaoNoAtalho(string? IdDocumento, int? Versao, int Linha, int Coluna, int TotalDeLinhas, string TextoDaLinha);

public interface ISuperficieDoEditor
{
    void Carregar(string idDocumento, string texto, string linguagem, bool somenteLeitura, string rotulo);

    void Esvaziar(string mensagem);

    Task<TextoDoEditor?> ObterTextoAsync();

    void MarcarSalvo(string idDocumento, int versao);

    void BloquearEdicao(bool bloqueada);
}
