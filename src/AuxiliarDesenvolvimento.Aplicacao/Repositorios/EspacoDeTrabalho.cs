namespace AuxiliarDesenvolvimento.Aplicacao.Repositorios;

public sealed record RepositorioNoEspaco(Repositorio Repositorio, string Prefixo)
{
    public string Nome => Prefixo.Length == 0 ? Repositorio.NomeOriginal : Prefixo;

    public string CaminhoNoEspaco(string caminhoRelativo) =>
        Prefixo.Length == 0 ? caminhoRelativo : $"{Prefixo}/{caminhoRelativo}";
}

public sealed record LocalNoEspaco(RepositorioNoEspaco Repositorio, string CaminhoRelativo);

public sealed class EspacoDeTrabalho
{
    private EspacoDeTrabalho(Repositorio aberto, IReadOnlyList<RepositorioNoEspaco> repositorios)
    {
        Aberto = aberto;
        Repositorios = repositorios;
    }

    public Repositorio Aberto { get; }

    public IReadOnlyList<RepositorioNoEspaco> Repositorios { get; }

    public bool EhPacote => Aberto.EhPacote;

    public static EspacoDeTrabalho De(Repositorio aberto, Func<Guid, Repositorio?> buscar)
    {
        if (!aberto.EhPacote)
        {
            return new EspacoDeTrabalho(aberto, [new RepositorioNoEspaco(aberto, string.Empty)]);
        }

        var membros = aberto.Membros!
            .Select(buscar)
            .OfType<Repositorio>()
            .Select(membro => new RepositorioNoEspaco(membro, Prefixo(aberto.CaminhoLocal, membro.CaminhoLocal)))
            .OrderBy(membro => membro.Prefixo.Length == 0 ? 0 : 1)
            .ThenBy(membro => membro.Prefixo, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        return new EspacoDeTrabalho(aberto, membros);
    }

    public RepositorioNoEspaco? Buscar(Guid id) => Repositorios.FirstOrDefault(membro => membro.Repositorio.Id == id);

    public LocalNoEspaco? Localizar(string caminhoNoEspaco)
    {
        var caminho = caminhoNoEspaco.Replace('\\', '/');
        var dono = Repositorios
            .Where(membro => membro.Prefixo.Length == 0 || caminho.StartsWith($"{membro.Prefixo}/", StringComparison.OrdinalIgnoreCase))
            .MaxBy(membro => membro.Prefixo.Length);
        return dono is null ? null : new LocalNoEspaco(dono, dono.Prefixo.Length == 0 ? caminho : caminho[(dono.Prefixo.Length + 1)..]);
    }

    private static string Prefixo(string pasta, string caminho)
    {
        if (Caminhos.SaoIguais(pasta, caminho))
        {
            return string.Empty;
        }

        return Path.GetRelativePath(pasta, caminho).Replace('\\', '/').TrimEnd('/');
    }
}
