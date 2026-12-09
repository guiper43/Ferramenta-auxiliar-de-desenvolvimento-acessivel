using System.ComponentModel;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Codigo;
using AuxiliarDesenvolvimento.Aplicacao.Depuracao;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.App.Editor;
using AuxiliarDesenvolvimento.App.Servicos;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed partial class CodigoViewModel : ObservableObject
{
    private const string MensagemCarregandoArvore = "Carregando os arquivos do repositório.";
    private readonly ArquivosDeCodigo arquivos;
    private readonly PontosDeParada pontosDeParada;
    private readonly SessaoDeDepuracao sessao;
    private readonly CadastroDeRepositorios cadastro;
    private readonly IDialogos dialogos;
    private readonly Notificador notificador;
    private readonly EditorDeArquivoViewModel editor;
    private AmbienteDoRepositorio? ambiente;
    private AmbienteDoRepositorio? ambienteAtivo;
    private PontoDeParada? pausa;
    private bool alternandoBreakpoint;
    private CancellationTokenSource? listagemDaArvore;
    private IReadOnlyList<string> arquivosDaArvore = [];
    private string situacaoDaArvore = MensagemCarregandoArvore;

    public CodigoViewModel(
        ArquivosDeCodigo arquivos,
        PontosDeParada pontosDeParada,
        SessaoDeDepuracao sessao,
        CadastroDeRepositorios cadastro,
        IDialogos dialogos,
        Notificador notificador,
        EditorDeArquivoViewModel editor)
    {
        this.arquivos = arquivos;
        this.pontosDeParada = pontosDeParada;
        this.sessao = sessao;
        this.cadastro = cadastro;
        this.dialogos = dialogos;
        this.notificador = notificador;
        this.editor = editor;
        editor.PropertyChanged += AoAlterarEditor;
    }

    [ObservableProperty]
    private IReadOnlyList<NoDaArvoreViewModel> arvore = [];

    [ObservableProperty]
    private IReadOnlySet<int> linhasComBreakpoint = new HashSet<int>();

    [ObservableProperty]
    private int? linhaPausada;

    public event EventHandler<PosicaoNoCodigo>? PosicaoSolicitada;

    public event EventHandler? ArvoreCarregadaSemItens;

    public EditorDeArquivoViewModel Editor => editor;

    public AmbienteDoRepositorio? AmbienteAtual => ambiente;

    public bool AmbienteAtivo(AmbienteDoRepositorio? candidato) =>
        candidato is { Fechando: false } && ReferenceEquals(ambiente, candidato);

    public void Exibir(AmbienteDoRepositorio? aberto) => Exibir(aberto, aberto);

    public void Exibir(AmbienteDoRepositorio? aberto, AmbienteDoRepositorio? ativo)
    {
        ambiente = aberto;
        ambienteAtivo = ativo;
        pausa = null;
        listagemDaArvore?.Cancel();
        listagemDaArvore = null;
        arquivosDaArvore = [];
        Arvore = [];
        situacaoDaArvore = MensagemCarregandoArvore;
        if (aberto is not null && cadastro.Buscar(aberto.IdDoRepositorio) is { } repositorio)
        {
            editor.Conectar(repositorio, aberto, cadastro.EspacoDe(repositorio.Id));
            _ = CarregarArvoreAsync(() => true);
        }
        else
        {
            editor.Desconectar();
        }

        AtualizarMarcas();
    }

    public void TrocarAtivo(AmbienteDoRepositorio ativo) => ambienteAtivo = ativo;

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
            var lista = cadastro.EspacoDe(repositorio.Id) is { EhPacote: true } espaco
                ? await arquivos.ListarAsync(espaco, listagem.Token)
                : await arquivos.ListarAsync(repositorio, listagem.Token);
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
                SincronizarSelecaoDaArvore();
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
        var alvo = (editor.Documento is { } documento ? NoDoArquivo(nos, documento.CaminhoRelativo) : null)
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

    public async Task AbrirDaArvoreAsync(NoDaArvoreViewModel no)
    {
        if (ambiente is null)
        {
            notificador.Informar("Abra um repositório antes de abrir um arquivo.");
            return;
        }

        if (!await editor.AbrirAsync(no.CaminhoRelativo))
        {
            SincronizarSelecaoDaArvore();
        }
    }

    public Task<bool> PesquisarArquivoAsync() => editor.BuscarArquivoAsync();

    [RelayCommand]
    private async Task BuscarArquivoAsync() => await editor.BuscarArquivoAsync();

    [RelayCommand]
    private void DeclaracaoAnterior() => editor.NavegarDeclaracao("anterior", focar: true);

    [RelayCommand]
    private void ProximaDeclaracao() => editor.NavegarDeclaracao("proxima", focar: true);

    [RelayCommand]
    private async Task SalvarAsync() => await editor.SalvarAsync();

    [RelayCommand]
    private async Task FecharArquivoAsync() => await editor.FecharArquivoAsync();

    private bool AmbienteContinua(AmbienteDoRepositorio ambienteDaAcao, Repositorio repositorioDaAcao) =>
        ReferenceEquals(ambiente, ambienteDaAcao)
            && !ambienteDaAcao.Fechando
            && cadastro.Buscar(repositorioDaAcao.Id) is { } atual
            && Caminhos.SaoIguais(atual.CaminhoLocal, repositorioDaAcao.CaminhoLocal);

    public int? EscolherLinha(int totalDeLinhas, int linhaAtual)
    {
        if (editor.Documento is not { } documento)
        {
            notificador.Informar(EditorDeArquivoViewModel.SemArquivo);
            return null;
        }

        if (dialogos.EscolherLinha(totalDeLinhas, linhaAtual) is not { } linha)
        {
            return null;
        }

        if (!ReferenceEquals(editor.Documento, documento))
        {
            notificador.Informar($"Ir para linha descartado porque {editor.Documento?.Nome ?? "o arquivo"} mudou.");
            return null;
        }

        return linha;
    }

    public async Task AlternarBreakpointAsync(PosicaoNoAtalho? posicao)
    {
        if (editor.Documento is not { } documento || ambiente is not { } ambienteDoArquivo)
        {
            notificador.Informar(EditorDeArquivoViewModel.SemArquivo);
            return;
        }

        if (posicao is null || !editor.TextoSalvoNaVersao(posicao.IdDocumento, posicao.Versao))
        {
            notificador.Informar(posicao is null
                ? $"Não foi possível conferir a linha atual de {documento.Nome}. Nenhum breakpoint foi alterado."
                : $"{documento.Nome} tem alterações não salvas. Salve antes de marcar ou remover breakpoints, para que a linha corresponda ao arquivo em disco.");
            return;
        }

        if (alternandoBreakpoint)
        {
            notificador.Informar("Aguarde a resposta do breakpoint anterior.");
            return;
        }

        if (Localizar(ambienteDoArquivo, documento.CaminhoRelativo) is not { } local)
        {
            notificador.Informar("O repositório deste arquivo não está mais cadastrado.");
            return;
        }

        alternandoBreakpoint = true;
        try
        {
            var resultado = await sessao.AlternarBreakpointAsync(local.Repositorio.Repositorio, local.CaminhoRelativo, posicao.Linha, posicao.TextoDaLinha);
            AtualizarBreakpoints();
            notificador.Informar(resultado.Mensagem);
        }
        finally
        {
            alternandoBreakpoint = false;
        }
    }

    public void AnunciarLocalizacao(PosicaoNoAtalho? posicao, int caracteresSelecionados, bool tabMoveFoco)
    {
        if (editor.Documento is not { } documento || ambiente is not { } ambienteDoArquivo)
        {
            notificador.Informar(EditorDeArquivoViewModel.SemArquivo);
            return;
        }

        if (posicao is null)
        {
            notificador.Informar($"Não foi possível conferir a posição em {documento.Nome}.");
            return;
        }

        if (!editor.DocumentoAtual(posicao.IdDocumento))
        {
            return;
        }

        var conferida = editor.TextoSalvoNaVersao(posicao.IdDocumento, posicao.Versao);
        var localDoArquivo = Localizar(ambienteDoArquivo, documento.CaminhoRelativo);
        var breakpoint = conferida && localDoArquivo is { } local
            ? sessao.DescreverBreakpoint(local.Repositorio.Repositorio.Id, local.CaminhoRelativo, posicao.Linha)
            : conferida
            ? "sem breakpoint"
            : "breakpoints não conferidos enquanto houver alterações não salvas";
        var pausada = conferida && LinhaPausada == posicao.Linha ? ", execução pausada nesta linha" : string.Empty;
        var selecao = caracteresSelecionados > 0 ? $" {caracteresSelecionados} caracteres selecionados." : string.Empty;
        var modo = tabMoveFoco ? "Tab move o foco" : "Tab insere indentação";
        var estado = conferida || documento.Modificado ? documento.DescricaoDoEstado : "Modificado, não salvo";
        var contexto = string.IsNullOrWhiteSpace(posicao.Contexto) ? string.Empty : $" {posicao.Contexto}.";
        notificador.Informar($"Linha {posicao.Linha} de {posicao.TotalDeLinhas}, coluna {posicao.Coluna}, {breakpoint}{pausada}.{selecao} {documento.CaminhoRelativo}: {estado}. {modo}.{contexto}");
    }

    public async Task<Resultado> AbrirNaLinhaAsync(Repositorio repositorio, string caminhoNoRepositorio, int linha, Func<bool> continuaValido)
    {
        if (ambiente is null || cadastro.EspacoDe(ambiente.IdDoRepositorio)?.Buscar(repositorio.Id) is not { } membro)
        {
            return Resultado.Falha($"{repositorio.NomeOriginal} não está aberto.");
        }

        var caminhoRelativo = membro.CaminhoNoEspaco(caminhoNoRepositorio.Replace('\\', '/'));

        var ambienteDaAbertura = ambiente;
        if (editor.Documento is not { Modificado: true } aberto || !MesmoArquivo(aberto.CaminhoRelativo, caminhoRelativo))
        {
            var abertura = await editor.AbrirParaDepuracaoAsync(caminhoRelativo, continuaValido);
            if (!ReferenceEquals(ambiente, ambienteDaAbertura))
            {
                return Resultado.Falha($"{repositorio.NomeOriginal} foi fechado antes de o código ser aberto.");
            }

            if (!continuaValido())
            {
                return Resultado.Falha("A pausa mudou antes de o código ser aberto.");
            }

            if (!abertura.Sucesso)
            {
                return abertura;
            }
        }

        if (editor.Documento is not { } documento)
        {
            return Resultado.Falha("O código da pausa foi fechado antes de ser exibido. Use Ir ao ponto de parada para voltar a ele.");
        }

        bool PosicaoValida() => continuaValido() && ReferenceEquals(editor.Documento, documento);
        var totalDeLinhas = await editor.TotalDeLinhasAsync();
        if (!PosicaoValida())
        {
            return Resultado.Falha("O código da pausa não foi exibido porque outro arquivo foi aberto depois. Use Ir ao ponto de parada para voltar a ele.");
        }

        if (documento.Modificado)
        {
            return Resultado.Ok($"{documento.Nome} tem alterações não salvas, por isso o cursor não foi movido. A execução está na linha {linha} do código compilado, que pode não corresponder ao texto do editor.");
        }

        var versaoDoTexto = editor.VersaoSalvaAtual();
        if (totalDeLinhas is { } total && (linha < 1 || linha > total))
        {
            PosicaoSolicitada?.Invoke(this, new PosicaoNoCodigo(1, PosicaoValida, VersaoDoTexto: versaoDoTexto));
            return Resultado.Falha($"A linha {linha} não existe em {documento.Nome}, que tem {total} linhas. O código local pode estar diferente do que está em execução.");
        }

        PosicaoSolicitada?.Invoke(this, new PosicaoNoCodigo(linha, PosicaoValida, VersaoDoTexto: versaoDoTexto));
        return Resultado.Ok(string.Empty);
    }

    public void IndicarPausa(PontoDeParada? local)
    {
        pausa = local;
        AtualizarMarcas();
    }

    public void AtualizarBreakpoints() => AtualizarMarcas();

    private void AoAlterarEditor(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EditorDeArquivoViewModel.Documento))
        {
            SincronizarSelecaoDaArvore();
            AtualizarMarcas();
        }
    }

    private void SincronizarSelecaoDaArvore()
    {
        if (editor.Documento is not { } documento || Arvore.Count == 0)
        {
            return;
        }

        var nos = Arvore.SelectMany(no => no.ComDescendentes()).ToList();
        if (NoDoArquivo(nos, documento.CaminhoRelativo) is not { } alvo)
        {
            return;
        }

        foreach (var ancestral in alvo.Ancestrais())
        {
            ancestral.EstaExpandida = true;
        }

        foreach (var no in nos)
        {
            no.EstaSelecionado = ReferenceEquals(no, alvo);
        }
    }

    private void AtualizarMarcas()
    {
        if (editor.Documento is not { } documento || ambiente is null)
        {
            LinhasComBreakpoint = new HashSet<int>();
            LinhaPausada = null;
            return;
        }

        if (Localizar(ambiente, documento.CaminhoRelativo) is not { } localDoArquivo)
        {
            LinhasComBreakpoint = new HashSet<int>();
            LinhaPausada = null;
            return;
        }

        var dono = localDoArquivo.Repositorio.Repositorio.Id;
        LinhasComBreakpoint = pontosDeParada.LinhasDe(dono, localDoArquivo.CaminhoRelativo);
        LinhaPausada = pausa is { } local
            && local.Repositorio == dono
            && MesmoArquivo(local.Arquivo, localDoArquivo.CaminhoRelativo)
                ? local.Linha
                : null;
    }

    public string? CaminhoNoRepositorioAtivo(string caminhoRelativo) =>
        ambiente is not null && ambienteAtivo is not null && !ReferenceEquals(ambiente, ambienteAtivo)
            ? Localizar(ambiente, caminhoRelativo) is { } local && local.Repositorio.Repositorio.Id == ambienteAtivo.IdDoRepositorio ? local.CaminhoRelativo : null
            : caminhoRelativo;

    private LocalNoEspaco? Localizar(AmbienteDoRepositorio aberto, string caminhoRelativo) =>
        cadastro.EspacoDe(aberto.IdDoRepositorio)?.Localizar(caminhoRelativo);

    private static bool MesmoArquivo(string caminho, string outro) =>
        caminho.Replace('\\', '/').Equals(outro.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase);
}
