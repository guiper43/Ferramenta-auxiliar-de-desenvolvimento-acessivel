namespace AuxiliarDesenvolvimento.Aplicacao.Repositorios;

public sealed class PublicacaoDoContextPath(string? pastaDoOneDrive)
{
    public const string OneDriveNaoEncontrado =
        "O OneDrive do usuário não foi encontrado. Entre no OneDrive e abra o aplicativo de novo para publicar o ContextPath.";

    public string? PastaDoOneDrive => pastaDoOneDrive;

    public Resultado<string> DestinoDe(string nomeOriginal)
    {
        if (!NomeOriginal.EhValido(nomeOriginal))
        {
            return Resultado<string>.Falha("Digite um nome original que possa ser usado como nome de pasta.");
        }

        return pastaDoOneDrive is null
            ? Resultado<string>.Falha(OneDriveNaoEncontrado)
            : Resultado<string>.Ok(LimitesDeCaminho.MontarDestino(pastaDoOneDrive, nomeOriginal), string.Empty);
    }

    public Resultado<string> DestinoDe(string nomeOriginal, string raiz)
    {
        var calculado = DestinoDe(nomeOriginal);
        if (!calculado.Sucesso)
        {
            return calculado;
        }

        var destino = calculado.Valor!;
        if (Caminhos.ContemOuCoincide(raiz, destino) || Caminhos.ContemOuCoincide(destino, raiz))
        {
            return Resultado<string>.Falha(
                "A pasta do repositório e a pasta de publicação do ContextPath precisam ficar separadas.", destino);
        }

        return calculado;
    }
}
