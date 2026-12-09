using System.Text;

namespace AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

public sealed record ExemploDeCodigo(
    string Id,
    string Titulo,
    string NomeDoArquivo,
    string Linguagem,
    string Descricao,
    Func<string> GerarConteudo);

public static class ExemplosDeCodigo
{
    public const int LimiteMaximoEmBytes = 4 * 1024 * 1024;

    private static readonly IReadOnlyList<ExemploDeCodigo> Lista =
    [
        new(
            "classe-java",
            "Classe Java fictícia (PedidoService.java)",
            "PedidoService.java",
            "java",
            "Classe Java sintética com validações, coleções, exceções e mensagens acentuadas.",
            CriarClasseJavaFicticia),
        new(
            "acentos-pontuacao",
            "Acentos, pontuação, tabs e linhas vazias",
            "TextoAcentuadoEPontuacao.java",
            "java",
            "Acentuação em português, símbolos técnicos, tabulações reais e linhas em branco.",
            CriarExemploAcentosPontuacaoTabs),
        new(
            "linhas-longas",
            "Linhas longas (250 a 1200 caracteres)",
            "LinhasLongas.java",
            "java",
            "Linhas extensas sem quebra automática para avaliar leitura horizontal e desempenho.",
            CriarExemploLinhasLongas),
        new(
            "arquivo-grande",
            "Arquivo grande (~3,9 MiB, gerado localmente)",
            "ArquivoGrande4MiB.java",
            "java",
            "Fonte Java sintético próximo do limite de 4 MiB, gerado em memória sob demanda.",
            CriarExemploGrandeProximoDe4MiB),
    ];

    public static IReadOnlyList<ExemploDeCodigo> Todos => Lista;

    public static ExemploDeCodigo ObterPorId(string id) =>
        Lista.FirstOrDefault(item => string.Equals(item.Id, id, StringComparison.Ordinal))
        ?? throw new ArgumentException($"Exemplo desconhecido: '{id}'.", nameof(id));

    private static string CriarClasseJavaFicticia()
    {
        return string.Join(
            "\r\n",
            "package br.exemplo.pedidos;",
            "",
            "import java.math.BigDecimal;",
            "import java.time.LocalDateTime;",
            "import java.util.ArrayList;",
            "import java.util.Collections;",
            "import java.util.List;",
            "import java.util.Objects;",
            "",
            "public class PedidoService {",
            "    private static final BigDecimal DESCONTO_MAXIMO = new BigDecimal(\"0.25\");",
            "    private final List<ItemDoPedido> itens = new ArrayList<>();",
            "",
            "    public void adicionarItem(String descricao, int quantidade, BigDecimal valorUnitario) {",
            "        Objects.requireNonNull(descricao, \"Descrição obrigatória.\");",
            "        if (descricao.isBlank()) {",
            "            throw new IllegalArgumentException(\"A descrição do item não pode ficar vazia.\");",
            "        }",
            "        if (quantidade <= 0) {",
            "            throw new IllegalArgumentException(\"A quantidade deve ser maior que zero.\");",
            "        }",
            "        if (valorUnitario == null || valorUnitario.signum() < 0) {",
            "            throw new IllegalArgumentException(\"O valor unitário não pode ser negativo.\");",
            "        }",
            "        itens.add(new ItemDoPedido(descricao.trim(), quantidade, valorUnitario, LocalDateTime.now()));",
            "    }",
            "",
            "    public BigDecimal calcularTotal(BigDecimal percentualDeDesconto) {",
            "        BigDecimal subtotal = BigDecimal.ZERO;",
            "        for (ItemDoPedido item : itens) {",
            "            subtotal = subtotal.add(item.subtotal());",
            "        }",
            "        BigDecimal desconto = percentualDeDesconto == null ? BigDecimal.ZERO : percentualDeDesconto;",
            "        if (desconto.compareTo(DESCONTO_MAXIMO) > 0) {",
            "            desconto = DESCONTO_MAXIMO;",
            "        }",
            "        return subtotal.subtract(subtotal.multiply(desconto));",
            "    }",
            "",
            "    public List<ItemDoPedido> listarItens() {",
            "        return Collections.unmodifiableList(itens);",
            "    }",
            "",
            "    public record ItemDoPedido(",
            "            String descricao,",
            "            int quantidade,",
            "            BigDecimal valorUnitario,",
            "            LocalDateTime registradoEm) {",
            "        public BigDecimal subtotal() {",
            "            return valorUnitario.multiply(BigDecimal.valueOf(quantidade));",
            "        }",
            "    }",
            "}",
            "");
    }

    private static string CriarExemploAcentosPontuacaoTabs()
    {
        return string.Join(
            "\r\n",
            "package br.exemplo.texto;",
            "",
            "public class TextoAcentuadoEPontuacao {",
            "\tprivate static final String ACENTOS = \"áàâãéêíóôõúç ÁÀÂÃÉÊÍÓÔÕÚÇ — ação, coração, exceção, órgão\";",
            "\tprivate static final String PONTUACAO = \"() [] {} <> ; : , . ! ? @ # $ % & * + - = / \\\\ | ^ ~ ` \\\" '\";",
            "",
            "",
            "\tpublic String formatarResumo(String titulo, int indice) {",
            "\t\tif (titulo == null || titulo.isEmpty()) {",
            "\t\t\treturn \"[vazio]\";",
            "\t\t}",
            "\t\treturn String.format(\"#%03d -> %s :: pronto!\", indice, titulo);",
            "\t}",
            "",
            "    public boolean compararComEspacos(String primeiro, String segundo) {",
            "        return primeiro != null && primeiro.equals(segundo);",
            "    }",
            "",
            "}",
            "");
    }

    private static string CriarExemploLinhasLongas()
    {
        var linha260 = "    private static final String LINHA_260 = \"" + string.Concat(Enumerable.Repeat("verificacao_acessibilidade_", 9)) + "fim\";";
        var linha520 = "    private static final String LINHA_520 = \"" + string.Concat(Enumerable.Repeat("leitura_horizontal_com_nvda_e_teclado_", 12)) + "termino\";";
        var linha1200 = "    private static final String LINHA_1200 = \"" + string.Concat(Enumerable.Repeat("trecho_extenso_sem_quebra_de_linha_para_avaliar_cursor_e_rolagem_", 18)) + "conclusao\";";

        return string.Join(
            "\r\n",
            "package br.exemplo.linhas;",
            "",
            "public class LinhasLongas {",
            linha260,
            "",
            linha520,
            "",
            linha1200,
            "",
            "    public int somarComprimentos() {",
            "        return LINHA_260.length() + LINHA_520.length() + LINHA_1200.length();",
            "    }",
            "}",
            "");
    }

    private static string CriarExemploGrandeProximoDe4MiB()
    {
        const int alvoEmBytes = 3_950_000;
        var construtor = new StringBuilder(alvoEmBytes + 1024);
        construtor.Append("package br.exemplo.grande;\r\n\r\n");
        construtor.Append("public class ArquivoGrande4MiB {\r\n");

        var indice = 1;
        while (construtor.Length < alvoEmBytes - 256)
        {
            construtor.Append("    public int calcularParcela");
            construtor.Append(indice.ToString("D5"));
            construtor.Append("(int baseCalculo, int fator) {\r\n");
            construtor.Append("        String descricao = \"Parcela sintética número ");
            construtor.Append(indice);
            construtor.Append(" com acentuação e pontuação: [ok] -> pronto!\";\r\n");
            construtor.Append("        return (baseCalculo * fator) + descricao.length();\r\n");
            construtor.Append("    }\r\n\r\n");
            indice++;
        }

        construtor.Append("}\r\n");
        return construtor.ToString();
    }
}
