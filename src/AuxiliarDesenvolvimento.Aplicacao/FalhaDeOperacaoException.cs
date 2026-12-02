namespace AuxiliarDesenvolvimento.Aplicacao;

public sealed class FalhaDeOperacaoException(string mensagem, Exception? causa = null) : Exception(mensagem, causa);
