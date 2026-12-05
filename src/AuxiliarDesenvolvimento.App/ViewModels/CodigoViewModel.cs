using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Codigo;
using AuxiliarDesenvolvimento.Aplicacao.Depuracao;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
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
    Notificador notificador) : ObservableObject
{
    private const string MensagemSemArquivo = "Nenhum arquivo aberto. Use Ctrl+P para buscar um arquivo do repositório selecionado.";
    private AmbienteDoRepositorio? ambiente;
    private PontoDeParada? pausa;
    private bool alternandoBreakpoint;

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

    public void Exibir(AmbienteDoRepositorio? aberto)
    {
        ambiente = aberto;
        pausa = null;
        ArquivoAberto = null;
        Conteudo = MensagemSemArquivo;
        NomeAcessivel = "Código, nenhum arquivo aberto";
        LinhasComBreakpoint = new HashSet<int>();
        LinhaPausada = null;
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
            if (SelecaoMudou(ambienteDaBusca, repositorio))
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

            if (SelecaoMudou(ambienteDaBusca, repositorio))
            {
                return;
            }

            var aberto = await arquivos.AbrirAsync(repositorio, escolhido);
            if (SelecaoMudou(ambienteDaBusca, repositorio))
            {
                return;
            }

            if (aberto.Sucesso)
            {
                Exibir(aberto.Valor!);
            }

            notificador.Informar(aberto.Mensagem);
        }
        catch (FalhaDeOperacaoException falha)
        {
            notificador.Informar(falha.Message);
        }
    }

    private bool SelecaoMudou(AmbienteDoRepositorio ambienteDaBusca, Repositorio repositorioDaBusca)
    {
        if (ReferenceEquals(ambiente, ambienteDaBusca)
            && !ambienteDaBusca.Fechando
            && cadastro.Buscar(repositorioDaBusca.Id) is { } atual
            && Caminhos.SaoIguais(atual.CaminhoLocal, repositorioDaBusca.CaminhoLocal))
        {
            return false;
        }

        notificador.Informar(ambienteDaBusca.Fechando
            ? "Busca de arquivo descartada porque o repositório está sendo fechado."
            : "Busca de arquivo descartada porque o repositório aberto mudou.");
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
        var aberto = await arquivos.AbrirAsync(repositorio, caminhoRelativo);
        if (!ReferenceEquals(ambiente, ambienteDaAbertura))
        {
            return Resultado.Falha($"{repositorio.NomeOriginal} foi fechado antes de o código ser aberto.");
        }

        if (!continuaValido())
        {
            return Resultado.Falha("A pausa mudou antes de o código ser aberto.");
        }

        if (!aberto.Sucesso)
        {
            return Resultado.Falha(aberto.Mensagem);
        }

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
            PosicaoSolicitada?.Invoke(this, new PosicaoNoCodigo(0, continuaValido));
            return Resultado.Falha($"A linha {linha} não existe em {arquivo.Nome}, que tem {arquivo.Texto.TotalDeLinhas} linhas. O código local pode estar diferente do que está em execução.");
        }

        PosicaoSolicitada?.Invoke(this, new PosicaoNoCodigo(arquivo.Texto.InicioDaLinha(linha), continuaValido));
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

    private void Exibir(ArquivoDeCodigo arquivo)
    {
        Mostrar(arquivo);
        PosicaoSolicitada?.Invoke(this, PosicaoNoCodigo.Fixa(0));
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

    private void AtualizarLinhaPausada() =>
        LinhaPausada = pausa is { } local
            && ArquivoAberto is { } arquivo
            && local.Repositorio == arquivo.Repositorio
            && local.Arquivo.Equals(arquivo.CaminhoRelativo, StringComparison.OrdinalIgnoreCase)
                ? local.Linha
                : null;
}
