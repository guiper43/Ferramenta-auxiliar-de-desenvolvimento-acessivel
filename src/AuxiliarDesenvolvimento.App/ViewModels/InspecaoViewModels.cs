using System.Collections.ObjectModel;
using System.IO;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Depuracao;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed class QuadroViewModel(QuadroDaPilha quadro)
{
    public QuadroDaPilha Quadro { get; } = quadro;

    public string Descricao
    {
        get
        {
            var local = Quadro.Local;
            var classe = local.Classe[(local.Classe.LastIndexOf('.') + 1)..];
            var arquivo = local.Arquivo is null ? "sem arquivo de código" : Path.GetFileName(local.Arquivo);
            return $"{Quadro.Indice}: {classe}.{local.Metodo}, {arquivo}, linha {local.Linha}";
        }
    }
}

public sealed partial class VariavelViewModel : ObservableObject
{
    private readonly Func<long, Task<IReadOnlyList<VariavelInspecionada>>>? expandir;
    private bool carregado;

    [ObservableProperty]
    private bool estaExpandida;

    public VariavelViewModel(VariavelInspecionada variavel, Func<long, Task<IReadOnlyList<VariavelInspecionada>>> expandir)
    {
        Variavel = variavel;
        Descricao = string.IsNullOrEmpty(variavel.Tipo)
            ? $"{variavel.Nome}: {variavel.Valor}"
            : $"{variavel.Nome}: {variavel.Valor}, tipo {variavel.Tipo}";
        if (variavel.ObjetoId is not null)
        {
            this.expandir = expandir;
            Filhos.Add(Aviso("Carregando campos."));
        }
    }

    private VariavelViewModel(string aviso)
    {
        Variavel = new VariavelInspecionada(string.Empty, string.Empty, aviso, null);
        Descricao = aviso;
        carregado = true;
    }

    public VariavelInspecionada Variavel { get; }

    public string Descricao { get; }

    public ObservableCollection<VariavelViewModel> Filhos { get; } = [];

    public static VariavelViewModel Aviso(string texto) => new(texto);

    partial void OnEstaExpandidaChanged(bool value)
    {
        if (value && !carregado && expandir is not null && Variavel.ObjetoId is { } objetoId)
        {
            carregado = true;
            _ = CarregarFilhosAsync(objetoId);
        }
    }

    private async Task CarregarFilhosAsync(long objetoId)
    {
        try
        {
            var campos = await expandir!(objetoId);
            Filhos.Clear();
            foreach (var campo in campos)
            {
                Filhos.Add(new VariavelViewModel(campo, expandir));
            }

            if (Filhos.Count == 0)
            {
                Filhos.Add(Aviso("Sem campos."));
            }
        }
        catch (FalhaDeOperacaoException falha)
        {
            Filhos.Clear();
            Filhos.Add(Aviso($"Não foi possível expandir: {falha.Message}"));
            carregado = false;
        }
    }
}
