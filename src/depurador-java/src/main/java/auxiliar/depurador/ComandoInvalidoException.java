package auxiliar.depurador;

final class ComandoInvalidoException extends RuntimeException {

    private static final long serialVersionUID = 1L;

    ComandoInvalidoException(String mensagem) {
        super(mensagem);
    }
}
