using System.Text.RegularExpressions;

namespace AuxiliarDesenvolvimento.Aplicacao.Repositorios;

public sealed record PedidoDeClonagem(string Endereco, string Destino)
{
    public static Resultado<PedidoDeClonagem> Criar(string endereco, string destino)
    {
        endereco = endereco.Trim();
        destino = destino.Trim();
        if (endereco.Length == 0 || endereco.StartsWith('-') || endereco.Any(char.IsControl))
        {
            return Resultado<PedidoDeClonagem>.Falha("Informe o endereço do repositório Git.");
        }

        if (!Path.IsPathFullyQualified(endereco))
        {
            if (Uri.TryCreate(endereco, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "ssh")
            {
                if ((uri.Scheme is "https" && uri.UserInfo.Length > 0)
                    || uri.UserInfo.Contains(':') || uri.Query.Length > 0 || uri.Fragment.Length > 0)
                {
                    return Resultado<PedidoDeClonagem>.Falha("Use o endereço de clonagem sem senha, token, consulta ou fragmento. A autenticação usa as credenciais configuradas no Git.");
                }
            }
            else if (!Regex.IsMatch(endereco, @"^(?:[^@\s/:]+@)?[^@\s/:]+:[^@:\s][^@\s]*$") || endereco.Contains("://"))
            {
                return Resultado<PedidoDeClonagem>.Falha("Informe um endereço HTTPS ou SSH de clonagem, ou o caminho completo de um repositório local.");
            }
        }

        try
        {
            if (!Path.IsPathFullyQualified(destino) || destino.Any(char.IsControl))
            {
                return Resultado<PedidoDeClonagem>.Falha("Informe o caminho completo da nova pasta de destino.");
            }
            destino = Path.GetFullPath(destino).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (Path.GetDirectoryName(destino) is null || !NomeOriginal.EhValido(Path.GetFileName(destino)))
            {
                return Resultado<PedidoDeClonagem>.Falha("Escolha uma nova pasta para receber o repositório.");
            }
        }
        catch (Exception falha) when (falha is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Resultado<PedidoDeClonagem>.Falha("O caminho da pasta de destino não é válido.");
        }

        return Resultado<PedidoDeClonagem>.Ok(new(endereco, destino), "Pronto para clonar.");
    }
}
