package br.exemplo;

public final class Trabalhador implements Runnable {

    static void iniciar() {
        Thread thread = new Thread(new Trabalhador(), "trabalhador");
        thread.setDaemon(true);
        thread.start();
    }

    @Override
    public void run() {
        int ciclo = 0;
        while (true) {
            ciclo = ciclo + 1;
            dormir();
        }
    }

    private static void dormir() {
        try {
            Thread.sleep(50);
        } catch (InterruptedException excecao) {
            Thread.currentThread().interrupt();
        }
    }
}
