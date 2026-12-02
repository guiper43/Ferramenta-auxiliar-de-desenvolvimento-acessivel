namespace AuxiliarDesenvolvimento.Aplicacao.Execucoes;

public interface IScriptDeSincronizacao
{
    string Caminho { get; }

    string Descrever();

    Resultado InstalarNovaVersao(string arquivo);
}
