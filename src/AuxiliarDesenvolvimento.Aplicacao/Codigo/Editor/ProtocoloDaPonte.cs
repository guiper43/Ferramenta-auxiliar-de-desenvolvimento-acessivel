using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

public sealed record MensagemParaEditor(
    [property: JsonPropertyName("tipo")] string Tipo,
    [property: JsonPropertyName("idDocumento")] string? IdDocumento = null,
    [property: JsonPropertyName("linguagem")] string? Linguagem = null,
    [property: JsonPropertyName("texto")] string? Texto = null,
    [property: JsonPropertyName("tabMoveFoco")] bool? TabMoveFoco = null,
    [property: JsonPropertyName("linha")] int? Linha = null,
    [property: JsonPropertyName("substituir")] bool? Substituir = null,
    [property: JsonPropertyName("acao")] string? Acao = null);

public sealed record MensagemDoEditor(
    [property: JsonPropertyName("tipo")] string Tipo,
    [property: JsonPropertyName("idDocumento")] string? IdDocumento = null,
    [property: JsonPropertyName("revisao")] int? Revisao = null,
    [property: JsonPropertyName("texto")] string? Texto = null,
    [property: JsonPropertyName("modificado")] bool? Modificado = null,
    [property: JsonPropertyName("comprimentoEmCaracteres")] int? ComprimentoEmCaracteres = null,
    [property: JsonPropertyName("linha")] int? Linha = null,
    [property: JsonPropertyName("coluna")] int? Coluna = null,
    [property: JsonPropertyName("tamanhoSelecao")] int? TamanhoSelecao = null,
    [property: JsonPropertyName("totalLinhas")] int? TotalLinhas = null,
    [property: JsonPropertyName("textoLinha")] string? TextoLinha = null,
    [property: JsonPropertyName("tabMoveFoco")] bool? TabMoveFoco = null,
    [property: JsonPropertyName("atalho")] string? Atalho = null,
    [property: JsonPropertyName("operacao")] string? Operacao = null,
    [property: JsonPropertyName("duracaoMs")] double? DuracaoMs = null,
    [property: JsonPropertyName("versaoMonaco")] string? VersaoMonaco = null);

public sealed record ResultadoValidacaoMensagem(
    bool Valida,
    MensagemDoEditor? Mensagem,
    string? MotivoRejeicao);

public static class ProtocoloDaPonte
{
    public const string HostVirtual = "editor.prototipo.local";
    public const string OrigemPermitida = "https://editor.prototipo.local";
    public const int LimiteMensagemEmBytes = 10 * 1024 * 1024;

    private static readonly HashSet<string> TiposPermitidosDoEditor = new(StringComparer.Ordinal)
    {
        "editorPronto",
        "conteudoAlterado",
        "posicaoAlterada",
        "modoTabAlterado",
        "atalhoReservado",
        "metricaRegistrada",
        "saidaDeFocoSolicitada",
    };

    private static readonly HashSet<string> AtalhosPermitidos = new(StringComparer.Ordinal)
    {
        "Ctrl+P",
        "Ctrl+S",
        "Ctrl+G",
        "Ctrl+L",
        "Ctrl+Tab",
        "Ctrl+Shift+Tab",
        "F9",
    };

    private static readonly JsonSerializerOptions OpcoesJson = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = false,
    };

    public static string SerializarParaEditor(MensagemParaEditor mensagem) =>
        JsonSerializer.Serialize(mensagem, OpcoesJson);

    public static ResultadoValidacaoMensagem ValidarRecebida(
        string? origem,
        string? jsonBruto,
        string? idDocumentoAtivo)
    {
        if (!OrigemEhPermitida(origem))
        {
            return new ResultadoValidacaoMensagem(false, null, $"Origem não autorizada: '{origem ?? "(nula)"}'.");
        }

        if (string.IsNullOrWhiteSpace(jsonBruto))
        {
            return new ResultadoValidacaoMensagem(false, null, "Mensagem vazia.");
        }

        if (Encoding.UTF8.GetByteCount(jsonBruto) > LimiteMensagemEmBytes)
        {
            return new ResultadoValidacaoMensagem(false, null, "Mensagem excede o limite de tamanho permitido.");
        }

        MensagemDoEditor? mensagem;
        try
        {
            mensagem = JsonSerializer.Deserialize<MensagemDoEditor>(jsonBruto, OpcoesJson);
        }
        catch (JsonException)
        {
            return new ResultadoValidacaoMensagem(false, null, "JSON inválido na mensagem da ponte.");
        }

        if (mensagem is null || string.IsNullOrWhiteSpace(mensagem.Tipo))
        {
            return new ResultadoValidacaoMensagem(false, null, "Tipo de mensagem ausente.");
        }

        if (!TiposPermitidosDoEditor.Contains(mensagem.Tipo))
        {
            return new ResultadoValidacaoMensagem(false, null, $"Tipo de mensagem não permitido: '{mensagem.Tipo}'.");
        }

        if (ExigeDocumentoAtivo(mensagem.Tipo)
            && !string.IsNullOrWhiteSpace(idDocumentoAtivo)
            && !string.Equals(mensagem.IdDocumento, idDocumentoAtivo, StringComparison.Ordinal))
        {
            return new ResultadoValidacaoMensagem(false, null, "Mensagem ignorada por pertencer a um documento anterior.");
        }

        if (string.Equals(mensagem.Tipo, "atalhoReservado", StringComparison.Ordinal)
            && (string.IsNullOrWhiteSpace(mensagem.Atalho) || !AtalhosPermitidos.Contains(mensagem.Atalho)))
        {
            return new ResultadoValidacaoMensagem(false, null, $"Atalho não permitido na ponte: '{mensagem.Atalho ?? "(nulo)"}'.");
        }

        return new ResultadoValidacaoMensagem(true, mensagem, null);
    }

    public static bool OrigemEhPermitida(string? origem)
    {
        if (string.IsNullOrWhiteSpace(origem) || !Uri.TryCreate(origem, UriKind.Absolute, out var uri))
        {
            return false;
        }

        return string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            && string.Equals(uri.Host, HostVirtual, StringComparison.OrdinalIgnoreCase)
            && uri.IsDefaultPort;
    }

    private static bool ExigeDocumentoAtivo(string tipo) =>
        string.Equals(tipo, "conteudoAlterado", StringComparison.Ordinal)
        || string.Equals(tipo, "posicaoAlterada", StringComparison.Ordinal);
}
