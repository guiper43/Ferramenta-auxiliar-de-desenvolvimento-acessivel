package auxiliar.depurador;

import com.sun.jdi.connect.spi.ClosedConnectionException;
import com.sun.jdi.connect.spi.Connection;

import java.io.EOFException;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.InetSocketAddress;
import java.net.Socket;
import java.nio.ByteBuffer;
import java.nio.charset.StandardCharsets;
import java.util.Arrays;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.TimeUnit;

final class ConexaoJdwp extends Connection {

    private static final byte[] HANDSHAKE = "JDWP-Handshake".getBytes(StandardCharsets.US_ASCII);
    private static final int TAMANHO_DO_CABECALHO = 11;
    private static final int TAMANHO_MAXIMO_DO_PACOTE = 64 * 1024 * 1024;

    private final Socket socket = new Socket();
    private final Object travaDeLeitura = new Object();
    private final Object travaDeEscrita = new Object();
    private InputStream entrada;
    private OutputStream saida;
    private final long limiteEmNanos;
    private boolean pronta;
    private boolean expirada;

    private ConexaoJdwp(long limiteEmNanos) {
        this.limiteEmNanos = limiteEmNanos;
    }

    static ConexaoJdwp abrir(InetSocketAddress endereco, int prazoMs) throws IOException {
        ConexaoJdwp conexao = new ConexaoJdwp(System.nanoTime() + TimeUnit.MILLISECONDS.toNanos(prazoMs));
        CompletableFuture.delayedExecutor(prazoMs, TimeUnit.MILLISECONDS).execute(conexao::expirar);
        try {
            conexao.socket.connect(endereco, prazoMs);
            conexao.entrada = conexao.socket.getInputStream();
            conexao.saida = conexao.socket.getOutputStream();
            conexao.trocarHandshake();
            return conexao;
        } catch (IOException excecao) {
            conexao.close();
            throw excecao;
        }
    }

    synchronized boolean confirmarPronta() {
        if (System.nanoTime() - limiteEmNanos >= 0) {
            expirar();
        }
        if (!expirada) {
            pronta = true;
        }
        return pronta;
    }

    private synchronized void expirar() {
        if (pronta || expirada) {
            return;
        }
        expirada = true;
        try {
            close();
        } catch (IOException excecao) {
            return;
        }
    }

    private void trocarHandshake() throws IOException {
        saida.write(HANDSHAKE);
        saida.flush();
        byte[] resposta = new byte[HANDSHAKE.length];
        lerCompleto(resposta, 0, resposta.length);
        if (!Arrays.equals(resposta, HANDSHAKE)) {
            throw new IOException("A porta não respondeu ao handshake JDWP.");
        }
    }

    @Override
    public byte[] readPacket() throws IOException {
        synchronized (travaDeLeitura) {
            try {
                byte[] cabecalho = new byte[4];
                lerCompleto(cabecalho, 0, cabecalho.length);
                int tamanho = ByteBuffer.wrap(cabecalho).getInt();
                if (tamanho < TAMANHO_DO_CABECALHO || tamanho > TAMANHO_MAXIMO_DO_PACOTE) {
                    close();
                    throw new IOException("Pacote JDWP com tamanho inválido: " + tamanho + ".");
                }
                byte[] pacote = Arrays.copyOf(cabecalho, tamanho);
                lerCompleto(pacote, cabecalho.length, tamanho - cabecalho.length);
                return pacote;
            } catch (EOFException excecao) {
                return new byte[0];
            } catch (IOException excecao) {
                if (!isOpen()) {
                    throw new ClosedConnectionException();
                }
                throw excecao;
            }
        }
    }

    private void lerCompleto(byte[] destino, int inicio, int quantidade) throws IOException {
        int lidos = 0;
        while (lidos < quantidade) {
            int recebidos = entrada.read(destino, inicio + lidos, quantidade - lidos);
            if (recebidos < 0) {
                throw new EOFException();
            }
            lidos += recebidos;
        }
    }

    @Override
    public void writePacket(byte[] pacote) throws IOException {
        if (pacote.length < TAMANHO_DO_CABECALHO) {
            throw new IllegalArgumentException("Pacote JDWP com tamanho inválido.");
        }
        synchronized (travaDeEscrita) {
            if (!isOpen()) {
                throw new ClosedConnectionException();
            }
            saida.write(pacote);
            saida.flush();
        }
    }

    @Override
    public void close() throws IOException {
        socket.close();
    }

    @Override
    public boolean isOpen() {
        return !socket.isClosed();
    }
}
