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
    [property: JsonPropertyName("acao")] string? Acao = null,
    [property: JsonPropertyName("somenteLeitura")] bool? SomenteLeitura = null,
    [property: JsonPropertyName("rotulo")] string? Rotulo = null,
    [property: JsonPropertyName("pedido")] int? Pedido = null,
    [property: JsonPropertyName("versao")] int? Versao = null,
    [property: JsonPropertyName("linhas")] IReadOnlyList<int>? Linhas = null,
    [property: JsonPropertyName("focar")] bool? Focar = null,
    [property: JsonPropertyName("direcao")] string? Direcao = null,
    [property: JsonPropertyName("consulta")] int? Consulta = null,
    [property: JsonPropertyName("idDeclaracao")] int? IdDeclaracao = null,
    [property: JsonPropertyName("carga")] int? Carga = null);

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
    [property: JsonPropertyName("versaoMonaco")] string? VersaoMonaco = null,
    [property: JsonPropertyName("pedido")] int? Pedido = null,
    [property: JsonPropertyName("versao")] int? Versao = null,
    [property: JsonPropertyName("detalhe")] string? Detalhe = null,
    [property: JsonPropertyName("posicao")] int? Posicao = null,
    [property: JsonPropertyName("total")] int? Total = null,
    [property: JsonPropertyName("comInstrucao")] bool? ComInstrucao = null,
    [property: JsonPropertyName("focado")] bool? Focado = null,
    [property: JsonPropertyName("situacao")] string? Situacao = null,
    [property: JsonPropertyName("tipoDeclaracao")] string? TipoDeclaracao = null,
    [property: JsonPropertyName("nomeDeclaracao")] string? NomeDeclaracao = null,
    [property: JsonPropertyName("origemAtalho")] bool? OrigemAtalho = null,
    [property: JsonPropertyName("contexto")] string? Contexto = null,
    [property: JsonPropertyName("itens")] IReadOnlyList<DeclaracaoJava>? Itens = null,
    [property: JsonPropertyName("idAtual")] int? IdAtual = null,
    [property: JsonPropertyName("parcial")] bool? Parcial = null);

public sealed record ResultadoValidacaoMensagem(
    bool Valida,
    MensagemDoEditor? Mensagem,
    string? MotivoRejeicao);

public static class ProtocoloDaPonte
{
    public const string HostVirtual = "editor.prototipo.local";
    public const string OrigemPermitida = "https://editor.prototipo.local";
    public const int LimiteMensagemEmBytes = 32 * 1024 * 1024;

    private static readonly HashSet<string> TiposPermitidosDoEditor = new(StringComparer.Ordinal)
    {
        "editorPronto",
        "conteudoAlterado",
        "posicaoAlterada",
        "modoTabAlterado",
        "atalhoReservado",
        "metricaRegistrada",
        "saidaDeFocoSolicitada",
        "documentoCarregado",
        "textoAtual",
        "sugestaoFocada",
        "sugestaoAceita",
        "focoAlterado",
        "navegacaoDeclaracao",
        "estruturaJava",
    };

    private static readonly HashSet<string> AtalhosPermitidos = new(StringComparer.Ordinal)
    {
        "Ctrl+O",
        "Ctrl+S",
        "Ctrl+G",
        "Ctrl+L",
        "Ctrl+F12",
        "Ctrl+J",
        "Ctrl+F4",
        "Ctrl+Shift+W",
        "Ctrl+Shift+E",
        "Alt+1",
        "Alt+2",
        "Alt+3",
        "Alt+4",
        "Alt+M",
        "Ctrl+Tab",
        "Ctrl+Shift+Tab",
        "F5",
        "Shift+F5",
        "F6",
        "F9",
        "Shift+F9",
        "Shift+F10",
        "Ctrl+F2",
        "F10",
        "F11",
        "Shift+F11",
    };

    private static readonly HashSet<string> SituacoesDeNavegacaoPermitidas = new(StringComparer.Ordinal)
    {
        "encontrada",
        "semAnterior",
        "semProxima",
        "semDeclaracoes",
        "semDeclaracoesComErro",
        "analisando",
        "indisponivel",
        "linguagemNaoSuportada",
    };

    private static readonly HashSet<string> TiposDeDeclaracaoPermitidos = new(StringComparer.Ordinal)
    {
        "Classe",
        "Interface",
        "Enum",
        "Record",
        "Anotação",
        "Construtor",
        "Método",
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
            && (string.IsNullOrWhiteSpace(idDocumentoAtivo) || !string.Equals(mensagem.IdDocumento, idDocumentoAtivo, StringComparison.Ordinal)))
        {
            return new ResultadoValidacaoMensagem(false, null, "Mensagem ignorada por não pertencer ao documento ativo.");
        }

        if (ExigeVersao(mensagem.Tipo) && mensagem.Versao is null)
        {
            return new ResultadoValidacaoMensagem(false, null, $"Mensagem '{mensagem.Tipo}' sem versão do documento.");
        }

        if (string.Equals(mensagem.Tipo, "textoAtual", StringComparison.Ordinal) && (mensagem.Pedido is null || mensagem.Texto is null))
        {
            return new ResultadoValidacaoMensagem(false, null, "Resposta de texto sem pedido ou sem texto.");
        }

        if (mensagem.Tipo is "sugestaoFocada" or "sugestaoAceita" && string.IsNullOrWhiteSpace(mensagem.Texto))
        {
            return new ResultadoValidacaoMensagem(false, null, "Sugestão sem texto.");
        }

        if (string.Equals(mensagem.Tipo, "sugestaoFocada", StringComparison.Ordinal)
            && (mensagem.Posicao is not { } posicao || mensagem.Total is not { } total || posicao < 1 || total < posicao))
        {
            return new ResultadoValidacaoMensagem(false, null, "Sugestão com posição inválida.");
        }

        if (string.Equals(mensagem.Tipo, "focoAlterado", StringComparison.Ordinal) && mensagem.Focado is null)
        {
            return new ResultadoValidacaoMensagem(false, null, "Mudança de foco sem estado.");
        }

        if (string.Equals(mensagem.Tipo, "navegacaoDeclaracao", StringComparison.Ordinal)
            && !NavegacaoDeDeclaracaoValida(mensagem))
        {
            return new ResultadoValidacaoMensagem(false, null, "Mensagem de navegação entre declarações inválida.");
        }

        if (string.Equals(mensagem.Tipo, "atalhoReservado", StringComparison.Ordinal)
            && (string.IsNullOrWhiteSpace(mensagem.Atalho) || !AtalhosPermitidos.Contains(mensagem.Atalho)))
        {
            return new ResultadoValidacaoMensagem(false, null, $"Atalho não permitido na ponte: '{mensagem.Atalho ?? "(nulo)"}'.");
        }

        if (mensagem.Contexto?.Length > 1000 || (mensagem.Tipo == "estruturaJava" && !EstruturaValida(mensagem)))
        {
            return new ResultadoValidacaoMensagem(false, null, "Resposta de estrutura Java inválida.");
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

    private static bool NavegacaoDeDeclaracaoValida(MensagemDoEditor mensagem)
    {
        if (mensagem.Pedido is not >= 1
            || mensagem.Revisao is not >= 1
            || string.IsNullOrWhiteSpace(mensagem.Situacao)
            || !SituacoesDeNavegacaoPermitidas.Contains(mensagem.Situacao))
        {
            return false;
        }

        if (!string.Equals(mensagem.Situacao, "encontrada", StringComparison.Ordinal))
        {
            return true;
        }

        return !string.IsNullOrWhiteSpace(mensagem.TipoDeclaracao)
            && TiposDeDeclaracaoPermitidos.Contains(mensagem.TipoDeclaracao)
            && !string.IsNullOrWhiteSpace(mensagem.NomeDeclaracao)
            && mensagem.Linha is >= 1;
    }

    private static bool EstruturaValida(MensagemDoEditor mensagem) =>
        mensagem.Pedido is >= 1 && mensagem.Revisao is >= 1 && mensagem.Versao is >= 1
        && mensagem.Situacao is "pronta" or "indisponivel" or "linguagemNaoSuportada"
        && mensagem.Itens is { Count: <= 200 } itens && mensagem.Total >= itens.Count
        && itens.All(item => item is not null && item.Id > 0 && item.Linha > 0 && item.Coluna > 0
            && !string.IsNullOrWhiteSpace(item.Assinatura) && item.Caminho is not null
            && item.Assinatura.Length <= DeclaracaoJava.LimiteDoTrechoAnunciado
            && item.Caminho.Length <= DeclaracaoJava.LimiteDoTrechoAnunciado
            && TiposDeDeclaracaoPermitidos.Contains(item.Tipo));

    private static bool ExigeDocumentoAtivo(string tipo) =>
        tipo is "conteudoAlterado" or "posicaoAlterada" or "documentoCarregado" or "textoAtual" or "sugestaoFocada" or "sugestaoAceita" or "navegacaoDeclaracao" or "estruturaJava";

    private static bool ExigeVersao(string tipo) =>
        tipo is "conteudoAlterado" or "documentoCarregado" or "textoAtual" or "navegacaoDeclaracao" or "estruturaJava";
}
