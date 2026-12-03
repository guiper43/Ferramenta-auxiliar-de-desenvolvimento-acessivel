package auxiliar.depurador;

import com.google.gson.Gson;
import com.google.gson.GsonBuilder;

import java.io.PrintWriter;
import java.io.Writer;

final class Canal {

    private final Gson gson = new GsonBuilder().disableHtmlEscaping().create();
    private final PrintWriter saida;

    Canal(Writer saida) {
        this.saida = new PrintWriter(saida, true);
    }

    synchronized void enviar(Mensagem mensagem) {
        saida.println(gson.toJson(mensagem.campos()));
    }

    void erro(String comando, String id, String mensagem) {
        enviar(new Mensagem("erro").com("comando", comando).com("id", id).com("mensagem", mensagem));
    }
}
