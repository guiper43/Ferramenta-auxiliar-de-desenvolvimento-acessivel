package br.exemplo;

public class Tardia {

    private final int[] historico = {1, 2, 3};

    void executar(int premio) {
        int dobro = premio * 2;
        historico[0] = dobro;
    }

    private static final String RELATORIO_GRANDE = "x".repeat(70_000_000);
    private static final String SAUDACAO_UNICODE = "olá 名前 " + "€".repeat(300);
    private final String relatorio = RELATORIO_GRANDE;
    private final String saudacao = SAUDACAO_UNICODE;
    private final String substitutoIsolado = "\uD83DA";
    private final String emojiNoLimite = "a".repeat(199) + "😀" + "fim";
    private final String isoladoNoLimite = "a".repeat(199) + "\uD83D" + "A" + "fim";
    private final char[] unidades = {'\uD83D', '\uDE00', '?'};
}
