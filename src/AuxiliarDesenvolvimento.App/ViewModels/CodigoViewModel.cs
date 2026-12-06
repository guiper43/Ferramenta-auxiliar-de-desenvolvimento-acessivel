using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Codigo;
using AuxiliarDesenvolvimento.Aplicacao.Depuracao;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.App.Editor;
using AuxiliarDesenvolvimento.App.Servicos;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed partial class CodigoViewModel(
    ArquivosDeCodigo arquivos,
    PontosDeParada pontosDeParada,
    SessaoDeDepuracao sessao,
    CadastroDeRepositorios cadastro,
    IDialogos dialogos,
    Notificador notificador,
    IEditorEmJanela editorEmJanela) : ObservableObject
{
    private const string MensagemSemArquivo = "Nenhum arquivo aberto. Use Alt+1 para ir à árvore de arquivos ou Ctrl+P para buscar um arquivo do repositório aberto.";
    private const string MensagemCarregandoArvore = "Carregando os arquivos do repositório.";
    private AmbienteDoRepositorio? ambiente;
    private PontoDeParada? pausa;
    private bool alternandoBreakpoint;
    private CancellationTokenSource? listagemDaArvore;
    private IReadOnlyList<string> arquivosDaArvore = [];
    private int ultimoPedidoDeAbertura;
    private int pedidoExibido;
    private string situacaoDaArvore = MensagemCarregandoArvore;

    [ObservableProperty]
    private IReadOnlyList<NoDaArvoreViewModel> arvore = [];

    [ObservableProperty]
    private ArquivoDeCodigo? arquivoAberto;

    [ObservableProperty]
    private string conteudo = MensagemSemArquivo;

    [ObservableProperty]
    private string nomeAcessivel = "Código, nenhum arquivo aberto";

    [ObservableProperty]
    private IReadOnlySet<int> linhasComBreakpoint = new HashSet<int>();

    [ObservableProperty]
    private int? linhaPausada;

    public event EventHandler<PosicaoNoCodigo>? PosicaoSolicitada;

    public event EventHandler? ArvoreCarregadaSemItens;

    public void Exibir(AmbienteDoRepositorio? aberto)
    {
        ambiente = aberto;
        pausa = null;
        MostrarSemArquivo();
        listagemDaArvore?.Cancel();
        listagemDaArvore = null;
        arquivosDaArvore = [];
        Arvore = [];
        situacaoDaArvore = MensagemCarregandoArvore;
        if (aberto is not null)
        {
            _ = CarregarArvoreAsync(() => true);
        }
    }

    public async Task<bool> CarregarArvoreAsync(Func<bool> podeSubstituir)
    {
        if (ambiente is not { } ambienteDaArvore || cadastro.Buscar(ambienteDaArvore.IdDoRepositorio) is not { } repositorio)
        {
            return false;
        }

        listagemDaArvore?.Cancel();
        var listagem = new CancellationTokenSource();
        listagemDaArvore = listagem;
        try
        {
            var lista = await arquivos.ListarAsync(repositorio, listagem.Token);
            if (!ListagemContinua(listagem, ambienteDaArvore, repositorio))
            {
                return false;
            }

            if (!lista.SequenceEqual(arquivosDaArvore, StringComparer.Ordinal))
            {
                var nova = await Task.Run(() => ArvoreDeArquivos.Montar(lista).Select(no => new NoDaArvoreViewModel(no, null)).ToList(), listagem.Token);
                if (!ListagemContinua(listagem, ambienteDaArvore, repositorio) || (Arvore.Count > 0 && !podeSubstituir()))
                {
                    return false;
                }

                TransferirEstado(Arvore, nova);
                Arvore = nova;
                arquivosDaArvore = lista;
            }

            situacaoDaArvore = $"Nenhum arquivo encontrado em {repositorio.NomeOriginal}.";
            AvisarSeFicouSemItens();
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (FalhaDeOperacaoException falha)
        {
            if (!ReferenceEquals(listagemDaArvore, listagem))
            {
                return false;
            }

            situacaoDaArvore = falha.Message;
            if (Arvore.Count > 0)
            {
                notificador.Informar($"{falha.Message} A árvore continua com a última lista de arquivos carregada.");
            }

            AvisarSeFicouSemItens();
            return true;
        }
        finally
        {
            if (ReferenceEquals(listagemDaArvore, listagem))
            {
                listagemDaArvore = null;
            }

            listagem.Dispose();
        }
    }

    private void AvisarSeFicouSemItens()
    {
        if (Arvore.Count == 0)
        {
            ArvoreCarregadaSemItens?.Invoke(this, EventArgs.Empty);
        }
    }

    private bool ListagemContinua(CancellationTokenSource listagem, AmbienteDoRepositorio ambienteDaArvore, Repositorio repositorio) =>
        ReferenceEquals(listagemDaArvore, listagem) && AmbienteContinua(ambienteDaArvore, repositorio);

    private static void TransferirEstado(IReadOnlyList<NoDaArvoreViewModel> anterior, IReadOnlyList<NoDaArvoreViewModel> nova)
    {
        var anteriores = anterior.SelectMany(no => no.ComDescendentes()).ToList();
        var expandidas = anteriores.Where(no => no.EstaExpandida).SelectMany(no => no.No.PastasReais).ToHashSet(StringComparer.Ordinal);
        var selecionado = anteriores.FirstOrDefault(no => no.EstaSelecionado)?.CaminhoRelativo;
        var nos = nova.SelectMany(no => no.ComDescendentes()).ToList();
        foreach (var no in nos)
        {
            no.EstaExpandida = no.EhPasta && no.No.PastasReais.Any(expandidas.Contains);
        }

        if (selecionado is not null && nos.FirstOrDefault(no => no.No.Representa(selecionado)) is { } restaurado)
        {
            restaurado.EstaSelecionado = true;
            foreach (var ancestral in restaurado.Ancestrais())
            {
                ancestral.EstaExpandida = true;
            }
        }
    }

    public NoDaArvoreViewModel? RevelarNaArvore()
    {
        var nos = Arvore.SelectMany(no => no.ComDescendentes()).ToList();
        var alvo = (ArquivoAberto is { } arquivo ? NoDoArquivo(nos, arquivo.CaminhoRelativo) : null)
            ?? nos.FirstOrDefault(no => no.EstaSelecionado)
            ?? nos.FirstOrDefault();
        if (alvo is null)
        {
            notificador.Informar(situacaoDaArvore);
            return null;
        }

        foreach (var ancestral in alvo.Ancestrais())
        {
            ancestral.EstaExpandida = true;
        }

        foreach (var no in nos)
        {
            no.EstaSelecionado = ReferenceEquals(no, alvo);
        }

        return alvo;
    }

    private static NoDaArvoreViewModel? NoDoArquivo(IReadOnlyList<NoDaArvoreViewModel> nos, string caminhoRelativo)
    {
        var arquivos = nos.Where(no => !no.EhPasta).ToList();
        if (arquivos.FirstOrDefault(no => no.CaminhoRelativo.Equals(caminhoRelativo, StringComparison.Ordinal)) is { } exato)
        {
            return exato;
        }

        var semDistinguirCaixa = arquivos.Where(no => no.CaminhoRelativo.Equals(caminhoRelativo, StringComparison.OrdinalIgnoreCase)).Take(2).ToList();
        return semDistinguirCaixa.Count == 1 ? semDistinguirCaixa[0] : null;
    }

    public async Task AbrirDaArvoreAsync(NoDaArvoreViewModel no, Func<bool> podeMoverFoco)
    {
        if (ambiente is not { } ambienteDaAbertura || cadastro.Buscar(ambienteDaAbertura.IdDoRepositorio) is not { } repositorio)
        {
            notificador.Informar("Abra um repositório antes de abrir um arquivo.");
            return;
        }

        await AbrirEscolhidoAsync(ambienteDaAbertura, repositorio, no.CaminhoRelativo, "Abertura do arquivo", podeMoverFoco);
    }

    [RelayCommand]
    private async Task EditarEmJanelaSeparadaAsync()
    {
        if (ambiente is not { Fechando: false } ambienteDaEdicao || cadastro.Buscar(ambienteDaEdicao.IdDoRepositorio) is not { } repositorio)
        {
            notificador.Informar("Abra um repositório antes de editar um arquivo.");
            return;
        }

        await editorEmJanela.AbrirAsync(repositorio, ambienteDaEdicao, ArquivoAberto?.CaminhoRelativo);
    }

    [RelayCommand]
    private async Task BuscarArquivoAsync()
    {
        if (ambiente is not { } ambienteDaBusca || cadastro.Buscar(ambienteDaBusca.IdDoRepositorio) is not { } repositorio)
        {
            notificador.Informar("Abra um repositório antes de buscar um arquivo.");
            return;
        }

        try
        {
            var lista = await arquivos.ListarAsync(repositorio);
            if (SelecaoMudou(ambienteDaBusca, repositorio, "Busca de arquivo"))
            {
                return;
            }

            if (lista.Count == 0)
            {
                notificador.Informar($"Nenhum arquivo encontrado em {repositorio.NomeOriginal}.");
                return;
            }

            if (dialogos.EscolherArquivo(repositorio.NomeOriginal, lista) is not { } escolhido)
            {
                notificador.Informar("Busca de arquivo cancelada.");
                return;
            }

            if (SelecaoMudou(ambienteDaBusca, repositorio, "Busca de arquivo"))
            {
                return;
            }

            await AbrirEscolhidoAsync(ambienteDaBusca, repositorio, escolhido, "Busca de arquivo", null);
        }
        catch (FalhaDeOperacaoException falha)
        {
            notificador.Informar(falha.Message);
        }
    }

    private async Task AbrirEscolhidoAsync(AmbienteDoRepositorio ambienteDaAbertura, Repositorio repositorio, string caminhoRelativo, string acao, Func<bool>? podeMoverFoco)
    {
        var pedido = ++ultimoPedidoDeAbertura;
        var aberto = await arquivos.AbrirAsync(repositorio, caminhoRelativo);
        if (SelecaoMudou(ambienteDaAbertura, repositorio, acao) || pedido < pedidoExibido)
        {
            return;
        }

        if (aberto.Sucesso)
        {
            pedidoExibido = pedido;
            Mostrar(aberto.Valor!);
            PosicaoSolicitada?.Invoke(this, new PosicaoNoCodigo(0, () => pedidoExibido == pedido, podeMoverFoco));
        }

        notificador.Informar(aberto.Mensagem);
    }

    private bool AmbienteContinua(AmbienteDoRepositorio ambienteDaAcao, Repositorio repositorioDaAcao) =>
        ReferenceEquals(ambiente, ambienteDaAcao)
            && !ambienteDaAcao.Fechando
            && cadastro.Buscar(repositorioDaAcao.Id) is { } atual
            && Caminhos.SaoIguais(atual.CaminhoLocal, repositorioDaAcao.CaminhoLocal);

    private bool SelecaoMudou(AmbienteDoRepositorio ambienteDaAcao, Repositorio repositorioDaAcao, string acao)
    {
        if (AmbienteContinua(ambienteDaAcao, repositorioDaAcao))
        {
            return false;
        }

        notificador.Informar(ambienteDaAcao.Fechando
            ? $"{acao} descartada porque o repositório está sendo fechado."
            : $"{acao} descartada porque o repositório aberto mudou.");
        return true;
    }

    public bool IrParaLinha(int indiceDoCursor)
    {
        if (ArquivoAberto is not { } arquivo)
        {
            notificador.Informar(MensagemSemArquivo);
            return false;
        }

        var atual = arquivo.Texto.Posicao(indiceDoCursor).Linha;
        if (dialogos.EscolherLinha(arquivo.Texto.TotalDeLinhas, atual) is not { } linha)
        {
            return false;
        }

        if (!ReferenceEquals(ArquivoAberto, arquivo))
        {
            notificador.Informar($"Ir para linha descartado porque {ArquivoAberto?.Nome ?? "outro arquivo"} foi aberto.");
            return false;
        }

        PosicaoSolicitada?.Invoke(this, PosicaoNoCodigo.Fixa(arquivo.Texto.InicioDaLinha(linha)));
        return true;
    }

    public async Task AlternarBreakpointAsync(int indiceDoCursor)
    {
        if (ArquivoAberto is not { } arquivo)
        {
            notificador.Informar(MensagemSemArquivo);
            return;
        }

        if (cadastro.Buscar(arquivo.Repositorio) is not { } repositorio)
        {
            notificador.Informar("O repositório deste arquivo não está mais cadastrado.");
            return;
        }

        if (alternandoBreakpoint)
        {
            notificador.Informar("Aguarde a resposta do breakpoint anterior.");
            return;
        }

        alternandoBreakpoint = true;
        try
        {
            var linha = arquivo.Texto.Posicao(indiceDoCursor).Linha;
            var resultado = await sessao.AlternarBreakpointAsync(repositorio, arquivo.CaminhoRelativo, linha, arquivo.Texto.TextoDaLinha(linha));
            AtualizarBreakpoints();
            notificador.Informar(resultado.Mensagem);
        }
        finally
        {
            alternandoBreakpoint = false;
        }
    }

    public void AnunciarLocalizacao(int indiceDoCursor)
    {
        if (ArquivoAberto is not { } arquivo)
        {
            notificador.Informar(MensagemSemArquivo);
            return;
        }

        var posicao = arquivo.Texto.Posicao(indiceDoCursor);
        var breakpoint = sessao.DescreverBreakpoint(arquivo.Repositorio, arquivo.CaminhoRelativo, posicao.Linha);
        var pausada = LinhaPausada == posicao.Linha ? ", execução pausada nesta linha" : string.Empty;
        notificador.Informar($"Linha {posicao.Linha}, coluna {posicao.Coluna}, {breakpoint}{pausada}. {arquivo.CaminhoRelativo}.");
    }

    public async Task<Resultado> AbrirNaLinhaAsync(Repositorio repositorio, string caminhoRelativo, int linha, Func<bool> continuaValido)
    {
        if (ambiente?.IdDoRepositorio != repositorio.Id)
        {
            return Resultado.Falha($"{repositorio.NomeOriginal} não está aberto.");
        }

        var ambienteDaAbertura = ambiente;
        var pedido = ++ultimoPedidoDeAbertura;
        var aberto = await arquivos.AbrirAsync(repositorio, caminhoRelativo);
        if (!ReferenceEquals(ambiente, ambienteDaAbertura))
        {
            return Resultado.Falha($"{repositorio.NomeOriginal} foi fechado antes de o código ser aberto.");
        }

        if (!continuaValido())
        {
            return Resultado.Falha("A pausa mudou antes de o código ser aberto.");
        }

        if (pedido < pedidoExibido)
        {
            return Resultado.Falha(ArquivoAberto is null
                ? "A abertura do código da pausa foi descartada com Ctrl+F4. Use Ir ao ponto de parada para voltar a ele."
                : "O código da pausa não foi exibido porque outro arquivo foi aberto depois. Use Ir ao ponto de parada para voltar a ele.");
        }

        if (!aberto.Sucesso)
        {
            return Resultado.Falha(aberto.Mensagem);
        }

        pedidoExibido = pedido;
        bool PosicaoValida() => continuaValido() && pedidoExibido == pedido;
        var arquivo = aberto.Valor!;
        if (EstaAbertoComOMesmoConteudo(arquivo) is { } atual)
        {
            arquivo = atual;
        }
        else
        {
            Mostrar(arquivo);
        }

        if (linha < 1 || linha > arquivo.Texto.TotalDeLinhas)
        {
            PosicaoSolicitada?.Invoke(this, new PosicaoNoCodigo(0, PosicaoValida));
            return Resultado.Falha($"A linha {linha} não existe em {arquivo.Nome}, que tem {arquivo.Texto.TotalDeLinhas} linhas. O código local pode estar diferente do que está em execução.");
        }

        PosicaoSolicitada?.Invoke(this, new PosicaoNoCodigo(arquivo.Texto.InicioDaLinha(linha), PosicaoValida));
        return Resultado.Ok($"{arquivo.Nome}, linha {linha}.");
    }

    public void IndicarPausa(PontoDeParada? local)
    {
        pausa = local;
        AtualizarLinhaPausada();
    }

    public void AtualizarBreakpoints()
    {
        if (ArquivoAberto is { } arquivo)
        {
            LinhasComBreakpoint = pontosDeParada.LinhasDe(arquivo.Repositorio, arquivo.CaminhoRelativo);
        }
    }

    private ArquivoDeCodigo? EstaAbertoComOMesmoConteudo(ArquivoDeCodigo lido) =>
        ArquivoAberto is { } atual
            && atual.Repositorio == lido.Repositorio
            && atual.CaminhoRelativo.Equals(lido.CaminhoRelativo, StringComparison.OrdinalIgnoreCase)
            && atual.Texto.Conteudo == lido.Texto.Conteudo
            ? atual
            : null;

    private void Mostrar(ArquivoDeCodigo arquivo)
    {
        ArquivoAberto = arquivo;
        Conteudo = arquivo.Texto.Conteudo;
        NomeAcessivel = $"Código: {arquivo.Nome}";
        LinhasComBreakpoint = pontosDeParada.LinhasDe(arquivo.Repositorio, arquivo.CaminhoRelativo);
        AtualizarLinhaPausada();
    }

    public void FecharArquivo()
    {
        var fechado = ArquivoAberto;
        MostrarSemArquivo();
        notificador.Informar(fechado is null ? MensagemSemArquivo : $"{fechado.Nome} fechado. {MensagemSemArquivo}");
    }

    private void MostrarSemArquivo()
    {
        ArquivoAberto = null;
        Conteudo = MensagemSemArquivo;
        NomeAcessivel = "Código, nenhum arquivo aberto";
        LinhasComBreakpoint = new HashSet<int>();
        LinhaPausada = null;
        pedidoExibido = ++ultimoPedidoDeAbertura;
    }

    private void AtualizarLinhaPausada() =>
        LinhaPausada = pausa is { } local
            && ArquivoAberto is { } arquivo
            && local.Repositorio == arquivo.Repositorio
            && local.Arquivo.Equals(arquivo.CaminhoRelativo, StringComparison.OrdinalIgnoreCase)
                ? local.Linha
                : null;
}
