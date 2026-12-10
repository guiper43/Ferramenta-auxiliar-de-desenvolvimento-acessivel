using CommunityToolkit.Mvvm.ComponentModel;

namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed partial class RepositorioDoGitItemViewModel(Guid id, string nome, string prefixo) : ObservableObject
{
    public Guid Id { get; } = id;

    public string Nome { get; } = nome;

    public string Prefixo { get; } = prefixo;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NomeAcessivel))]
    private string resumo = "carregando";

    public string NomeAcessivel => $"{Nome}, {Resumo}";

    public override string ToString() => NomeAcessivel;
}
