import java.io.IOException;
import java.io.OutputStream;
import java.net.InetAddress;
import java.net.ServerSocket;
import java.net.Socket;
import java.nio.charset.StandardCharsets;

public class AplicacaoDeExemplo {

    public static void main(String[] args) throws IOException {
        try (ServerSocket servidor = new ServerSocket(8085, 50, InetAddress.getLoopbackAddress())) {
            System.out.println("pronta");
            while (true) {
                try (Socket conexao = servidor.accept(); OutputStream saida = conexao.getOutputStream()) {
                    String resposta = String.valueOf(new CalculadoraDePremio().calcular(new Apolice("Ana", 1200.0, 3)));
                    saida.write(("HTTP/1.1 200 OK\r\nContent-Length: " + resposta.length() + "\r\nConnection: close\r\n\r\n" + resposta)
                            .getBytes(StandardCharsets.UTF_8));
                }
            }
        }
    }
}

record Apolice(String titular, double valorBase, int anosDeFidelidade) {
}

class CalculadoraDePremio {

    double calcular(Apolice apolice) {
        double desconto = apolice.anosDeFidelidade() * 0.05;
        double premio = apolice.valorBase() * (1 - desconto);
        return Math.round(premio * 100) / 100.0;
    }
}
