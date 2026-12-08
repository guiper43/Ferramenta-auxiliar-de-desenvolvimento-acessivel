using System.Security.Cryptography;
using System.Text;
using AuxiliarDesenvolvimento.Aplicacao;

namespace AuxiliarDesenvolvimento.App.Servicos;

public sealed class ProtecaoDeSegredosDpapi : IProtecaoDeSegredos
{
    private static readonly byte[] Entropia = Encoding.UTF8.GetBytes("FADDA.VariaveisDeAmbiente");

    public string Proteger(string valor)
    {
        try
        {
            return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(valor), Entropia, DataProtectionScope.CurrentUser));
        }
        catch (CryptographicException erro)
        {
            throw new FalhaDeOperacaoException("O Windows não conseguiu cifrar os valores das variáveis de ambiente.", erro);
        }
    }

    public string? Revelar(string protegido)
    {
        try
        {
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(protegido), Entropia, DataProtectionScope.CurrentUser));
        }
        catch (Exception erro) when (erro is CryptographicException or FormatException)
        {
            return null;
        }
    }
}
