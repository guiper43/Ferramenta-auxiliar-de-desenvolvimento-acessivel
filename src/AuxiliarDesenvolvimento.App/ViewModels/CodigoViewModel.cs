using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Codigo;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.App.Servicos;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed partial class CodigoViewModel(
    ArquivosDeCodigo arquivos,
    PontosDeParada pontosDeParada,
    CadastroDeRepositorios cadastro,
    IDialogos dialogos,
    Notificador notificador) : ObservableObject
{
    private const string MensagemSemArquivo = "Nenhum arquivo aberto. Use Ctrl+P para buscar um arquivo do repositório selecionado.";
    private Guid? idSelecionado;
    private PontoDeParada? pausa;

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

    public event EventHandler<int>? PosicaoSolicitada;

    public void Selecionar(Guid? id) => idSelecionado = id;

    [RelayCommand]
    private async Task BuscarArquivoAsync()
    {
        if (idSelecionado is not { } id || cadastro.Buscar(id) is not { } repositorio)
        {
            notificador.Informar("Selecione um repositório antes de buscar um arquivo.");
            return;
        }

        try
        {
            var lista = await arquivos.ListarAsync(repositorio);
            if (SelecaoMudou(repositorio))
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

            if (SelecaoMudou(repositorio))
            {
                return;
            }

            var aberto = await arquivos.AbrirAsync(repositorio, escolhido);
            if (SelecaoMudou(repositorio))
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

    private bool SelecaoMudou(Repositorio repositorioDaBusca)
    {
        if (idSelecionado == repositorioDaBusca.Id
            && cadastro.Buscar(repositorioDaBusca.Id) is { } atual
            && Caminhos.SaoIguais(atual.CaminhoLocal, repositorioDaBusca.CaminhoLocal))
        {
            return false;
        }

        notificador.Informar("Busca de arquivo descartada porque o repositório selecionado mudou.");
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

        PosicaoSolicitada?.Invoke(this, arquivo.Texto.InicioDaLinha(linha));
        return true;
    }

    public void AlternarBreakpoint(int indiceDoCursor)
    {
        if (ArquivoAberto is not { } arquivo)
        {
            notificador.Informar(MensagemSemArquivo);
            return;
        }

        var linha = arquivo.Texto.Posicao(indiceDoCursor).Linha;
        var marcado = pontosDeParada.Alternar(arquivo.Repositorio, arquivo.CaminhoRelativo, linha);
        LinhasComBreakpoint = pontosDeParada.LinhasDe(arquivo.Repositorio, arquivo.CaminhoRelativo);
        notificador.Informar(marcado ? $"Breakpoint marcado na linha {linha}." : $"Breakpoint removido da linha {linha}.");
    }

    public void AnunciarLocalizacao(int indiceDoCursor)
    {
        if (ArquivoAberto is not { } arquivo)
        {
            notificador.Informar(MensagemSemArquivo);
            return;
        }

        var posicao = arquivo.Texto.Posicao(indiceDoCursor);
        var breakpoint = LinhasComBreakpoint.Contains(posicao.Linha) ? "com breakpoint" : "sem breakpoint";
        var pausada = LinhaPausada == posicao.Linha ? ", execução pausada nesta linha" : string.Empty;
        notificador.Informar($"Linha {posicao.Linha}, coluna {posicao.Coluna}, {breakpoint}{pausada}. {arquivo.CaminhoRelativo}.");
    }

    public void IndicarPausa(PontoDeParada? local)
    {
        pausa = local;
        AtualizarLinhaPausada();
    }

    private void Exibir(ArquivoDeCodigo arquivo)
    {
        ArquivoAberto = arquivo;
        Conteudo = arquivo.Texto.Conteudo;
        NomeAcessivel = $"Código: {arquivo.Nome}";
        LinhasComBreakpoint = pontosDeParada.LinhasDe(arquivo.Repositorio, arquivo.CaminhoRelativo);
        AtualizarLinhaPausada();
        PosicaoSolicitada?.Invoke(this, 0);
    }

    private void AtualizarLinhaPausada() =>
        LinhaPausada = pausa is { } local
            && ArquivoAberto is { } arquivo
            && local.Repositorio == arquivo.Repositorio
            && local.Arquivo.Equals(arquivo.CaminhoRelativo, StringComparison.OrdinalIgnoreCase)
                ? local.Linha
                : null;
}
