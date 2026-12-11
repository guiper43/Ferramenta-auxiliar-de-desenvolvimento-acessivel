package auxiliar.depurador;

import javax.tools.ToolProvider;
import java.io.BufferedReader;
import java.io.IOException;
import java.io.InputStreamReader;
import java.io.Writer;
import java.net.URISyntaxException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.nio.file.Paths;
import java.util.ArrayList;
import java.util.List;
import java.util.regex.Matcher;
import java.util.regex.Pattern;
import java.util.stream.Stream;

final class AplicacaoDeExemplo implements AutoCloseable {

    private static final Pattern PORTA_ANUNCIADA = Pattern.compile("address: (\\d+)");

    private final Process processo;
    private final int porta;
    private final Path gatilho;

    private AplicacaoDeExemplo(Process processo, int porta, Path gatilho) {
        this.processo = processo;
        this.porta = porta;
        this.gatilho = gatilho;
    }

    static AplicacaoDeExemplo iniciar(Path pasta, String opcaoDeDepuracao) throws IOException {
        return iniciar(pasta, opcaoDeDepuracao, false);
    }

    static AplicacaoDeExemplo iniciar(Path pasta, String opcaoDeDepuracao, boolean suspensa) throws IOException {
        Path classes = compilar(pasta.resolve("classes"), opcaoDeDepuracao);
        Path gatilho = pasta.resolve("gatilho");
        String java = Path.of(System.getProperty("java.home"), "bin", "java").toString();
        Process processo = new ProcessBuilder(java,
                "-agentlib:jdwp=transport=dt_socket,server=y,suspend=" + (suspensa ? "y" : "n") + ",address=127.0.0.1:0",
                "-cp", classes.toString(), "br.exemplo.Aplicacao", gatilho.toString())
                .redirectErrorStream(true)
                .start();
        BufferedReader saida = new BufferedReader(new InputStreamReader(processo.getInputStream(), StandardCharsets.UTF_8));
        String linha = saida.readLine();
        Matcher porta = PORTA_ANUNCIADA.matcher(linha == null ? "" : linha);
        if (!porta.find()) {
            processo.destroyForcibly();
            throw new IllegalStateException("A aplicação de exemplo não anunciou a porta JDWP: " + linha);
        }
        Thread leitor = new Thread(() -> descartar(saida), "saida-da-aplicacao-de-exemplo");
        leitor.setDaemon(true);
        leitor.start();
        return new AplicacaoDeExemplo(processo, Integer.parseInt(porta.group(1)), gatilho);
    }

    int porta() {
        return porta;
    }

    boolean emExecucao() {
        return processo.isAlive();
    }

    void dispararCodigoTardio() throws IOException {
        Files.writeString(gatilho, "sim");
    }

    @Override
    public void close() {
        processo.destroyForcibly();
    }

    private static Path compilar(Path destino, String opcaoDeDepuracao) throws IOException {
        Path fontes;
        try {
            fontes = Paths.get(AplicacaoDeExemplo.class.getResource("/exemplo/src/main/java").toURI());
        } catch (URISyntaxException excecao) {
            throw new IllegalStateException(excecao);
        }

        List<String> argumentos = new ArrayList<>(List.of(opcaoDeDepuracao, "-encoding", "UTF-8", "-d", destino.toString()));
        try (Stream<Path> arquivos = Files.walk(fontes)) {
            arquivos.filter(arquivo -> arquivo.toString().endsWith(".java")).forEach(arquivo -> argumentos.add(arquivo.toString()));
        }
        int codigo = ToolProvider.getSystemJavaCompiler().run(null, null, null, argumentos.toArray(String[]::new));
        if (codigo != 0) {
            throw new IllegalStateException("A aplicação de exemplo não compilou.");
        }
        return destino;
    }

    private static void descartar(BufferedReader saida) {
        try (saida) {
            saida.transferTo(Writer.nullWriter());
        } catch (IOException excecao) {
            return;
        }
    }
}
