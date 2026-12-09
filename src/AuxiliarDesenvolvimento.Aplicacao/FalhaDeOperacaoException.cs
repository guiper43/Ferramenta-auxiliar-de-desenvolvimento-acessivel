namespace AuxiliarDesenvolvimento.Aplicacao;

public class FalhaDeOperacaoException(string mensagem, Exception? causa = null) : Exception(mensagem, causa);
