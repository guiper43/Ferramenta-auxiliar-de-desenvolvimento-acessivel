using System.IO;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed class RepositorioItemViewModel(Repositorio repositorio)
{
    public Guid Id => repositorio.Id;

    public string Nome => repositorio.NomeOriginal;

    public string CaminhoLocal => repositorio.CaminhoLocal;

    public bool PastaEncontrada { get; } = Directory.Exists(repositorio.CaminhoLocal);

    public bool EhPacote => repositorio.EhPacote;

    private string Tipo => repositorio.EhPacote ? $"pacote com {repositorio.Membros!.Count} repositórios, " : string.Empty;

    public string Situacao => PastaEncontrada ? string.Empty : "Pasta não encontrada. Use Localizar repositório.";

    public string DescricaoAcessivel => PastaEncontrada
        ? $"{Nome}, {Tipo}{CaminhoLocal}"
        : $"{Nome}, {Tipo}pasta não encontrada, {CaminhoLocal}";

    public override string ToString() => DescricaoAcessivel;
}
