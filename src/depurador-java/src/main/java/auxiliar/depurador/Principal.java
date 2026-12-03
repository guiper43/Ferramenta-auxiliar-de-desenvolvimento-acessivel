package auxiliar.depurador;

import java.io.BufferedReader;
import java.io.IOException;
import java.io.InputStreamReader;
import java.io.OutputStreamWriter;
import java.io.Writer;
import java.nio.charset.StandardCharsets;

public final class Principal {

    private Principal() {
    }

    public static void main(String[] args) throws IOException {
        BufferedReader entrada = new BufferedReader(new InputStreamReader(System.in, StandardCharsets.UTF_8));
        executar(entrada, new OutputStreamWriter(System.out, StandardCharsets.UTF_8));
    }

    static void executar(BufferedReader entrada, Writer saida) throws IOException {
        Sessao sessao = new Sessao(new Canal(saida));
        try {
            String linha;
            while ((linha = entrada.readLine()) != null) {
                if (!linha.isBlank() && !sessao.tratar(linha)) {
                    return;
                }
            }
        } finally {
            sessao.encerrar();
        }
    }
}
