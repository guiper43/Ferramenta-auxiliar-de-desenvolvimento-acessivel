using System.Collections.ObjectModel;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.App.Servicos;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed partial class MainWindowViewModel(
    CadastroDeRepositorios cadastro,
    IDialogos dialogos,
    Notificador notificador,
    ExecucoesViewModel execucoes) : ObservableObject
{
    private const string PastaNaoDefinida = "Não definida";

    [ObservableProperty]
    private RepositorioItemViewModel? repositorioSelecionado;

    [ObservableProperty]
    private string pastaDePublicacao = PastaNaoDefinida;

    [ObservableProperty]
    private string descricaoDaLista = string.Empty;

    public event EventHandler<RepositorioItemViewModel?>? FocoNaListaSolicitado;

    public ObservableCollection<RepositorioItemViewModel> Repositorios { get; } = [];

    public Notificador Notificador => notificador;

    public ExecucoesViewModel Execucoes => execucoes;

    partial void OnRepositorioSelecionadoChanged(RepositorioItemViewModel? value) => execucoes.Selecionar(value?.Id);

    [RelayCommand]
    private async Task CarregarAsync()
    {
        await ExecutarAsync(async () =>
        {
            var recuperado = await cadastro.CarregarAsync();
            AtualizarTela(null);
            var resumo = Repositorios.Count == 0
                ? "Nenhum repositório cadastrado. Use Adicionar repositório."
                : $"{Repositorios.Count} repositório(s) cadastrado(s).";
            Informar(recuperado
                ? $"O cadastro foi recuperado da cópia de segurança porque o arquivo principal estava corrompido. {resumo}"
                : resumo);
        });
        SolicitarFocoNaLista();
    }

    [RelayCommand]
    private async Task AdicionarAsync()
    {
        await ExecutarAsync(async () =>
        {
            if (cadastro.PastaDePublicacao is null && !await EscolherPastaDePublicacaoAsync())
            {
                return;
            }

            if (dialogos.EscolherPasta("Escolha a pasta do repositório Git") is not { } pasta)
            {
                return;
            }

            var analise = await cadastro.AnalisarPastaAsync(pasta);
            if (!analise.Sucesso)
            {
                Informar(analise.Mensagem);
                return;
            }

            var proposta = analise.Valor!;
            if (dialogos.ConfirmarCadastro(proposta, nome => cadastro.CalcularDestino(proposta, nome)) is not { } nomeOriginal)
            {
                Informar("Cadastro cancelado.");
                return;
            }

            var adicionado = await cadastro.AdicionarAsync(proposta, nomeOriginal);
            Informar(adicionado.Mensagem);
            if (adicionado.Sucesso)
            {
                AtualizarTela(adicionado.Valor!.Id);
                SolicitarFocoNaLista();
            }
        });
    }

    [RelayCommand]
    private async Task LocalizarAsync()
    {
        await ExecutarAsync(async () =>
        {
            if (RepositorioSelecionado is not { } selecionado)
            {
                Informar("Selecione um repositório na lista antes de localizá-lo.");
                return;
            }

            if (dialogos.EscolherPasta($"Escolha a nova pasta de {selecionado.Nome}") is not { } pasta)
            {
                return;
            }

            var localizado = await cadastro.LocalizarAsync(selecionado.Id, pasta);
            Informar(localizado.Mensagem);
            AtualizarTela(selecionado.Id);
            SolicitarFocoNaLista();
        });
    }

    [RelayCommand]
    private async Task RemoverAsync()
    {
        await ExecutarAsync(async () =>
        {
            if (RepositorioSelecionado is not { } selecionado)
            {
                Informar("Selecione um repositório na lista antes de removê-lo.");
                return;
            }

            var confirmado = dialogos.Confirmar(
                "Remover cadastro",
                $"Remover o cadastro de {selecionado.Nome}? Os arquivos do repositório e do ContextPath não serão apagados.");
            if (!confirmado)
            {
                Informar("Remoção cancelada.");
                return;
            }

            var indice = Repositorios.IndexOf(selecionado);
            var proximo = Repositorios.ElementAtOrDefault(indice + 1) ?? Repositorios.ElementAtOrDefault(indice - 1);
            var removido = await cadastro.RemoverAsync(selecionado.Id);
            Informar(removido.Mensagem);
            AtualizarTela(proximo?.Id);
            SolicitarFocoNaLista();
        });
    }

    [RelayCommand]
    private async Task AlterarPastaDePublicacaoAsync()
    {
        await ExecutarAsync(EscolherPastaDePublicacaoAsync);
    }

    private async Task<bool> EscolherPastaDePublicacaoAsync()
    {
        if (dialogos.EscolherPasta("Escolha a pasta de publicação dos ContextPath") is not { } pasta)
        {
            Informar(cadastro.PastaDePublicacao is null
                ? "A pasta de publicação continua não definida."
                : "A pasta de publicação não foi alterada.");
            return false;
        }

        var resultado = await cadastro.AlterarPastaDePublicacaoAsync(pasta);
        Informar(resultado.Mensagem);
        AtualizarTela(RepositorioSelecionado?.Id);
        return resultado.Sucesso;
    }

    private async Task ExecutarAsync(Func<Task> acao)
    {
        try
        {
            await acao();
        }
        catch (FalhaDeOperacaoException falha)
        {
            Informar(falha.Message);
        }
    }

    private void AtualizarTela(Guid? idSelecionado)
    {
        Repositorios.Clear();
        foreach (var repositorio in cadastro.Repositorios.OrderBy(repositorio => repositorio.NomeOriginal, StringComparer.CurrentCultureIgnoreCase))
        {
            Repositorios.Add(new RepositorioItemViewModel(repositorio));
        }

        RepositorioSelecionado = Repositorios.FirstOrDefault(item => item.Id == idSelecionado) ?? Repositorios.FirstOrDefault();
        PastaDePublicacao = cadastro.PastaDePublicacao ?? PastaNaoDefinida;
        execucoes.Selecionar(RepositorioSelecionado?.Id);
        DescricaoDaLista = Repositorios.Count == 0
            ? "Nenhum repositório cadastrado. Use Adicionar repositório."
            : "Delete remove o cadastro selecionado.";
    }

    private void SolicitarFocoNaLista() => FocoNaListaSolicitado?.Invoke(this, RepositorioSelecionado);

    private void Informar(string mensagem) => notificador.Informar(mensagem);
}
