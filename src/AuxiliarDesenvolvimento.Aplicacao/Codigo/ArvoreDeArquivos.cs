namespace AuxiliarDesenvolvimento.Aplicacao.Codigo;

public sealed record NoDeArquivo(string Nome, string CaminhoRelativo, bool EhPasta, IReadOnlyList<string> PastasReais, IReadOnlyList<NoDeArquivo> Filhos)
{
    public bool Representa(string caminhoRelativo) =>
        EhPasta ? PastasReais.Contains(caminhoRelativo, StringComparer.Ordinal) : CaminhoRelativo.Equals(caminhoRelativo, StringComparison.Ordinal);
}

public static class ArvoreDeArquivos
{
    public static IReadOnlyList<NoDeArquivo> Montar(IEnumerable<string> arquivosRelativos)
    {
        var raiz = new PastaEmMontagem();
        foreach (var arquivo in arquivosRelativos)
        {
            var partes = arquivo.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (partes.Length == 0)
            {
                continue;
            }

            var pasta = raiz;
            foreach (var nomeDaPasta in partes[..^1])
            {
                pasta = pasta.Subpasta(nomeDaPasta);
            }

            pasta.Arquivos.Add(partes[^1]);
        }

        return Converter(raiz, string.Empty);
    }

    private static List<NoDeArquivo> Converter(PastaEmMontagem pasta, string caminho)
    {
        var pastas = pasta.Subpastas
            .OrderBy(subpasta => subpasta.Key, StringComparer.OrdinalIgnoreCase)
            .Select(subpasta => ConverterPasta(subpasta.Key, subpasta.Value, caminho));
        var arquivos = pasta.Arquivos
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.OrdinalIgnoreCase)
            .Select(nome => new NoDeArquivo(nome, Juntar(caminho, nome), false, [], []));
        return [.. pastas, .. arquivos];
    }

    private static NoDeArquivo ConverterPasta(string nome, PastaEmMontagem pasta, string caminhoDoPai)
    {
        var caminho = Juntar(caminhoDoPai, nome);
        var nomeExibido = nome;
        var pastasReais = new List<string> { caminho };
        while (pasta.Arquivos.Count == 0 && pasta.Subpastas.Count == 1)
        {
            var (nomeDaUnica, unica) = pasta.Subpastas.Single();
            nomeExibido = $"{nomeExibido}/{nomeDaUnica}";
            caminho = Juntar(caminho, nomeDaUnica);
            pastasReais.Add(caminho);
            pasta = unica;
        }

        return new NoDeArquivo(nomeExibido, caminho, true, pastasReais, Converter(pasta, caminho));
    }

    private static string Juntar(string caminho, string nome) => caminho.Length == 0 ? nome : $"{caminho}/{nome}";

    private sealed class PastaEmMontagem
    {
        public Dictionary<string, PastaEmMontagem> Subpastas { get; } = new(StringComparer.Ordinal);

        public List<string> Arquivos { get; } = [];

        public PastaEmMontagem Subpasta(string nome)
        {
            if (!Subpastas.TryGetValue(nome, out var subpasta))
            {
                subpasta = new PastaEmMontagem();
                Subpastas[nome] = subpasta;
            }

            return subpasta;
        }
    }
}
