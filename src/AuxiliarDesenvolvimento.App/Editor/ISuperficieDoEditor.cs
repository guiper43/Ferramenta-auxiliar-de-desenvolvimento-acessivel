namespace AuxiliarDesenvolvimento.App.Editor;

public sealed record TextoDoEditor(string IdDocumento, string Texto, int Versao);

public interface ISuperficieDoEditor
{
    void Carregar(string idDocumento, string texto, string linguagem, bool somenteLeitura, string rotulo);

    Task<TextoDoEditor?> ObterTextoAsync();

    void MarcarSalvo(string idDocumento, int versao);

    void BloquearEdicao(bool bloqueada);
}
