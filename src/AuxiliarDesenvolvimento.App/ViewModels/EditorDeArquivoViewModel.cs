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
    Notificador notificador) : ObservableObject
{
    public const string SemArquivo = "Nenhum arquivo aberto. Use Alt+1 para ir à árvore de arquivos, Ctrl+O ou Pesquisar arquivos para abrir um arquivo do repositório aberto.";
    private const string AvisoDeDepuracao = "A aplicação em depuração continua com a versão compilada anteriormente, e os breakpoints deste arquivo podem não corresponder às linhas novas.";
    private ISuperficieDoEditor? superficie;
    private Repositorio? repositorio;
    private EspacoDeTrabalho? espaco;
    private AmbienteDoRepositorio? ambiente;
    private string? idDocumento;
    private int sequenciaDeDocumentos;
    private bool operando;
    private bool buscandoArquivo;
    private bool avisoDeDepuracaoDado;
    private bool cargaConfirmada;
    private bool encerrado = true;
    private int totalDeLinhasCarregadas = 1;
    private int geracaoDeAbertura;
    private string? arquivoEmAbertura;

    [ObservableProperty]
    private DocumentoEditavel? documento;

    [ObservableProperty]
    private string estado = SemArquivo;

    public event EventHandler? FocoNoEditorSolicitado;

    public event EventHandler? AberturaIniciada;

    public string? CaminhoAberto => Documento?.CaminhoRelativo;

    public void DefinirSuperficie(ISuperficieDoEditor superficieDoEditor)
    {
        superficie = superficieDoEditor;
        if (Documento is null)
        {
            superficieDoEditor.Esvaziar(SemArquivo);
        }
    }

    public void Conectar(Repositorio repositorioAberto, AmbienteDoRepositorio ambienteAberto, EspacoDeTrabalho? espacoAberto = null)
    {
        repositorio = repositorioAberto;
        espaco = espacoAberto;
        ambiente = ambienteAberto;
        encerrado = false;
        Esvaziar();
    }

    public void Desconectar()
    {
        encerrado = true;
        repositorio = null;
        espaco = null;
        ambiente = null;
        Esvaziar();
    }

    public void RetomarEdicao() => superficie?.BloquearEdicao(false);

    public async Task<bool> AbrirAsync(string caminhoRelativo)
    {
        if (!AmbienteContinua())
        {
            Informar("Abra um repositório antes de abrir um arquivo.");
            return false;
        }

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
        arquivoEmAbertura = Path.GetFileName(caminhoRelativo);
        try
        {
            var aberto = await CarregarAsync(caminhoRelativo, $"abrir {arquivoEmAbertura}", anunciar: true);
            return aberto.Sucesso;
        }
        finally
        {
            operando = false;
            arquivoEmAbertura = null;
        }
    }

    public async Task<Resultado> AbrirParaDepuracaoAsync(string caminhoRelativo, Func<bool> continuaValido)
    {
        if (operando)
        {
            return Resultado.Falha("O código da pausa não foi aberto porque o editor está ocupado com outra operação. Use Ir ao ponto de parada depois.");
        }

        operando = true;
        arquivoEmAbertura = Path.GetFileName(caminhoRelativo);
        try
        {
            return await CarregarParaDepuracaoAsync(caminhoRelativo, continuaValido);
        }
        finally
        {
            operando = false;
            arquivoEmAbertura = null;
        }
    }

    public (string IdDocumento, int? Versao)? VersaoSalvaAtual() =>
        Documento is { Modificado: false } atual && idDocumento is { } id ? (id, cargaConfirmada ? atual.VersaoSalva : null) : null;

    public bool DocumentoAtual(string? id) => id is not null && id == idDocumento && !encerrado;

    public bool TextoSalvoNaVersao(string? id, int? versao) =>
        Documento is { } atual && id is not null && id == idDocumento && versao == atual.VersaoSalva;

    public async Task<int?> TotalDeLinhasAsync()
    {
        if (Documento is not { } atual || idDocumento is not { } id || superficie is not { } origem)
        {
            return null;
        }

        var texto = await origem.ObterTextoAsync();
        if (DocumentoContinua(atual, id) && texto is not null && texto.IdDocumento == id)
        {
            atual.RegistrarVersao(texto.Versao);
            AtualizarEstado();
            return new TextoDeCodigo(texto.Texto).TotalDeLinhas;
        }

        return DocumentoContinua(atual, id) && !atual.Modificado ? totalDeLinhasCarregadas : null;
    }

    public async Task FecharArquivoAsync()
    {
        if (arquivoEmAbertura is { } emAbertura)
        {
            geracaoDeAbertura++;
            arquivoEmAbertura = null;
            Informar($"Abertura de {emAbertura} descartada.");
            return;
        }

        if (Documento is not { } atual)
        {
            Informar(SemArquivo);
            return;
        }

        if (!AmbienteContinua())
        {
            Informar($"{atual.Nome} não foi fechado porque o repositório está sendo fechado.");
            return;
        }

        if (operando)
        {
            Informar("Aguarde a operação em andamento no editor.");
            return;
        }

        operando = true;
        try
        {
            if (!await ResolverPendenciasSemBloqueioAsync($"fechar {atual.Nome}") || !ReferenceEquals(Documento, atual))
            {
                return;
            }

            Esvaziar();
            Informar($"{atual.Nome} fechado. {SemArquivo}");
        }
        finally
        {
            operando = false;
        }
    }

    public async Task<bool> BuscarArquivoAsync()
    {
        if (repositorio is not { } repositorioDaBusca || !AmbienteContinua())
        {
            Informar("Abra um repositório antes de buscar um arquivo.");
            return false;
        }

        if (operando || buscandoArquivo)
        {
            Informar("Aguarde a operação em andamento no editor.");
            return false;
        }

        buscandoArquivo = true;
        var ambienteDaBusca = ambiente;
        try
        {
            IReadOnlyList<string> lista;
            try
            {
                lista = espaco is { EhPacote: true } espacoDaBusca
                    ? await arquivos.ListarAsync(espacoDaBusca)
                    : await arquivos.ListarAsync(repositorioDaBusca);
            }
            catch (FalhaDeOperacaoException falha)
            {
                Informar(falha.Message);
                return false;
            }

            if (!BuscaContinua(ambienteDaBusca))
            {
                return false;
            }

            if (lista.Count == 0)
            {
                Informar($"Nenhum arquivo encontrado em {repositorioDaBusca.NomeOriginal}.");
                return false;
            }

            if (dialogos.EscolherArquivo(repositorioDaBusca.NomeOriginal, lista) is not { } escolhido)
            {
                Informar("Busca de arquivo cancelada.");
                return false;
            }

            return BuscaContinua(ambienteDaBusca) && await AbrirAsync(escolhido);
        }
        finally
        {
            buscandoArquivo = false;
        }
    }

    public void NavegarDeclaracao(string direcao, bool focar)
    {
        if (!AmbienteContinua())
        {
            Informar(ambiente is { Fechando: true } ? "Navegação indisponível porque o repositório está sendo fechado." : SemArquivo);
            return;
        }

        if (Documento is not { } atual || idDocumento is null)
        {
            Informar(SemArquivo);
            return;
        }

        if (!string.Equals(LinguagemDoEditor.DoArquivo(atual.CaminhoRelativo), "java", StringComparison.Ordinal))
        {
            Informar(AnuncioDeDeclaracao.Descrever("linguagemNaoSuportada"));
            return;
        }

        if (operando)
        {
            Informar("Aguarde a operação em andamento no editor.");
            return;
        }

        superficie?.NavegarDeclaracao(direcao, focar);
    }

    public void RegistrarNavegacaoDeDeclaracao(ResultadoDeNavegacaoDeDeclaracao resultado)
    {
        if (!AmbienteContinua())
        {
            return;
        }

        if (Documento is null)
        {
            if (string.Equals(resultado.IdDocumento, "sem-arquivo", StringComparison.Ordinal))
            {
                Informar(SemArquivo);
            }

            return;
        }

        if (resultado.IdDocumento != idDocumento)
        {
            return;
        }

        Informar(AnuncioDeDeclaracao.Descrever(
            resultado.Situacao,
            resultado.TipoDeclaracao,
            resultado.NomeDeclaracao,
            resultado.Linha));
    }

    private bool BuscaContinua(AmbienteDoRepositorio? ambienteDaBusca)
    {
        if (AmbienteContinua() && ReferenceEquals(ambiente, ambienteDaBusca))
        {
            return true;
        }

        Informar("Busca de arquivo descartada porque o repositório aberto mudou.");
        return false;
    }

    public async Task SalvarAsync()
    {
        if (!AmbienteContinua())
        {
            Informar(ambiente is { Fechando: true } ? "Nada foi salvo porque o repositório está sendo fechado." : SemArquivo);
            return;
        }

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
            return await ResolverPendenciasSemBloqueioAsync("fechar o repositório");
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

    public void Informar(string mensagem) => notificador.Informar(mensagem);

    private async Task<Resultado> CarregarAsync(string caminhoRelativo, string? acaoQueDescartaPendencias, bool anunciar)
    {
        var descartado = Resultado.Falha($"A abertura de {Path.GetFileName(caminhoRelativo)} foi descartada porque o repositório foi fechado.");
        if (repositorio is not { } repositorioDoArquivo || superficie is null)
        {
            return descartado;
        }

        var recarga = acaoQueDescartaPendencias is null;
        var geracao = geracaoDeAbertura;
        var aberto = await edicao.AbrirAsync(repositorioDoArquivo, caminhoRelativo);
        if (!PodeCarregar(recarga))
        {
            return descartado;
        }

        if (geracao != geracaoDeAbertura)
        {
            return Resultado.Falha($"A abertura de {Path.GetFileName(caminhoRelativo)} foi descartada com Ctrl+F4.");
        }

        if (!aberto.Sucesso)
        {
            if (anunciar)
            {
                Informar(aberto.Mensagem);
            }

            return Resultado.Falha(aberto.Mensagem);
        }

        var descartadoComCtrlF4 = Resultado.Falha($"A abertura de {Path.GetFileName(caminhoRelativo)} foi descartada com Ctrl+F4.");
        bool AberturaVigente() => geracao == geracaoDeAbertura;
        if (acaoQueDescartaPendencias is not null && !await ResolverPendenciasSemBloqueioAsync(acaoQueDescartaPendencias, AberturaVigente))
        {
            return AberturaVigente()
                ? Resultado.Falha($"{Path.GetFileName(caminhoRelativo)} não foi aberto porque o arquivo atual continua com alterações não salvas.")
                : descartadoComCtrlF4;
        }

        if (!PodeCarregar(recarga) || !AberturaVigente() || superficie is not { } destino)
        {
            superficie?.BloquearEdicao(false);
            return AberturaVigente() ? descartado : descartadoComCtrlF4;
        }

        Instalar(aberto.Valor!, destino);
        if (anunciar)
        {
            Informar(aberto.Mensagem);
            FocoNoEditorSolicitado?.Invoke(this, EventArgs.Empty);
        }

        return Resultado.Ok(aberto.Mensagem);
    }

    private async Task<Resultado> CarregarParaDepuracaoAsync(string caminhoRelativo, Func<bool> continuaValido)
    {
        var nome = Path.GetFileName(caminhoRelativo);
        var pausaMudou = Resultado.Falha("A pausa mudou antes de o código ser aberto.");
        if (repositorio is not { } repositorioDoArquivo || superficie is null || !AmbienteContinua())
        {
            return Resultado.Falha($"O código de {nome} não foi aberto porque o repositório foi fechado.");
        }

        var geracao = geracaoDeAbertura;
        var aberto = await edicao.AbrirAsync(repositorioDoArquivo, caminhoRelativo);
        if (!AmbienteContinua())
        {
            return Resultado.Falha($"O código de {nome} não foi aberto porque o repositório foi fechado.");
        }

        if (geracao != geracaoDeAbertura)
        {
            return Resultado.Falha("A abertura do código da pausa foi descartada com Ctrl+F4. Use Ir ao ponto de parada para voltar a ele.");
        }

        if (!continuaValido())
        {
            return pausaMudou;
        }

        if (!aberto.Sucesso)
        {
            return Resultado.Falha(aberto.Mensagem);
        }

        var lido = aberto.Valor!;
        if (Documento is { } atual
            && string.Equals(atual.CaminhoRelativo, lido.Documento.CaminhoRelativo, StringComparison.Ordinal)
            && !atual.Modificado
            && atual.ImpressaoSalva == lido.Documento.ImpressaoSalva)
        {
            return Resultado.Ok(aberto.Mensagem);
        }

        if (!await DocumentoAtualSemPendenciasAsync())
        {
            return Resultado.Falha($"O código de {nome} não foi aberto porque {Documento?.Nome ?? "o arquivo atual"} tem alterações não salvas. Salve ou feche o arquivo e use Ir ao ponto de parada.");
        }

        if (geracao != geracaoDeAbertura)
        {
            superficie?.BloquearEdicao(false);
            return Resultado.Falha("A abertura do código da pausa foi descartada com Ctrl+F4. Use Ir ao ponto de parada para voltar a ele.");
        }

        if (!continuaValido() || !AmbienteContinua() || superficie is not { } destino)
        {
            superficie?.BloquearEdicao(false);
            return continuaValido() ? Resultado.Falha($"O código de {nome} não foi aberto porque o repositório foi fechado.") : pausaMudou;
        }

        Instalar(lido, destino);
        return Resultado.Ok(aberto.Mensagem);
    }

    private async Task<bool> DocumentoAtualSemPendenciasAsync()
    {
        if (Documento is not { } atual || idDocumento is not { } id)
        {
            return true;
        }

        superficie?.BloquearEdicao(true);
        var conferido = await ConferirVersaoAsync(atual, id);
        if (conferido && ReferenceEquals(Documento, atual) && id == idDocumento && !atual.Modificado)
        {
            return true;
        }

        superficie?.BloquearEdicao(false);
        return false;
    }

    private void Instalar(DocumentoAberto aberto, ISuperficieDoEditor destino)
    {
        var novo = aberto.Documento;
        cargaConfirmada = false;
        idDocumento = $"arquivo-{++sequenciaDeDocumentos}";
        totalDeLinhasCarregadas = new TextoDeCodigo(aberto.Texto).TotalDeLinhas;
        Documento = novo;
        avisoDeDepuracaoDado = false;
        destino.Carregar(idDocumento, aberto.Texto, LinguagemDoEditor.DoArquivo(novo.CaminhoRelativo), !novo.Editavel, $"Editor de código: {novo.Nome}");
        AtualizarEstado();
    }

    private void Esvaziar()
    {
        Documento = null;
        idDocumento = null;
        cargaConfirmada = false;
        superficie?.Esvaziar(SemArquivo);
        AtualizarEstado();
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
            totalDeLinhasCarregadas = new TextoDeCodigo(texto.Texto).TotalDeLinhas;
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
                    ["_Sobrescrever o arquivo", "_Recarregar do disco"]);
                if (escolha == 0 && dialogos.Confirmar("Confirmar sobrescrita", $"Sobrescrever {atual.Nome} com o texto do editor? A versão que está no disco será perdida."))
                {
                    return await edicao.SalvarAsync(repositorioDoArquivo, atual, texto.Texto, texto.Versao, sobrescreverVersaoEmDisco: true);
                }

                if (escolha == 1 && dialogos.Confirmar("Recarregar do disco", $"Descartar as alterações do editor e recarregar {atual.Nome} do disco?"))
                {
                    superficie?.BloquearEdicao(true);
                    if (!(await CarregarAsync(atual.CaminhoRelativo, acaoQueDescartaPendencias: null, anunciar: true)).Sucesso && ReferenceEquals(Documento, atual))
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

    private async Task<bool> ResolverPendenciasSemBloqueioAsync(string acao, Func<bool>? continua = null)
    {
        var resolvido = await DecidirPendenciasAsync(acao, continua);
        if (!resolvido)
        {
            superficie?.BloquearEdicao(false);
        }

        return resolvido;
    }

    private async Task<bool> DecidirPendenciasAsync(string acao, Func<bool>? continua)
    {
        while (Documento is { } atual && idDocumento is { } id)
        {
            superficie?.BloquearEdicao(true);
            var conferido = await ConferirVersaoAsync(atual, id);
            if (continua is not null && !continua())
            {
                return false;
            }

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
                ["_Salvar", "_Descartar alterações"]);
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
        var (idDoDono, caminhoNoDono) = espaco?.Localizar(atual.CaminhoRelativo) is { } local
            ? (local.Repositorio.Repositorio.Id, local.CaminhoRelativo)
            : (repositorioDoArquivo.Id, atual.CaminhoRelativo);
        if (avisoDeDepuracaoDado
            || (pontosDeParada.LinhasDe(idDoDono, caminhoNoDono).Count == 0 && !depuracaoAtiva(idDoDono)))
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
    }
}
