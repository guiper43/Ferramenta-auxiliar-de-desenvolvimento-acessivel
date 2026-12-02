namespace AuxiliarDesenvolvimento.Aplicacao.Repositorios;

public sealed class PublicacaoDoContextPath(string? pastaDoOneDrive)
{
    public const string OneDriveNaoEncontrado =
        "O OneDrive do usuário não foi encontrado. Entre no OneDrive e abra o aplicativo de novo para publicar o ContextPath.";

    public string? PastaDoOneDrive => pastaDoOneDrive;

    public Resultado<string> DestinoDe(string nomeOriginal) =>
        pastaDoOneDrive is null
            ? Resultado<string>.Falha(OneDriveNaoEncontrado)
            : Resultado<string>.Ok(LimitesDeCaminho.MontarDestino(pastaDoOneDrive, nomeOriginal), string.Empty);
}
