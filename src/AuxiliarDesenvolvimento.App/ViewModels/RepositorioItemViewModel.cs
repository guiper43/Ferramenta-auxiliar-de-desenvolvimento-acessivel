using System.IO;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed class RepositorioItemViewModel(Repositorio repositorio)
{
    public Guid Id => repositorio.Id;

    public string Nome => repositorio.NomeOriginal;

    public string CaminhoLocal => repositorio.CaminhoLocal;

    public string DestinoContextPath => repositorio.DestinoContextPath;

    public bool PastaEncontrada { get; } = Directory.Exists(repositorio.CaminhoLocal);

    public string Situacao => PastaEncontrada ? string.Empty : "Pasta não encontrada. Use Localizar repositório.";

    public string DescricaoAcessivel => PastaEncontrada
        ? $"{Nome}, {CaminhoLocal}"
        : $"{Nome}, pasta não encontrada, {CaminhoLocal}";

    public override string ToString() => DescricaoAcessivel;
}
