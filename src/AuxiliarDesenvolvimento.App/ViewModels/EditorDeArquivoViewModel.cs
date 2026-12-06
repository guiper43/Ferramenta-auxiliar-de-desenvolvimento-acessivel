using System.IO;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Codigo;
using AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.App.Editor;
using AuxiliarDesenvolvimento.App.Servicos;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AuxiliarDesenvolvimento.App.ViewModels;

public sealed partial class EditorDeArquivoViewModel(
    EdicaoDeArquivos edicao,
    ArquivosDeCodigo arquivos,
    PontosDeParada pontosDeParada,
    Func<Guid, bool> depuracaoAtiva,
    IDialogos dialogos,
    IAnunciador anunciador) : ObservableObject
{
    private const string NomeDaJanela = "Editor do FADDA";
    private const string SemArquivo = "Nenhum arquivo aberto. Ctrl+P abre um arquivo do repositório.";
    private const string AvisoDeDepuracao = "A aplicação em depuração continua com a versão compilada anteriormente, e os breakpoints deste arquivo podem não corresponder às linhas novas.";
    private ISuperficieDoEditor? superficie;
    private Repositorio? repositorio;
    private AmbienteDoRepositorio? ambiente;
    private string? idDocumento;
    private int sequenciaDeDocumentos;
    private bool operando;
    private bool avisoDeDepuracaoDado;
    private bool cargaConfirmada;
    private bool encerrado;

    [ObservableProperty]
    private DocumentoEditavel? documento;

    [ObservableProperty]
    private string titulo = NomeDaJanela;

    [ObservableProperty]
    private string estado = SemArquivo;

    [ObservableProperty]
    private string ultimoStatus = string.Empty;

    public event EventHandler? FocoNoEditorSolicitado;

    public event EventHandler? AberturaIniciada;

    public string? CaminhoAberto => Documento?.CaminhoRelativo;

    public void Conectar(ISuperficieDoEditor superficieDoEditor, Repositorio repositorioAberto, AmbienteDoRepositorio ambienteAberto)
    {
        superficie = superficieDoEditor;
        repositorio = repositorioAberto;
        ambiente = ambienteAberto;
        Titulo = $"{NomeDaJanela}: {repositorioAberto.NomeOriginal}";
    }

    public void Desconectar()
    {
        encerrado = true;
        superficie = null;
    }

    public async Task<bool> AbrirAsync(string caminhoRelativo)
    {
        if (operando)
        {
            Informar("Aguarde a operação em andamento no editor.");
            return false;
        }

        AberturaIniciada?.Invoke(this, EventArgs.Empty);
        if (Documento is { } atual && string.Equals(atual.CaminhoRelativo, caminhoRelativo, StringComparison.Ordinal))
        {
            Informar($"{atual.Nome} já está aberto no editor. {atual.DescricaoDoEstado}.");
            FocoNoEditorSolicitado?.Invoke(this, EventArgs.Empty);
            return true;
        }

        operando = true;
        try
        {
            return await CarregarAsync(caminhoRelativo, $"abrir {Path.GetFileName(caminhoRelativo)}");
        }
        finally
        {
            operando = false;
        }
    }

    public async Task BuscarArquivoAsync()
    {
        if (repositorio is not { } repositorioDaBusca || operando)
        {
            Informar("Aguarde a operação em andamento no editor.");
            return;
        }

        IReadOnlyList<string> lista;
        try
        {
            lista = await arquivos.ListarAsync(repositorioDaBusca);
        }
        catch (FalhaDeOperacaoException falha)
        {
            Informar(falha.Message);
            return;
        }

        if (!AmbienteContinua())
        {
            return;
        }

        if (lista.Count == 0)
        {
            Informar($"Nenhum arquivo encontrado em {repositorioDaBusca.NomeOriginal}.");
            return;
        }

        if (dialogos.EscolherArquivo(repositorioDaBusca.NomeOriginal, lista) is not { } escolhido)
        {
            Informar("Busca de arquivo cancelada.");
            return;
        }

        await AbrirAsync(escolhido);
    }

    public async Task SalvarAsync()
    {
        if (operando)
        {
            Informar(Documento is { Salvando: true } salvando ? $"{salvando.Nome} já está sendo salvo." : "Aguarde a operação em andamento no editor.");
            return;
        }

        operando = true;
        try
        {
            await SalvarSemBloqueioAsync();
        }
        finally
        {
            operando = false;
        }
    }

    public async Task<bool> FecharAsync()
    {
        if (operando)
        {
            Informar("Aguarde a operação em andamento no editor antes de fechá-lo.");
            return false;
        }

        operando = true;
        try
        {
            return await ResolverPendenciasSemBloqueioAsync("fechar o editor");
        }
        finally
        {
            operando = false;
        }
    }

    public void RegistrarCarga(string id, int versao)
    {
        if (Documento is { } atual && id == idDocumento)
        {
            cargaConfirmada = true;
            atual.MarcarCarregado(versao);
            AtualizarEstado();
        }
    }

    public void RegistrarAlteracao(string id, int versao)
    {
        if (Documento is { } atual && id == idDocumento)
        {
            atual.RegistrarVersao(versao);
            AtualizarEstado();
        }
    }

    public void AnunciarPosicao(int linha, int coluna, int totalDeLinhas, int caracteresSelecionados, bool tabMoveFoco)
    {
        if (Documento is not { } atual)
        {
            Informar(SemArquivo);
            return;
        }

        var selecao = caracteresSelecionados > 0 ? $" {caracteresSelecionados} caracteres selecionados." : string.Empty;
        var modo = tabMoveFoco ? "Tab move o foco" : "Tab insere indentação";
        Informar($"Linha {linha} de {totalDeLinhas}, coluna {coluna}.{selecao} {atual.Nome}: {atual.DescricaoDoEstado}. {modo}.");
    }

    public void Informar(string mensagem)
    {
        UltimoStatus = mensagem;
        anunciador.Anunciar(mensagem);
    }

    private async Task<bool> CarregarAsync(string caminhoRelativo, string? acaoQueDescartaPendencias)
    {
        if (repositorio is not { } repositorioDoArquivo || superficie is null)
        {
            return false;
        }

        var recarga = acaoQueDescartaPendencias is null;
        var aberto = await edicao.AbrirAsync(repositorioDoArquivo, caminhoRelativo);
        if (!PodeCarregar(recarga))
        {
            return false;
        }

        if (!aberto.Sucesso)
        {
            Informar(aberto.Mensagem);
            return false;
        }

        if (acaoQueDescartaPendencias is not null && !await ResolverPendenciasSemBloqueioAsync(acaoQueDescartaPendencias))
        {
            return false;
        }

        if (!PodeCarregar(recarga) || superficie is not { } destino)
        {
            superficie?.BloquearEdicao(false);
            return false;
        }

        var novo = aberto.Valor!.Documento;
        cargaConfirmada = false;
        idDocumento = $"arquivo-{++sequenciaDeDocumentos}";
        Documento = novo;
        avisoDeDepuracaoDado = false;
        destino.Carregar(idDocumento, aberto.Valor.Texto, LinguagemDoEditor.DoArquivo(novo.CaminhoRelativo), !novo.Editavel, $"Editor de código: {novo.Nome}");
        AtualizarEstado();
        Informar(aberto.Mensagem);
        FocoNoEditorSolicitado?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private async Task<bool> SalvarSemBloqueioAsync()
    {
        if (Documento is not { } atual || idDocumento is not { } id || repositorio is not { } repositorioDoArquivo || superficie is not { } origem)
        {
            Informar(SemArquivo);
            return false;
        }

        if (!atual.Editavel)
        {
            Informar($"{atual.Nome} está aberto somente para leitura. {atual.Formato.MotivoSomenteLeitura}");
            return false;
        }

        var texto = await origem.ObterTextoAsync();
        if (!DocumentoContinua(atual, id))
        {
            return false;
        }

        if (texto is null || texto.IdDocumento != id)
        {
            Informar($"Não foi possível obter o texto do editor. Nada foi gravado em {atual.Nome}.");
            return false;
        }

        atual.RegistrarVersao(texto.Versao);
        var resultado = await edicao.SalvarAsync(repositorioDoArquivo, atual, texto.Texto, texto.Versao);
        if (!DocumentoContinua(atual, id))
        {
            return false;
        }

        resultado = await ResolverRecusaAsync(repositorioDoArquivo, atual, texto, resultado);
        if (resultado is null || !DocumentoContinua(atual, id))
        {
            return false;
        }

        if (resultado.Situacao == SituacaoDoSalvamento.Gravado)
        {
            origem.MarcarSalvo(id, atual.VersaoSalva);
        }

        AtualizarEstado();
        Informar(resultado.Situacao == SituacaoDoSalvamento.Gravado ? ComAvisoDeDepuracao(repositorioDoArquivo, atual, resultado.Mensagem) : resultado.Mensagem);
        return resultado.Sucesso;
    }

    private async Task<ResultadoDoSalvamento?> ResolverRecusaAsync(Repositorio repositorioDoArquivo, DocumentoEditavel atual, TextoDoEditor texto, ResultadoDoSalvamento resultado)
    {
        switch (resultado.Situacao)
        {
            case SituacaoDoSalvamento.AlteradoExternamente:
                var escolha = dialogos.Escolher(
                    "Arquivo alterado fora do FADDA",
                    $"{atual.Nome} foi alterado fora do FADDA desde que foi aberto ou salvo. Nada foi gravado. Escolha o que fazer com as alterações do editor.",
                    ["_Sobrescrever o arquivo", "_Recarregar do disco", "_Cancelar"]);
                if (escolha == 0 && dialogos.Confirmar("Confirmar sobrescrita", $"Sobrescrever {atual.Nome} com o texto do editor? A versão que está no disco será perdida."))
                {
                    return await edicao.SalvarAsync(repositorioDoArquivo, atual, texto.Texto, texto.Versao, sobrescreverVersaoEmDisco: true);
                }

                if (escolha == 1 && dialogos.Confirmar("Recarregar do disco", $"Descartar as alterações do editor e recarregar {atual.Nome} do disco?"))
                {
                    superficie?.BloquearEdicao(true);
                    if (!await CarregarAsync(atual.CaminhoRelativo, acaoQueDescartaPendencias: null) && ReferenceEquals(Documento, atual))
                    {
                        superficie?.BloquearEdicao(false);
                        Informar($"{atual.Nome} não foi recarregado. As alterações continuam no editor.");
                    }

                    return null;
                }

                return resultado;

            case SituacaoDoSalvamento.Removido:
                return dialogos.Confirmar("Arquivo removido", $"{atual.Nome} não existe mais no disco. Recriar o arquivo com o texto do editor?")
                    ? await edicao.RecriarAsync(repositorioDoArquivo, atual, texto.Texto, texto.Versao)
                    : resultado;

            default:
                return resultado;
        }
    }

    private async Task<bool> ResolverPendenciasSemBloqueioAsync(string acao)
    {
        var resolvido = await DecidirPendenciasAsync(acao);
        if (!resolvido)
        {
            superficie?.BloquearEdicao(false);
        }

        return resolvido;
    }

    private async Task<bool> DecidirPendenciasAsync(string acao)
    {
        while (Documento is { } atual && idDocumento is { } id)
        {
            superficie?.BloquearEdicao(true);
            var conferido = await ConferirVersaoAsync(atual, id);
            if (!ReferenceEquals(Documento, atual) || id != idDocumento)
            {
                continue;
            }

            if (conferido && !atual.Modificado)
            {
                return true;
            }

            var situacao = conferido
                ? $"{atual.Nome} tem alterações não salvas."
                : $"O FADDA não conseguiu conferir o texto atual de {atual.Nome} e ele pode ter alterações não salvas.";
            var escolha = dialogos.Escolher(
                "Alterações não salvas",
                $"{situacao} Antes de {acao}, escolha o que fazer com elas.",
                ["_Salvar", "_Descartar alterações", "_Cancelar"]);
            switch (escolha)
            {
                case 0:
                    if (!await SalvarSemBloqueioAsync() && ReferenceEquals(Documento, atual))
                    {
                        return false;
                    }

                    continue;
                case 1:
                    return true;
                default:
                    Informar($"Ação cancelada. {atual.Nome} continua aberto com as alterações não salvas.");
                    return false;
            }
        }

        return true;
    }

    private async Task<bool> ConferirVersaoAsync(DocumentoEditavel atual, string id)
    {
        if (superficie is not { } origem || await origem.ObterTextoAsync() is not { } texto || texto.IdDocumento != id)
        {
            return !cargaConfirmada;
        }

        if (ReferenceEquals(Documento, atual) && id == idDocumento)
        {
            atual.RegistrarVersao(texto.Versao);
            AtualizarEstado();
        }

        return true;
    }

    private string ComAvisoDeDepuracao(Repositorio repositorioDoArquivo, DocumentoEditavel atual, string mensagem)
    {
        if (avisoDeDepuracaoDado
            || (pontosDeParada.LinhasDe(repositorioDoArquivo.Id, atual.CaminhoRelativo).Count == 0 && !depuracaoAtiva(repositorioDoArquivo.Id)))
        {
            return mensagem;
        }

        avisoDeDepuracaoDado = true;
        return $"{mensagem} {AvisoDeDepuracao}";
    }

    private bool PodeCarregar(bool recarga) => recarga ? !encerrado : AmbienteContinua();

    private bool AmbienteContinua() => !encerrado && ambiente is { Fechando: false };

    private bool DocumentoContinua(DocumentoEditavel atual, string id) =>
        ReferenceEquals(Documento, atual) && id == idDocumento && !encerrado;

    private void AtualizarEstado()
    {
        if (Documento is not { } atual)
        {
            Estado = SemArquivo;
            return;
        }

        Estado = $"{atual.CaminhoRelativo}. {atual.DescricaoDoEstado}.";
        var marca = atual.Modificado ? " (modificado)" : string.Empty;
        Titulo = $"{atual.Nome}{marca} — {NomeDaJanela}: {repositorio?.NomeOriginal}";
    }
}
