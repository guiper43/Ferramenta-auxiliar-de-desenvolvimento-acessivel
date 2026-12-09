package auxiliar.depurador;

import com.google.gson.JsonArray;
import com.google.gson.JsonElement;
import com.google.gson.JsonObject;
import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;

import java.io.IOException;
import java.net.InetAddress;
import java.net.ServerSocket;
import java.net.Socket;
import java.nio.charset.StandardCharsets;
import java.nio.file.Path;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertTrue;
import static org.junit.jupiter.api.Assertions.fail;

class DepuradorTest {

    private static final String APLICACAO = "servico/src/main/java/br/exemplo/Aplicacao.java";
    private static final String TARDIA = "servico/src/main/java/br/exemplo/Tardia.java";
    private static final String UTIL_DO_OUTRO_PACOTE = "servico/src/main/java/br/exemplo/outro/Util.java";
    private static final String TRABALHADOR = "servico/src/main/java/br/exemplo/Trabalhador.java";
    private static final int LINHA_DA_PRIMEIRA_INSTRUCAO = 9;
    private static final int LINHA_DA_CHAMADA_AO_CALCULO = 16;
    private static final int LINHA_DA_BASE = 30;
    private static final int LINHA_EM_BRANCO_NO_CALCULO = 31;
    private static final int LINHA_DO_RETORNO = 32;
    private static final int LINHA_DO_CICLO = 15;
    private static final int LINHA_DO_DOBRO = 8;
    private static final int LINHA_DO_REGISTRO = 9;
    private static final long OCIOSIDADE_ALEM_DO_PRAZO_DE_CONEXAO_MS = 6_000;
    private static final long SILENCIO_DO_SERVIDOR_FALSO_MS = 30_000;
    private static final long INTERVALO_ENTRE_FRAGMENTOS_MS = 600;
    private static final long PRAZO_MAXIMO_DA_FALHA_MS = 7_500;
    private static final long PRAZO_DA_FALHA_IMEDIATA_MS = 3_000;
    private static final byte[] HANDSHAKE = "JDWP-Handshake".getBytes(StandardCharsets.US_ASCII);

    @TempDir
    Path pasta;

    private AplicacaoDeExemplo aplicacao;
    private ClienteDeTeste cliente;

    private void iniciar(String opcaoDeDepuracao) throws Exception {
        aplicacao = AplicacaoDeExemplo.iniciar(pasta, opcaoDeDepuracao);
        cliente = new ClienteDeTeste();
        cliente.conectar(aplicacao.porta());
    }

    @AfterEach
    void encerrar() {
        if (cliente != null) {
            cliente.close();
        }
        if (aplicacao != null) {
            aplicacao.close();
        }
    }

    @Test
    void recusaEnderecoForaDoLoopbackSemTentarConectar() throws Exception {
        cliente = new ClienteDeTeste();
        cliente.enviar("conectar", "id", "1", "host", "10.1.2.3", "porta", 5005);

        JsonObject erro = cliente.esperar("erro");
        assertEquals("1", erro.get("id").getAsString());
        assertTrue(erro.get("mensagem").getAsString().contains("não é local"));

        cliente.enviar("conectar", "host", "servidor.exemplo", "porta", 5005);
        assertTrue(cliente.esperar("erro").get("mensagem").getAsString().contains("não é local"));
    }

    @Test
    void informaFalhaAoConectarEmPortaSemJvm() throws Exception {
        int portaLivre;
        try (ServerSocket socket = new ServerSocket(0)) {
            portaLivre = socket.getLocalPort();
        }
        cliente = new ClienteDeTeste();
        cliente.enviar("conectar", "host", "localhost", "porta", portaLivre);

        assertTrue(cliente.esperar("erro").get("mensagem").getAsString().contains("Não foi possível conectar"));
    }

    @Test
    void desisteDePortaQueNaoRespondeAoJdwpDentroDoPrazo() throws Exception {
        cliente = new ClienteDeTeste();

        assertFalhaAoConectar("c1", conexao -> Thread.sleep(SILENCIO_DO_SERVIDOR_FALSO_MS), PRAZO_MAXIMO_DA_FALHA_MS);
        assertFalhaAoConectar("c2", conexao -> {
            responderHandshake(conexao);
            Thread.sleep(SILENCIO_DO_SERVIDOR_FALSO_MS);
        }, PRAZO_MAXIMO_DA_FALHA_MS);
        assertFalhaAoConectar("c3", conexao -> {
            conexao.getInputStream().readNBytes(HANDSHAKE.length);
            for (byte caractere : HANDSHAKE) {
                conexao.getOutputStream().write(caractere);
                conexao.getOutputStream().flush();
                Thread.sleep(INTERVALO_ENTRE_FRAGMENTOS_MS);
            }
            Thread.sleep(SILENCIO_DO_SERVIDOR_FALSO_MS);
        }, PRAZO_MAXIMO_DA_FALHA_MS);
        assertFalhaAoConectar("c4", conexao -> {
            responderHandshake(conexao);
            conexao.getOutputStream().write(new byte[] {0x7f, (byte) 0xff, (byte) 0xff, (byte) 0xff});
            conexao.getOutputStream().flush();
            Thread.sleep(SILENCIO_DO_SERVIDOR_FALSO_MS);
        }, PRAZO_DA_FALHA_IMEDIATA_MS);

        cliente.enviar("continuar", "id", "c5");
        assertEquals("c5", cliente.esperar("erro").get("id").getAsString());
    }

    private void assertFalhaAoConectar(String id, ServidorFalso servidorFalso, long prazoMaximoMs) throws Exception {
        try (ServerSocket servidor = new ServerSocket(0, 1, InetAddress.getLoopbackAddress())) {
            Thread atendimento = new Thread(() -> atender(servidor, servidorFalso));
            atendimento.setDaemon(true);
            atendimento.start();

            long inicio = System.nanoTime();
            cliente.enviar("conectar", "id", id, "host", "127.0.0.1", "porta", servidor.getLocalPort());
            JsonObject erro = cliente.esperar("erro");
            long decorridoMs = (System.nanoTime() - inicio) / 1_000_000;

            assertEquals(id, erro.get("id").getAsString());
            assertTrue(erro.get("mensagem").getAsString().contains("Não foi possível conectar"));
            assertTrue(decorridoMs < prazoMaximoMs, "A falha levou " + decorridoMs + " ms.");
        }
    }

    private static void atender(ServerSocket servidor, ServidorFalso servidorFalso) {
        try (Socket conexao = servidor.accept()) {
            servidorFalso.atender(conexao);
        } catch (InterruptedException excecao) {
            Thread.currentThread().interrupt();
        } catch (IOException excecao) {
            return;
        }
    }

    private static void responderHandshake(Socket conexao) throws IOException {
        conexao.getOutputStream().write(conexao.getInputStream().readNBytes(HANDSHAKE.length));
        conexao.getOutputStream().flush();
    }

    @FunctionalInterface
    private interface ServidorFalso {
        void atender(Socket conexao) throws IOException, InterruptedException;
    }

    @Test
    void recusaLinhaQueNaoEJsonEComandoDesconhecido() throws Exception {
        cliente = new ClienteDeTeste();
        cliente.enviarTexto("isto não é json");
        assertTrue(cliente.esperar("erro").get("mensagem").getAsString().contains("JSON"));

        cliente.enviar("voar");
        assertTrue(cliente.esperar("erro").get("mensagem").getAsString().contains("desconhecido"));

        cliente.enviar("continuar");
        assertTrue(cliente.esperar("erro").get("mensagem").getAsString().contains("não está conectada"));
    }

    @Test
    void recusaNumeroForaDaFaixaSemEncerrar() throws Exception {
        cliente = new ClienteDeTeste();
        cliente.enviarTexto("{\"comando\":\"conectar\",\"id\":\"n1\",\"host\":\"localhost\",\"porta\":1e2147483648}");
        JsonObject erroDeExpoente = cliente.esperar("erro");
        assertEquals("n1", erroDeExpoente.get("id").getAsString());
        assertTrue(erroDeExpoente.get("mensagem").getAsString().contains("porta"));

        cliente.enviarTexto("{\"comando\":\"definirBreakpoint\",\"id\":\"n2\",\"arquivo\":\"A.java\",\"linha\":4294967297}");
        assertEquals("n2", cliente.esperar("erro").get("id").getAsString());

        cliente.enviarTexto("{\"comando\":\"definirBreakpoint\",\"id\":\"n3\",\"arquivo\":\"A.java\",\"linha\":2.5}");
        assertEquals("n3", cliente.esperar("erro").get("id").getAsString());

        cliente.enviar("definirBreakpoint", "id", "n4", "arquivo", "A.java", "linha", 3);
        assertEquals("n4", cliente.esperar("breakpointPendente").get("id").getAsString());
    }

    @Test
    void seguraOInicioSuspensoAteOsBreakpointsSeremEnviados() throws Exception {
        aplicacao = AplicacaoDeExemplo.iniciar(pasta, "-g", true);
        cliente = new ClienteDeTeste();
        cliente.conectar(aplicacao.porta());
        Thread.sleep(INTERVALO_ENTRE_FRAGMENTOS_MS);

        cliente.enviar("definirBreakpoint", "arquivo", APLICACAO, "linha", LINHA_DA_PRIMEIRA_INSTRUCAO);
        cliente.enviar("liberarInicio", "id", "l1");

        assertEquals("l1", cliente.esperar("inicioLiberado").get("id").getAsString());
        JsonObject local = cliente.esperar("parado").getAsJsonObject("local");
        assertEquals(LINHA_DA_PRIMEIRA_INSTRUCAO, local.get("linha").getAsInt());
        assertEquals("main", local.get("metodo").getAsString());
    }

    @Test
    void paraNoBreakpointInspecionaAvancaEContinua() throws Exception {
        iniciar("-g");
        cliente.enviar("definirBreakpoint", "arquivo", APLICACAO, "linha", LINHA_DA_BASE);
        JsonObject ativo = cliente.esperar("breakpointAtivo");
        assertEquals("br.exemplo.Calculadora", ativo.get("classe").getAsString());
        assertEquals("calcular", ativo.get("metodo").getAsString());

        JsonObject parado = cliente.esperar("parado");
        assertEquals("breakpoint", parado.get("motivo").getAsString());
        assertEquals("main", parado.get("thread").getAsString());
        JsonObject local = parado.getAsJsonObject("local");
        assertEquals("br/exemplo/Aplicacao.java", local.get("arquivo").getAsString());
        assertEquals(LINHA_DA_BASE, local.get("linha").getAsInt());
        assertEquals("calcular", local.get("metodo").getAsString());

        cliente.enviar("obterPilha", "id", "pilha");
        JsonArray quadros = cliente.esperar("pilha").getAsJsonArray("quadros");
        assertEquals("calcular", quadros.get(0).getAsJsonObject().get("metodo").getAsString());
        assertEquals("main", quadros.get(1).getAsJsonObject().get("metodo").getAsString());
        assertEquals(LINHA_DA_CHAMADA_AO_CALCULO, quadros.get(1).getAsJsonObject().get("linha").getAsInt());

        cliente.enviar("obterVariaveis", "quadro", 0);
        JsonObject variaveis = cliente.esperar("variaveis");
        assertFalse(variaveis.get("informacaoLocalAusente").getAsBoolean());
        JsonObject apolice = variavel(variaveis, "apolice");
        assertTrue(variavel(variaveis, "this").has("objetoId"));

        cliente.enviar("expandirObjeto", "objetoId", apolice.get("objetoId").getAsLong());
        JsonObject objeto = cliente.esperar("objeto");
        assertTrue(campo(objeto, "numero").get("valor").getAsString().startsWith("\"AP-"));
        assertEquals("ATIVA", campo(objeto, "situacao").get("valor").getAsString());

        cliente.enviar("obterVariaveis", "quadro", 1);
        JsonObject doMain = cliente.esperar("variaveis");
        assertEquals("int", variavel(doMain, "rodada").get("tipo").getAsString());

        cliente.enviar("passarPor");
        assertEquals("passo", cliente.esperar("retomado").get("motivo").getAsString());
        JsonObject aposPasso = cliente.esperar("parado");
        assertEquals("passo", aposPasso.get("motivo").getAsString());
        assertEquals(LINHA_DO_RETORNO, aposPasso.getAsJsonObject("local").get("linha").getAsInt());
        cliente.enviar("obterVariaveis", "quadro", 0);
        variavel(cliente.esperar("variaveis"), "base");

        cliente.enviar("removerBreakpoint", "arquivo", APLICACAO, "linha", LINHA_DA_BASE);
        cliente.esperar("breakpointRemovido");
        cliente.enviar("continuar");
        assertEquals("continuar", cliente.esperar("retomado").get("motivo").getAsString());

        cliente.enviar("expandirObjeto", "objetoId", apolice.get("objetoId").getAsLong());
        assertTrue(cliente.esperar("erro").get("mensagem").getAsString().contains("não está pausada"));

        cliente.enviar("desconectar");
        cliente.esperar("desconectado");
        assertTrue(cliente.terminou(5000));
        Thread.sleep(300);
        assertTrue(aplicacao.emExecucao());
    }

    @Test
    void breakpointPendenteAtivaQuandoAClasseCarrega() throws Exception {
        iniciar("-g");
        cliente.enviar("definirBreakpoint", "arquivo", TARDIA, "linha", LINHA_DO_DOBRO);
        assertEquals(LINHA_DO_DOBRO, cliente.esperar("breakpointPendente").get("linha").getAsInt());

        Thread.sleep(OCIOSIDADE_ALEM_DO_PRAZO_DE_CONEXAO_MS);
        aplicacao.dispararCodigoTardio();

        assertEquals("executar", cliente.esperar("breakpointAtivo").get("metodo").getAsString());
        JsonObject local = cliente.esperar("parado").getAsJsonObject("local");
        assertEquals("br/exemplo/Tardia.java", local.get("arquivo").getAsString());
        assertEquals(LINHA_DO_DOBRO, local.get("linha").getAsInt());

        cliente.enviar("obterVariaveis", "quadro", 0);
        JsonObject historico = campoDeThis(cliente, "historico");
        assertEquals("int[3]", historico.get("valor").getAsString());
        cliente.enviar("expandirObjeto", "objetoId", historico.get("objetoId").getAsLong());
        JsonObject vetor = cliente.esperar("objeto");
        assertEquals(3, vetor.get("tamanho").getAsInt());
        assertEquals("[2]", vetor.getAsJsonArray("campos").get(2).getAsJsonObject().get("nome").getAsString());

        cliente.enviar("obterVariaveis", "quadro", 0);
        assertEquals("\"" + "x".repeat(200) + "…\"", campoDeThis(cliente, "relatorio").get("valor").getAsString());
        cliente.enviar("obterVariaveis", "quadro", 0);
        String saudacao = ("olá 名前 " + "€".repeat(300)).substring(0, 200);
        assertEquals("\"" + saudacao + "…\"", campoDeThis(cliente, "saudacao").get("valor").getAsString());
        cliente.enviar("obterVariaveis", "quadro", 0);
        assertEquals("\"\\uD83DA\"", campoDeThis(cliente, "substitutoIsolado").get("valor").getAsString());
        cliente.enviar("obterVariaveis", "quadro", 0);
        assertEquals("\"" + "a".repeat(199) + "…\"", campoDeThis(cliente, "emojiNoLimite").get("valor").getAsString());
        cliente.enviar("obterVariaveis", "quadro", 0);
        assertEquals("\"" + "a".repeat(199) + "\\uD83D…\"", campoDeThis(cliente, "isoladoNoLimite").get("valor").getAsString());
        cliente.enviar("obterVariaveis", "quadro", 0);
        cliente.enviar("expandirObjeto", "objetoId", campoDeThis(cliente, "unidades").get("objetoId").getAsLong());
        JsonArray unidades = cliente.esperar("objeto").getAsJsonArray("campos");
        assertEquals("'\\uD83D'", unidades.get(0).getAsJsonObject().get("valor").getAsString());
        assertEquals("'\\uDE00'", unidades.get(1).getAsJsonObject().get("valor").getAsString());
        assertEquals("'?'", unidades.get(2).getAsJsonObject().get("valor").getAsString());
        cliente.enviar("continuar");
        cliente.esperar("retomado");
    }

    @Test
    void linhaSemCodigoDentroDeMetodoFicaIndisponivel() throws Exception {
        iniciar("-g");
        cliente.enviar("definirBreakpoint", "arquivo", APLICACAO, "linha", LINHA_EM_BRANCO_NO_CALCULO);

        JsonObject indisponivel = cliente.esperar("breakpointIndisponivel");
        assertEquals("br.exemplo.Calculadora", indisponivel.get("classe").getAsString());
        assertTrue(indisponivel.get("motivo").getAsString().contains("não tem código"));
    }

    @Test
    void distingueArquivosHomonimosPeloCaminho() throws Exception {
        iniciar("-g");
        cliente.enviar("definirBreakpoint", "arquivo", UTIL_DO_OUTRO_PACOTE, "linha", LINHA_DO_REGISTRO);
        cliente.esperar("breakpointPendente");
        aplicacao.dispararCodigoTardio();

        for (int parada = 0; parada < 2; parada++) {
            JsonObject local = cliente.esperar("parado").getAsJsonObject("local");
            assertEquals("br/exemplo/outro/Util.java", local.get("arquivo").getAsString());
            assertEquals("br.exemplo.outro.Util", local.get("classe").getAsString());
            cliente.enviar("continuar");
            cliente.esperar("retomado");
        }
    }

    @Test
    void entraESaiDoMetodo() throws Exception {
        iniciar("-g");
        cliente.enviar("definirBreakpoint", "arquivo", APLICACAO, "linha", LINHA_DA_CHAMADA_AO_CALCULO);
        cliente.esperar("parado");
        cliente.enviar("removerBreakpoint", "arquivo", APLICACAO, "linha", LINHA_DA_CHAMADA_AO_CALCULO);
        cliente.esperar("breakpointRemovido");

        cliente.enviar("entrar");
        JsonObject dentro = cliente.esperar("parado").getAsJsonObject("local");
        assertEquals("calcular", dentro.get("metodo").getAsString());
        assertEquals(LINHA_DA_BASE, dentro.get("linha").getAsInt());

        cliente.enviar("sair");
        JsonObject fora = cliente.esperar("parado").getAsJsonObject("local");
        assertEquals("main", fora.get("metodo").getAsString());
    }

    @Test
    void respostasDiretasDevolvemOId() throws Exception {
        cliente = new ClienteDeTeste();
        cliente.enviar("definirBreakpoint", "id", "b1", "arquivo", TARDIA, "linha", LINHA_DO_DOBRO);
        assertEquals("b1", cliente.esperar("breakpointPendente").get("id").getAsString());
        cliente.enviar("removerBreakpoint", "id", "b2", "arquivo", TARDIA, "linha", LINHA_DO_DOBRO);
        assertEquals("b2", cliente.esperar("breakpointRemovido").get("id").getAsString());
        cliente.enviar("desconectar", "id", "b3");
        assertEquals("b3", cliente.esperar("desconectado").get("id").getAsString());
        assertTrue(cliente.terminou(5000));
    }

    @Test
    void paradaDeOutraThreadInterrompeOPassoECancelaARequisicao() throws Exception {
        iniciar("-g");
        cliente.enviar("definirBreakpoint", "arquivo", APLICACAO, "linha", LINHA_DA_BASE);
        cliente.enviar("definirBreakpoint", "arquivo", TRABALHADOR, "linha", LINHA_DO_CICLO);
        String primeira = cliente.esperar("parado").get("thread").getAsString();
        Thread.sleep(300);

        cliente.enviar("passarPor", "id", "p1");
        assertEquals("p1", cliente.esperar("retomado").get("id").getAsString());
        JsonObject segunda = cliente.esperar("parado");
        assertFalse(segunda.get("thread").getAsString().equals(primeira));
        assertEquals(primeira, segunda.get("passoInterrompido").getAsString());

        cliente.enviar("removerBreakpoint", "arquivo", APLICACAO, "linha", LINHA_DA_BASE);
        cliente.enviar("removerBreakpoint", "arquivo", TRABALHADOR, "linha", LINHA_DO_CICLO);
        cliente.esperar("breakpointRemovido");
        cliente.esperar("breakpointRemovido");
        cliente.enviar("continuar");
        cliente.esperar("retomado");
        Thread.sleep(400);
        cliente.enviar("pausar", "id", "p2");
        JsonObject pausada = cliente.esperar("parado");
        assertEquals("p2", pausada.get("id").getAsString());
        assertEquals("pausa", pausada.get("motivo").getAsString());
    }

    @Test
    void paradaEmFilaDeBreakpointRemovidoEDescartada() throws Exception {
        iniciar("-g");
        cliente.enviar("definirBreakpoint", "arquivo", APLICACAO, "linha", LINHA_DA_BASE);
        cliente.enviar("definirBreakpoint", "arquivo", TRABALHADOR, "linha", LINHA_DO_CICLO);
        JsonObject primeira = cliente.esperar("parado");
        String threadDaPrimeira = primeira.get("thread").getAsString();
        Thread.sleep(300);

        boolean primeiraNoTrabalhador = threadDaPrimeira.equals("trabalhador");
        cliente.enviar("removerBreakpoint", "arquivo", primeiraNoTrabalhador ? APLICACAO : TRABALHADOR,
                "linha", primeiraNoTrabalhador ? LINHA_DA_BASE : LINHA_DO_CICLO);
        cliente.esperar("breakpointRemovido");
        for (int parada = 0; parada < 3; parada++) {
            cliente.enviar("continuar");
            cliente.esperar("retomado");
            assertEquals(threadDaPrimeira, cliente.esperar("parado").get("thread").getAsString());
        }
    }

    @Test
    void pausaAThreadPrincipalEContinua() throws Exception {
        iniciar("-g");
        Thread.sleep(500);
        cliente.enviar("pausar");
        JsonObject parado = cliente.esperar("parado");
        assertEquals("pausa", parado.get("motivo").getAsString());
        assertEquals("main", parado.get("thread").getAsString());

        cliente.enviar("pausar");
        assertTrue(cliente.esperar("erro").get("mensagem").getAsString().contains("já está pausada"));
        cliente.enviar("continuar");
        cliente.esperar("retomado");
    }

    @Test
    void informaQuandoAsVariaveisLocaisNaoForamCompiladas() throws Exception {
        iniciar("-g:source,lines");
        cliente.enviar("definirBreakpoint", "arquivo", APLICACAO, "linha", LINHA_DA_BASE);
        cliente.esperar("parado");

        cliente.enviar("obterVariaveis", "quadro", 0);
        JsonObject variaveis = cliente.esperar("variaveis");
        assertTrue(variaveis.get("informacaoLocalAusente").getAsBoolean());
        variavel(variaveis, "this");
    }

    @Test
    void informaQuandoAAplicacaoEncerra() throws Exception {
        iniciar("-g");
        aplicacao.close();

        assertTrue(cliente.esperar("desconectado").get("motivo").getAsString().contains("encerrada"));
        cliente.enviar("pausar");
        assertTrue(cliente.esperar("erro").get("mensagem").getAsString().contains("encerrada"));
    }

    private static JsonObject variavel(JsonObject variaveis, String nome) {
        return procurar(variaveis.getAsJsonArray("variaveis"), nome);
    }

    private static JsonObject campo(JsonObject objeto, String nome) {
        return procurar(objeto.getAsJsonArray("campos"), nome);
    }

    private static JsonObject campoDeThis(ClienteDeTeste cliente, String nome) throws InterruptedException {
        JsonObject objetoAtual = variavel(cliente.esperar("variaveis"), "this");
        cliente.enviar("expandirObjeto", "objetoId", objetoAtual.get("objetoId").getAsLong());
        return campo(cliente.esperar("objeto"), nome);
    }

    private static JsonObject procurar(JsonArray itens, String nome) {
        for (JsonElement item : itens) {
            if (item.getAsJsonObject().get("nome").getAsString().equals(nome)) {
                return item.getAsJsonObject();
            }
        }
        return fail(nome + " não encontrado em " + itens);
    }
}
