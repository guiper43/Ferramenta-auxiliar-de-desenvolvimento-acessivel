using System.Collections.ObjectModel;
using System.Diagnostics;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Execucoes;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.App.Servicos;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed partial class MainWindowViewModel(
    CadastroDeRepositorios cadastro,
    CentralDeExecucoes central,
    PublicacaoDoContextPath publicacao,
    IDialogos dialogos,
    Notificador notificador,
    ExecucoesViewModel execucoes,
    CodigoViewModel codigo,
    DepuracaoViewModel depuracao,
    AplicacaoViewModel aplicacao) : ObservableObject
{
    private const string NomeDoAplicativo = "Ferramenta auxiliar de desenvolvimento acessível";
    private const string SiglaDoAplicativo = "FADDA";
    private static readonly TimeSpan PrazoDoFechamento = TimeSpan.FromSeconds(30);

    private AmbienteDoRepositorio? ambiente;
    private bool fechandoRepositorio;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AbrirRepositorioCommand), nameof(LocalizarCommand), nameof(RemoverCommand))]
    private RepositorioItemViewModel? repositorioSelecionado;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TemRepositorioAberto), nameof(Titulo))]
    private RepositorioItemViewModel? repositorioAberto;

    [ObservableProperty]
    private string descricaoDaLista = string.Empty;

    public event EventHandler<RepositorioItemViewModel?>? FocoNaListaSolicitado;

    public event EventHandler? AmbienteAberto;

    public bool TemRepositorioAberto => RepositorioAberto is not null;

    public string Titulo => RepositorioAberto is { } aberto ? $"{aberto.Nome} - {SiglaDoAplicativo}" : $"{NomeDoAplicativo} ({SiglaDoAplicativo})";

    public ObservableCollection<RepositorioItemViewModel> Repositorios { get; } = [];

    public string PastaDePublicacao => publicacao.PastaDoOneDrive ?? "OneDrive não encontrado";

    public Notificador Notificador => notificador;

    public ExecucoesViewModel Execucoes => execucoes;

    public CodigoViewModel Codigo => codigo;

    public DepuracaoViewModel Depuracao => depuracao;

    public AplicacaoViewModel Aplicacao => aplicacao;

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
    }

    private bool TemRepositorioSelecionado() => RepositorioSelecionado is not null;

    [RelayCommand(CanExecute = nameof(TemRepositorioSelecionado))]
    private void AbrirRepositorio()
    {
        if (RepositorioAberto is not null)
        {
            return;
        }

        if (RepositorioSelecionado is not { } selecionado)
        {
            Informar("Selecione um repositório na lista antes de abri-lo.");
            return;
        }

        ambiente = new AmbienteDoRepositorio(selecionado.Id);
        RepositorioAberto = selecionado;
        ExibirAmbiente(ambiente);
        AmbienteAberto?.Invoke(this, EventArgs.Empty);
        Informar($"{selecionado.Nome} aberto.");
    }

    public async Task<bool> FecharRepositorioAsync()
    {
        if (ambiente is not { } aberto || RepositorioAberto is not { } item)
        {
            return true;
        }

        if (fechandoRepositorio)
        {
            Informar($"{item.Nome} já está sendo fechado.");
            return false;
        }

        fechandoRepositorio = true;
        aberto.Fechando = true;
        var operacoes = central.IniciarFechamento(aberto.IdDoRepositorio);
        depuracao.IniciarFechamento();
        execucoes.PodeEscolherFerramenta = false;
        try
        {
            var depuracaoAtiva = depuracao.HaSessaoAtiva;
            var aplicacaoDoFadda = central.Obter(aberto.IdDoRepositorio, TipoDeExecucao.Aplicacao)?.EmExecucao == true;
            if (operacoes.Count > 0 || depuracaoAtiva)
            {
                if (!ConfirmarFechamento(item.Nome, operacoes, depuracaoAtiva, aplicacaoDoFadda))
                {
                    var falhaPendente = execucoes.ConsumirFalhasDasGravacoes() is { } falha ? $" {falha}" : string.Empty;
                    Informar($"Fechamento cancelado. {item.Nome} continua aberto.{falhaPendente}");
                    return false;
                }

                Informar($"Fechando {item.Nome}.");
            }

            if (!await codigo.Editor.FecharAsync())
            {
                Informar($"Fechamento cancelado. {item.Nome} continua aberto.");
                return false;
            }

            var inicio = Stopwatch.StartNew();
            var encerramentoDoRestante = Task.WhenAll(depuracao.FecharRepositorioAsync(), aplicacao.GravacaoDoPerfil, execucoes.GravacaoDaFerramenta, execucoes.GravacaoDaPastaDeLogs, execucoes.GravacaoDoContextPath);
            var resultado = await central.CancelarEAguardarAsync(aberto.IdDoRepositorio, Restante(PrazoDoFechamento - inicio.Elapsed));
            if (resultado.Sucesso)
            {
                resultado = await AguardarEncerramentoAsync(encerramentoDoRestante, Restante(PrazoDoFechamento - inicio.Elapsed));
            }

            if (execucoes.ConsumirFalhasDasGravacoes() is { } falhaDaGravacao)
            {
                resultado = Resultado.Falha(resultado.Sucesso ? falhaDaGravacao : $"{resultado.Mensagem} {falhaDaGravacao}");
            }

            if (!resultado.Sucesso)
            {
                codigo.Editor.RetomarEdicao();
                var depuracaoDesconectada = depuracaoAtiva && !depuracao.HaSessaoAtiva ? " A depuração não está mais ativa." : string.Empty;
                Informar($"{item.Nome} continua aberto. {resultado.Mensagem}{depuracaoDesconectada} Tente fechar de novo.");
                return false;
            }

            ambiente = null;
            RepositorioAberto = null;
            ExibirAmbiente(null);
            RepositorioSelecionado = Repositorios.FirstOrDefault(repositorio => repositorio.Id == item.Id) ?? Repositorios.FirstOrDefault();
            SolicitarFocoNaLista();
            Informar($"{item.Nome} fechado.");
            return true;
        }
        finally
        {
            aberto.Fechando = false;
            execucoes.PodeEscolherFerramenta = true;
            central.ConcluirFechamento(aberto.IdDoRepositorio);
            depuracao.ConcluirFechamento();
            fechandoRepositorio = false;
        }
    }

    private static TimeSpan Restante(TimeSpan prazo) => prazo > TimeSpan.Zero ? prazo : TimeSpan.Zero;

    private static async Task<Resultado> AguardarEncerramentoAsync(Task encerramento, TimeSpan prazoRestante)
    {
        if (await Task.WhenAny(encerramento, Task.Delay(prazoRestante)) != encerramento)
        {
            return Resultado.Falha($"A desconexão da depuração ou a gravação da ferramenta de build ou do ContextPath não terminou em {PrazoDoFechamento.TotalSeconds} segundos.");
        }

        try
        {
            await encerramento;
            return Resultado.Ok("Encerramento concluído.");
        }
        catch (Exception falha)
        {
            return Resultado.Falha($"A desconexão da depuração ou a gravação da ferramenta de build ou do ContextPath falhou: {falha.Message}");
        }
    }

    private bool ConfirmarFechamento(string nome, IReadOnlyList<string> operacoes, bool depuracaoAtiva, bool aplicacaoDoFadda)
    {
        var emAndamento = operacoes.Count > 0 ? $" Serão cancelados: {string.Join(" e ", operacoes)}." : string.Empty;
        var desconexao = !depuracaoAtiva
            ? string.Empty
            : aplicacaoDoFadda
                ? " A depuração será desconectada e a aplicação iniciada pelo FADDA será parada."
                : " A depuração será desconectada; a aplicação depurada continua em execução.";
        return dialogos.Confirmar("Fechar repositório", $"{nome} tem atividades em andamento.{emAndamento}{desconexao} Fechar o repositório mesmo assim?");
    }

    private void ExibirAmbiente(AmbienteDoRepositorio? aberto)
    {
        execucoes.Exibir(aberto);
        codigo.Exibir(aberto);
        depuracao.Exibir(aberto);
        aplicacao.Exibir(aberto);
    }

    [RelayCommand]
    private async Task AdicionarAsync()
    {
        await ExecutarAsync(async () =>
        {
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
            if (dialogos.ConfirmarCadastro(proposta, (nome, caminho) => cadastro.CalcularDestino(proposta, nome, caminho)) is not { } escolha)
            {
                Informar("Cadastro cancelado.");
                return;
            }

            var adicionado = await cadastro.AdicionarAsync(proposta, escolha.NomeOriginal, escolha.CaminhoExistente);
            Informar(adicionado.Mensagem);
            if (adicionado.Sucesso)
            {
                AtualizarTela(adicionado.Valor!.Id);
                SolicitarFocoNaLista();
            }
        });
    }

    [RelayCommand(CanExecute = nameof(TemRepositorioSelecionado))]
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

    [RelayCommand(CanExecute = nameof(TemRepositorioSelecionado))]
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
        DescricaoDaLista = Repositorios.Count == 0
            ? "Nenhum repositório cadastrado. Use Adicionar repositório."
            : "Enter abre o repositório selecionado. Delete remove o cadastro.";
    }

    private void SolicitarFocoNaLista() => FocoNaListaSolicitado?.Invoke(this, RepositorioSelecionado);

    private void Informar(string mensagem) => notificador.Informar(mensagem);
}
