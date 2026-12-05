namespace AuxiliarDesenvolvimento.Aplicacao.Repositorios;

public sealed class PublicacaoDoContextPath(string? pastaDoOneDrive)
{
    public const string OneDriveNaoEncontrado =
        "O OneDrive do usuário não foi encontrado. Entre no OneDrive e abra o aplicativo de novo, ou marque Usar ContextPath existente e escolha a pasta.";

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

    public Resultado<string> DestinoDe(Repositorio repositorio) =>
        DestinoDe(repositorio.NomeOriginal, repositorio.CaminhoLocal, repositorio.CaminhoDoContextPath);

    public Resultado<string> DestinoDe(string nomeOriginal, string raiz, string? caminhoExistente = null)
    {
        if (!NomeOriginal.EhValido(nomeOriginal))
        {
            return Resultado<string>.Falha("Digite um nome original que possa ser usado como nome de pasta.");
        }

        var resolvido = caminhoExistente is null ? DestinoDe(nomeOriginal) : ValidarPastaExistente(caminhoExistente);
        if (!resolvido.Sucesso)
        {
            return resolvido;
        }

        var destino = resolvido.Valor!;
        if (Caminhos.ContemOuCoincide(raiz, destino) || Caminhos.ContemOuCoincide(destino, raiz))
        {
            return Resultado<string>.Falha(
                "A pasta do repositório e a pasta de publicação do ContextPath precisam ficar separadas.", destino);
        }

        return resolvido;
    }

    public string? ConflitoComOutrosCadastros(string destino, Guid? idAtual, IEnumerable<Repositorio> cadastrados)
    {
        foreach (var outro in cadastrados.Where(repositorio => repositorio.Id != idAtual))
        {
            if (DestinoDeclarado(outro) is not { } destinoDoOutro)
            {
                if (outro.CaminhoDoContextPath is null && UsaAPastaAutomatica(destino, outro.NomeOriginal))
                {
                    return $"O destino {destino} usa a pasta automática {outro.NomeOriginal}{LimitesDeCaminho.SufixoDoDestino} de {outro.NomeOriginal}. Cada repositório precisa de uma pasta separada.";
                }

                continue;
            }

            if (Caminhos.SaoIguais(destino, destinoDoOutro))
            {
                return $"O repositório {outro.NomeOriginal} já usa o destino {destino}.";
            }

            if (Caminhos.ContemOuCoincide(destino, destinoDoOutro) || Caminhos.ContemOuCoincide(destinoDoOutro, destino))
            {
                return $"O destino {destino} se sobrepõe ao destino {destinoDoOutro} de {outro.NomeOriginal}. Cada repositório precisa de uma pasta separada.";
            }
        }

        return null;
    }

    private static bool UsaAPastaAutomatica(string destino, string nomeOriginal) =>
        destino.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(parte => string.Equals(parte, nomeOriginal + LimitesDeCaminho.SufixoDoDestino, StringComparison.OrdinalIgnoreCase));

    private string? DestinoDeclarado(Repositorio repositorio)
    {
        if (repositorio.CaminhoDoContextPath is { } existente)
        {
            return Path.IsPathFullyQualified(existente) ? Path.GetFullPath(existente) : null;
        }

        return pastaDoOneDrive is not null && NomeOriginal.EhValido(repositorio.NomeOriginal)
            ? LimitesDeCaminho.MontarDestino(pastaDoOneDrive, repositorio.NomeOriginal)
            : null;
    }

    private static Resultado<string> ValidarPastaExistente(string caminho)
    {
        var informado = caminho.Trim().Trim('"');
        if (informado.StartsWith(@"\\?\", StringComparison.Ordinal) || informado.StartsWith(@"\\.\", StringComparison.Ordinal))
        {
            return Resultado<string>.Falha(@"Informe o caminho da pasta sem o prefixo \\?\ ou \\.\, por exemplo C:\ctx\projeto.");
        }

        if (!Path.IsPathFullyQualified(informado))
        {
            return Resultado<string>.Falha(@"Informe o caminho completo da pasta do ContextPath, por exemplo C:\ctx\projeto.");
        }

        var destino = Path.GetFullPath(informado).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (destino.Length <= Path.GetPathRoot(destino)!.TrimEnd(Path.DirectorySeparatorChar).Length)
        {
            return Resultado<string>.Falha("Escolha uma pasta, e não a raiz de uma unidade, para o ContextPath.", destino);
        }

        if (!Directory.Exists(destino))
        {
            return Resultado<string>.Falha(
                $"A pasta do ContextPath {destino} não está disponível. Reconecte a pasta ou desmarque Usar ContextPath existente.", destino);
        }

        if (PrimeiroLink(destino) is { } link)
        {
            return Resultado<string>.Falha(
                $"A pasta do ContextPath passa por um link simbólico ou junção em {link}. Escolha uma pasta comum.", destino);
        }

        return Resultado<string>.Ok(destino, destino);
    }

    private static string? PrimeiroLink(string pasta)
    {
        for (var atual = new DirectoryInfo(pasta); atual is not null; atual = atual.Parent)
        {
            if (atual.Exists && atual.LinkTarget is not null)
            {
                return atual.FullName;
            }
        }

        return null;
    }
}
