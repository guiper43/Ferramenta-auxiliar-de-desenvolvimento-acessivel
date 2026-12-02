using AuxiliarDesenvolvimento.Infraestrutura.Ambiente;

namespace AuxiliarDesenvolvimento.Infraestrutura.Tests.Ambiente;

public class PastaDoOneDriveTests
{
    private readonly string pessoal = Directory.CreateTempSubdirectory("onedrive-pessoal").FullName;
    private readonly string corporativo = Directory.CreateTempSubdirectory("onedrive-corporativo").FullName;

    [Fact]
    public void PrefereOOneDriveCorporativo()
    {
        var variaveis = new Dictionary<string, string?> { ["OneDriveCommercial"] = corporativo, ["OneDrive"] = pessoal };

        Assert.Equal(corporativo, PastaDoOneDrive.Localizar(variaveis.GetValueOrDefault));
    }

    [Fact]
    public void UsaOOneDrivePessoalQuandoNaoHaCorporativo()
    {
        var variaveis = new Dictionary<string, string?> { ["OneDrive"] = pessoal };

        Assert.Equal(pessoal, PastaDoOneDrive.Localizar(variaveis.GetValueOrDefault));
    }

    [Fact]
    public void IgnoraPastaInexistente()
    {
        var variaveis = new Dictionary<string, string?> { ["OneDriveCommercial"] = Path.Combine(corporativo, "removida"), ["OneDrive"] = pessoal };

        Assert.Equal(pessoal, PastaDoOneDrive.Localizar(variaveis.GetValueOrDefault));
    }

    [Fact]
    public void IgnoraCaminhoRelativoMesmoQuandoExiste()
    {
        var variaveis = new Dictionary<string, string?> { ["OneDriveCommercial"] = ".", ["OneDrive"] = pessoal };

        Assert.Equal(pessoal, PastaDoOneDrive.Localizar(variaveis.GetValueOrDefault));
    }

    [Fact]
    public void RetornaNuloSemOneDrive()
    {
        Assert.Null(PastaDoOneDrive.Localizar(_ => null));
    }
}
