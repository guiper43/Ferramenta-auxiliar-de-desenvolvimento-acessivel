package auxiliar.depurador;

import java.util.LinkedHashMap;
import java.util.Map;

final class Mensagem {

    private final Map<String, Object> campos = new LinkedHashMap<>();

    Mensagem(String evento) {
        campos.put("evento", evento);
    }

    Mensagem com(String campo, Object valor) {
        if (valor != null) {
            campos.put(campo, valor);
        }
        return this;
    }

    Map<String, Object> campos() {
        return campos;
    }
}
