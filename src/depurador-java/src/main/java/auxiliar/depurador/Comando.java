package auxiliar.depurador;

import com.google.gson.JsonElement;
import com.google.gson.JsonObject;
import com.google.gson.JsonParser;
import java.math.BigDecimal;

final class Comando {
    private final String nome;
    private final String id;
    private final JsonObject dados;

    Comando(String nome, String id, JsonObject dados) {
        this.nome = nome;
        this.id = id;
        this.dados = dados;
    }

    String nome() {
        return nome;
    }

    String id() {
        return id;
    }

    JsonObject dados() {
        return dados;
    }

    static Comando interpretar(String linha) {
        JsonObject dados = JsonParser.parseString(linha).getAsJsonObject();
        return new Comando(textoOpcional(dados, "comando"), textoOpcional(dados, "id"), dados);
    }

    String texto(String campo) {
        String valor = textoOpcional(dados, campo);
        if (valor == null || valor.isBlank()) {
            throw new ComandoInvalidoException("O campo " + campo + " é obrigatório.");
        }
        return valor;
    }

    int inteiro(String campo) {
        try {
            return numero(campo).intValueExact();
        } catch (ArithmeticException excecao) {
            throw numeroInvalido(campo);
        }
    }

    long longo(String campo) {
        try {
            return numero(campo).longValueExact();
        } catch (ArithmeticException excecao) {
            throw numeroInvalido(campo);
        }
    }

    private BigDecimal numero(String campo) {
        JsonElement valor = dados.get(campo);
        if (valor == null || !valor.isJsonPrimitive() || !valor.getAsJsonPrimitive().isNumber()) {
            throw numeroInvalido(campo);
        }
        try {
            return valor.getAsBigDecimal();
        } catch (NumberFormatException excecao) {
            throw numeroInvalido(campo);
        }
    }

    private static ComandoInvalidoException numeroInvalido(String campo) {
        return new ComandoInvalidoException("O campo " + campo + " precisa ser um número inteiro dentro da faixa aceita.");
    }

    private static String textoOpcional(JsonObject dados, String campo) {
        JsonElement valor = dados.get(campo);
        return valor == null || !valor.isJsonPrimitive() ? null : valor.getAsString();
    }
}
