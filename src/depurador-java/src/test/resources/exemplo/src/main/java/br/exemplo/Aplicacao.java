package br.exemplo;

import java.nio.file.Files;
import java.nio.file.Path;

public class Aplicacao {

    public static void main(String[] args) throws Exception {
        Path gatilho = Path.of(args[0]);
        Trabalhador.iniciar();
        Calculadora calculadora = new Calculadora();
        int rodada = 0;
        while (true) {
            rodada++;
            Apolice apolice = new Apolice("AP-" + rodada, rodada * 10, Situacao.ATIVA);
            int premio = calculadora.calcular(apolice);
            if (Files.exists(gatilho)) {
                new Tardia().executar(premio);
                br.exemplo.outro.Util.registrar(premio);
                Util.registrar(premio);
            }
            Thread.sleep(50);
        }
    }
}

class Calculadora {

    int calcular(Apolice apolice) {
        int base = apolice.valor() * 2;

        return base + 1;
    }
}

final class Apolice {
    private final String numero;
    private final int valor;
    private final Situacao situacao;

    Apolice(String numero, int valor, Situacao situacao) {
        this.numero = numero;
        this.valor = valor;
        this.situacao = situacao;
    }

    String numero() {
        return numero;
    }

    int valor() {
        return valor;
    }

    Situacao situacao() {
        return situacao;
    }
}

enum Situacao {
    ATIVA, CANCELADA
}
