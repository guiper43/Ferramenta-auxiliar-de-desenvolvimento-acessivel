using AuxiliarDesenvolvimento.Aplicacao.Codigo;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed partial class NoDaArvoreViewModel : ObservableObject
{
    [ObservableProperty]
    private bool estaExpandida;

    [ObservableProperty]
    private bool estaSelecionado;

    public NoDaArvoreViewModel(NoDeArquivo no, NoDaArvoreViewModel? pai)
    {
        No = no;
        Pai = pai;
        Filhos = [.. no.Filhos.Select(filho => new NoDaArvoreViewModel(filho, this))];
    }

    public NoDeArquivo No { get; }

    public string Nome => No.Nome;

    public string CaminhoRelativo => No.CaminhoRelativo;

    public bool EhPasta => No.EhPasta;

    public NoDaArvoreViewModel? Pai { get; }

    public IReadOnlyList<NoDaArvoreViewModel> Filhos { get; }

    public IEnumerable<NoDaArvoreViewModel> Ancestrais()
    {
        for (var atual = Pai; atual is not null; atual = atual.Pai)
        {
            yield return atual;
        }
    }

    public IEnumerable<NoDaArvoreViewModel> ComDescendentes() =>
        Filhos.SelectMany(filho => filho.ComDescendentes()).Prepend(this);
}
