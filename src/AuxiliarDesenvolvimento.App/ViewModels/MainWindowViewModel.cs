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
    AplicacaoViewModel aplicacao,
    GitViewModel git) : ObservableObject
{
    private const string NomeDoAplicativo = "Ferramenta auxiliar de desenvolvimento acessível";
    private const string SiglaDoAplicativo = "FADDA";
    private static readonly TimeSpan PrazoDoFechamento = TimeSpan.FromSeconds(30);

    private AmbienteDoRepositorio? ambiente;
    private AmbienteDoRepositorio? ambienteAtivo;
    private bool fechandoRepositorio;
    private bool trocandoAtivo;
    private readonly Stack<IReadOnlyList<Repositorio>> remocoesDesfaziveis = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AbrirRepositorioCommand), nameof(LocalizarCommand), nameof(RemoverCommand))]
    private RepositorioItemViewModel? repositorioSelecionado;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TemRepositorioAberto), nameof(Titulo))]
    private RepositorioItemViewModel? repositorioAberto;

    [ObservableProperty]
    private string descricaoDaLista = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EhPacoteAberto), nameof(Titulo), nameof(DescricaoDoRepositorioAtivo))]
    private string? nomeDoRepositorioAtivo;

    public bool EhPacoteAberto => NomeDoRepositorioAtivo is not null;

    public string DescricaoDoRepositorioAtivo => NomeDoRepositorioAtivo is { } nome ? $"Repositório ativo: {nome}" : string.Empty;

    public event EventHandler<RepositorioItemViewModel?>? FocoNaListaSolicitado;

    public event EventHandler? AmbienteAberto;

    public bool TemRepositorioAberto => RepositorioAberto is not null;

    public string Titulo => RepositorioAberto is { } aberto
        ? NomeDoRepositorioAtivo is { } ativo ? $"{aberto.Nome}, ativo {ativo} - {SiglaDoAplicativo}" : $"{aberto.Nome} - {SiglaDoAplicativo}"
        : $"{NomeDoAplicativo} ({SiglaDoAplicativo})";

    public ObservableCollection<RepositorioItemViewModel> Repositorios { get; } = [];

    public string PastaDePublicacao => publicacao.PastaDoOneDrive ?? "OneDrive não encontrado";

    public Notificador Notificador => notificador;

    public ExecucoesViewModel Execucoes => execucoes;

    public CodigoViewModel Codigo => codigo;

    public DepuracaoViewModel Depuracao => depuracao;

    public AplicacaoViewModel Aplicacao => aplicacao;

    public GitViewModel Git => git;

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
    private async Task AbrirRepositorioAsync()
    {
        if (RepositorioAberto is not null || abrindo)
        {
            return;
        }

        if (RepositorioSelecionado is not { } selecionado)
        {
            Informar("Selecione um repositório na lista antes de abri-lo.");
            return;
        }

        abrindo = true;
        try
        {
            var novidades = await SincronizarPacoteAsync(selecionado.Id);
            if (RepositorioAberto is not null || cadastro.Buscar(selecionado.Id) is not { } repositorio)
            {
                return;
            }

            ambiente = new AmbienteDoRepositorio(selecionado.Id);
            ambienteAtivo = repositorio is { EhPacote: true, IdDoAtivo: { } idDoAtivo } ? new AmbienteDoRepositorio(idDoAtivo) : ambiente;
            NomeDoRepositorioAtivo = repositorio.EhPacote ? cadastro.Buscar(ambienteAtivo.IdDoRepositorio)?.NomeOriginal : null;
            RepositorioAberto = selecionado;
            ExibirAmbiente(ambiente, ambienteAtivo);
            AmbienteAberto?.Invoke(this, EventArgs.Empty);
            var ativo = NomeDoRepositorioAtivo is { } nome ? $" Repositório ativo: {nome}." : string.Empty;
            Informar($"{selecionado.Nome} aberto.{ativo}{novidades}");
        }
        finally
        {
            abrindo = false;
        }
    }

    private bool abrindo;

    private async Task<string> SincronizarPacoteAsync(Guid id)
    {
        try
        {
            var sincronizado = await cadastro.SincronizarPacoteAsync(id);
            return sincronizado.Mensagem.Length == 0 ? string.Empty : $" {sincronizado.Mensagem}";
        }
        catch (FalhaDeOperacaoException falha)
        {
            return $" {falha.Message}";
        }
    }

    [RelayCommand]
    private async Task EscolherRepositorioAtivoAsync()
    {
        if (ambiente is not { Fechando: false } aberto || cadastro.EspacoDe(aberto.IdDoRepositorio) is not { EhPacote: true } espaco)
        {
            Informar("A escolha do repositório ativo vale só para pacotes de repositórios.");
            return;
        }

        if (trocandoAtivo || fechandoRepositorio)
        {
            Informar("Aguarde a operação em andamento.");
            return;
        }

        var opcoes = espaco.Repositorios
            .Select(membro => membro.Nome.Replace("_", "__", StringComparison.Ordinal) + (membro.Repositorio.Id == ambienteAtivo?.IdDoRepositorio ? ", ativo" : string.Empty))
            .ToList();
        if (dialogos.Escolher("Repositório ativo", "Escolha o repositório usado por build, execução, debug e testes.", opcoes) is not { } indice
            || espaco.Repositorios.ElementAtOrDefault(indice) is not { } escolhido)
        {
            Informar("Repositório ativo mantido.");
            return;
        }

        await TrocarRepositorioAtivoAsync(aberto, escolhido.Repositorio);
    }

    private async Task TrocarRepositorioAtivoAsync(AmbienteDoRepositorio aberto, Repositorio escolhido)
    {
        if (ambienteAtivo is not { } atual || atual.IdDoRepositorio == escolhido.Id)
        {
            Informar($"{escolhido.NomeOriginal} já é o repositório ativo.");
            return;
        }

        var emAndamento = central.EmAndamento(atual.IdDoRepositorio);
        if (emAndamento.Count > 0 || depuracao.HaSessaoAtiva)
        {
            var atividades = depuracao.HaSessaoAtiva ? [.. emAndamento, "depuração"] : emAndamento;
            Informar($"Pare {string.Join(" e ", atividades)} de {NomeDoRepositorioAtivo} antes de trocar o repositório ativo.");
            return;
        }

        trocandoAtivo = true;
        atual.Fechando = true;
        var trocado = false;
        try
        {
            await Task.WhenAll(aplicacao.GravacaoDoPerfil, aplicacao.GravacaoDasVariaveis, execucoes.GravacaoDaFerramenta, execucoes.GravacaoDoContextPath);
            if (execucoes.ConsumirFalhasDasGravacoes() is { } falha)
            {
                Informar($"Repositório ativo mantido. {falha}");
                return;
            }

            var definido = await cadastro.DefinirAtivoAsync(aberto.IdDoRepositorio, escolhido.Id);
            if (!definido.Sucesso || !ReferenceEquals(ambiente, aberto))
            {
                Informar(definido.Mensagem);
                return;
            }

            trocado = true;
            ambienteAtivo = new AmbienteDoRepositorio(escolhido.Id);
            NomeDoRepositorioAtivo = escolhido.NomeOriginal;
            execucoes.Exibir(ambienteAtivo);
            depuracao.Exibir(ambienteAtivo);
            aplicacao.Exibir(ambienteAtivo);
            codigo.TrocarAtivo(ambienteAtivo);
            Informar(definido.Mensagem);
        }
        catch (FalhaDeOperacaoException falha)
        {
            Informar(falha.Message);
        }
        finally
        {
            if (!trocado && !fechandoRepositorio)
            {
                atual.Fechando = false;
            }

            trocandoAtivo = false;
        }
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

        if (trocandoAtivo)
        {
            Informar("Aguarde a troca do repositório ativo.");
            return false;
        }

        fechandoRepositorio = true;
        var ativo = ambienteAtivo ?? aberto;
        aberto.Fechando = true;
        ativo.Fechando = true;
        var operacoes = central.IniciarFechamento(ativo.IdDoRepositorio);
        if (git.OperacaoCancelavelEmAndamento is { } operacaoDoGit)
        {
            operacoes = [.. operacoes, $"{operacaoDoGit} do Git"];
        }

        depuracao.IniciarFechamento();
        execucoes.PodeEscolherFerramenta = false;
        try
        {
            var depuracaoAtiva = depuracao.HaSessaoAtiva;
            var aplicacaoDoFadda = central.Obter(ativo.IdDoRepositorio, TipoDeExecucao.Aplicacao)?.EmExecucao == true;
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
            var encerramentoDoRestante = Task.WhenAll(depuracao.FecharRepositorioAsync(), git.CancelarEAguardarAsync(), aplicacao.GravacaoDoPerfil, aplicacao.GravacaoDasVariaveis, execucoes.GravacaoDaFerramenta, execucoes.GravacaoDoContextPath);
            var resultado = await central.CancelarEAguardarAsync(ativo.IdDoRepositorio, Restante(PrazoDoFechamento - inicio.Elapsed));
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
            ambienteAtivo = null;
            NomeDoRepositorioAtivo = null;
            RepositorioAberto = null;
            ExibirAmbiente(null, null);
            RepositorioSelecionado = Repositorios.FirstOrDefault(repositorio => repositorio.Id == item.Id) ?? Repositorios.FirstOrDefault();
            SolicitarFocoNaLista();
            Informar($"{item.Nome} fechado.");
            return true;
        }
        finally
        {
            aberto.Fechando = false;
            ativo.Fechando = false;
            execucoes.PodeEscolherFerramenta = true;
            central.ConcluirFechamento(ativo.IdDoRepositorio);
            depuracao.ConcluirFechamento();
            fechandoRepositorio = false;
            if (ReferenceEquals(ambiente, aberto))
            {
                _ = git.AtualizarAsync(anunciar: false);
            }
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

    private void ExibirAmbiente(AmbienteDoRepositorio? aberto, AmbienteDoRepositorio? ativo)
    {
        execucoes.Exibir(ativo);
        codigo.Exibir(aberto, ativo);
        depuracao.Exibir(ativo);
        aplicacao.Exibir(ativo);
        git.Exibir(aberto);
    }

    [RelayCommand]
    private async Task AdicionarAsync()
    {
        await ExecutarAsync(async () =>
        {
            var origem = dialogos.Escolher("Adicionar repositório", "Use uma pasta que já está no computador ou clone um repositório via Git.",
                ["Usar _pasta existente", "Clonar via _Git"]);
            var pasta = origem switch
            {
                0 => dialogos.EscolherPasta("Escolha a pasta do repositório Git"),
                1 => dialogos.ClonarRepositorio(),
                _ => null,
            };
            if (pasta is null)
            {
                return;
            }
            if (origem == 1)
            {
                Informar($"Repositório clonado em {pasta}. Confirme o cadastro; cancelar o cadastro mantém a pasta clonada.");
            }

            var analise = await cadastro.AnalisarPastaAsync(pasta);
            if (!analise.Sucesso)
            {
                Informar(analise.Mensagem);
                return;
            }

            var proposta = analise.Valor!;
            if (proposta.Membros is { Count: > 0 })
            {
                if (!dialogos.Confirmar("Cadastrar pacote", $"{analise.Mensagem} Cadastrar a pasta como um pacote, com cada repositório separado na árvore e no Git?"))
                {
                    Informar("Cadastro cancelado.");
                    return;
                }

                var pacote = await cadastro.AdicionarPacoteAsync(proposta);
                Informar(pacote.Mensagem);
                if (pacote.Sucesso)
                {
                    AtualizarTela(pacote.Valor!.Id);
                    SolicitarFocoNaLista();
                }

                return;
            }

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
                selecionado.EhPacote
                    ? $"Remover o cadastro do pacote {selecionado.Nome} e dos seus repositórios? Nenhum arquivo será apagado."
                    : $"Remover o cadastro de {selecionado.Nome}? Os arquivos do repositório e do ContextPath não serão apagados.");
            if (!confirmado)
            {
                Informar("Remoção cancelada.");
                return;
            }

            var indice = Repositorios.IndexOf(selecionado);
            var proximo = Repositorios.ElementAtOrDefault(indice + 1) ?? Repositorios.ElementAtOrDefault(indice - 1);
            var cadastros = cadastro.CadastrosRemovidosJunto(selecionado.Id);
            var removido = await cadastro.RemoverAsync(selecionado.Id);
            if (removido.Sucesso && cadastros.Count > 0)
            {
                remocoesDesfaziveis.Push(cadastros);
                Informar($"{removido.Mensagem} Ctrl+Z na lista desfaz.");
            }
            else
            {
                Informar(removido.Mensagem);
            }

            AtualizarTela(proximo?.Id);
            SolicitarFocoNaLista();
        });
    }

    [RelayCommand]
    private async Task DesfazerRemocaoAsync()
    {
        await ExecutarAsync(async () =>
        {
            if (!remocoesDesfaziveis.TryPeek(out var cadastros))
            {
                Informar("Não há remoção de cadastro para desfazer.");
                return;
            }

            var restaurado = await cadastro.RestaurarAsync(cadastros);
            if (restaurado.Sucesso || cadastro.HaConflitoAoRestaurar(cadastros))
            {
                remocoesDesfaziveis.Pop();
            }
            Informar(restaurado.Mensagem);
            AtualizarTela(restaurado.Sucesso ? cadastros.First(repositorio => repositorio.IdDoPacote is null).Id : RepositorioSelecionado?.Id);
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
        foreach (var repositorio in cadastro.Principais.OrderBy(repositorio => repositorio.NomeOriginal, StringComparer.CurrentCultureIgnoreCase))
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
