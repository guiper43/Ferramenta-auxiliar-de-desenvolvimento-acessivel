package auxiliar.depurador;

import com.google.gson.Gson;
import com.google.gson.JsonObject;
import com.google.gson.JsonParser;

import java.io.BufferedReader;
import java.io.IOException;
import java.io.PipedReader;
import java.io.PipedWriter;
import java.io.PrintWriter;
import java.io.Writer;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.concurrent.BlockingQueue;
import java.util.concurrent.LinkedBlockingQueue;
import java.util.concurrent.TimeUnit;

import static org.junit.jupiter.api.Assertions.fail;

final class ClienteDeTeste implements AutoCloseable {

    private final Gson gson = new Gson();
    private final BlockingQueue<JsonObject> eventos = new LinkedBlockingQueue<>();
    private final List<JsonObject> recebidos = new ArrayList<>();
    private final PrintWriter comandos;
    private final Thread depurador;

    ClienteDeTeste() throws IOException {
        PipedWriter escrita = new PipedWriter();
        BufferedReader leitura = new BufferedReader(new PipedReader(escrita));
        comandos = new PrintWriter(escrita, true);
        depurador = new Thread(() -> {
            try {
                Principal.executar(leitura, new SaidaPorLinha());
            } catch (IOException excecao) {
                throw new IllegalStateException(excecao);
            }
        }, "depurador-em-teste");
        depurador.setDaemon(true);
        depurador.start();
    }

    void enviar(String comando, Object... paresDeCampoEValor) {
        Map<String, Object> mensagem = new LinkedHashMap<>();
        mensagem.put("comando", comando);
        for (int indice = 0; indice < paresDeCampoEValor.length; indice += 2) {
            mensagem.put((String) paresDeCampoEValor[indice], paresDeCampoEValor[indice + 1]);
        }
        comandos.println(gson.toJson(mensagem));
    }

    void enviarTexto(String linha) {
        comandos.println(linha);
    }

    JsonObject esperar(String evento) throws InterruptedException {
        long limite = System.nanoTime() + TimeUnit.SECONDS.toNanos(15);
        while (System.nanoTime() < limite) {
            JsonObject recebido = eventos.poll(200, TimeUnit.MILLISECONDS);
            if (recebido == null) {
                continue;
            }
            recebidos.add(recebido);
            if (recebido.get("evento").getAsString().equals(evento)) {
                return recebido;
            }
        }
        return fail("O evento " + evento + " não chegou. Recebidos: " + recebidos);
    }

    void conectar(int porta) throws InterruptedException {
        enviar("conectar", "host", "127.0.0.1", "porta", porta);
        esperar("conectado");
    }

    boolean terminou(long milissegundos) throws InterruptedException {
        depurador.join(milissegundos);
        return !depurador.isAlive();
    }

    @Override
    public void close() {
        comandos.close();
    }

    private final class SaidaPorLinha extends Writer {
        private final StringBuilder linha = new StringBuilder();

        @Override
        public void write(char[] caracteres, int inicio, int quantidade) {
            for (int indice = inicio; indice < inicio + quantidade; indice++) {
                char caractere = caracteres[indice];
                if (caractere == '\n') {
                    String texto = new String(linha.toString().getBytes(StandardCharsets.UTF_8), StandardCharsets.UTF_8).trim();
                    linha.setLength(0);
                    if (!texto.isEmpty()) {
                        eventos.add(JsonParser.parseString(texto).getAsJsonObject());
                    }
                } else {
                    linha.append(caractere);
                }
            }
        }

        @Override
        public void flush() {
        }

        @Override
        public void close() {
        }
    }
}
