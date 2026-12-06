using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

public sealed class EdicaoDeArquivos(IArquivoDeTexto arquivos, ICaminhosFisicos caminhosFisicos)
{
    private const string BufferPreservado = "As alterações continuam no editor.";

    public async Task<Resultado<DocumentoAberto>> AbrirAsync(Repositorio repositorio, string caminhoRelativo, CancellationToken cancelamento = default)
    {
        var caminho = CaminhoNoRepositorio.Resolver(repositorio, caminhoRelativo);
        if (!caminho.Sucesso)
        {
            return Resultado<DocumentoAberto>.Falha(caminho.Mensagem);
        }

        try
        {
            var conteudo = await arquivos.LerAsync(caminho.Valor!, cancelamento);
            if (!FicaFisicamenteNaRaiz(repositorio, conteudo.Local))
            {
                return Resultado<DocumentoAberto>.Falha($"{caminhoRelativo} fica fisicamente fora de {repositorio.NomeOriginal}.");
            }

            var documento = new DocumentoEditavel(repositorio.Id, caminhoRelativo.Replace('\\', '/'), conteudo.Local, conteudo.Formato, conteudo.Impressao);
            var linhas = new TextoDeCodigo(conteudo.Texto).TotalDeLinhas;
            var mensagem = documento.Editavel
                ? $"{documento.Nome} aberto para edição, {linhas} linhas."
                : $"{documento.Nome} aberto somente para leitura, {linhas} linhas. {conteudo.Formato.MotivoSomenteLeitura}";
            return Resultado<DocumentoAberto>.Ok(new DocumentoAberto(documento, conteudo.Texto), mensagem);
        }
        catch (FalhaDeOperacaoException falha)
        {
            return Resultado<DocumentoAberto>.Falha($"Não foi possível abrir {caminhoRelativo}. {falha.Message}");
        }
    }

    public Task<ResultadoDoSalvamento> SalvarAsync(
        Repositorio repositorio,
        DocumentoEditavel documento,
        string texto,
        int versao,
        bool sobrescreverVersaoEmDisco = false,
        CancellationToken cancelamento = default) =>
        GravarAsync(repositorio, documento, texto, versao, sobrescreverVersaoEmDisco ? null : documento.ImpressaoSalva, sobrescreverVersaoEmDisco, cancelamento);

    public Task<ResultadoDoSalvamento> RecriarAsync(
        Repositorio repositorio,
        DocumentoEditavel documento,
        string texto,
        int versao,
        CancellationToken cancelamento = default) =>
        GravarAsync(repositorio, documento, texto, versao, ImpressaoDoConteudo.Ausente, gravarMesmoSemAlteracoes: true, cancelamento);

    private async Task<ResultadoDoSalvamento> GravarAsync(
        Repositorio repositorio,
        DocumentoEditavel documento,
        string texto,
        int versao,
        ImpressaoDoConteudo? impressaoEsperada,
        bool gravarMesmoSemAlteracoes,
        CancellationToken cancelamento)
    {
        if (repositorio.Id != documento.IdDoRepositorio)
        {
            return new ResultadoDoSalvamento(SituacaoDoSalvamento.ForaDoRepositorio, $"{documento.Nome} pertence a outro repositório. Nada foi gravado.");
        }

        if (!documento.Editavel)
        {
            return new ResultadoDoSalvamento(SituacaoDoSalvamento.FormatoNaoEditavel, $"{documento.Nome} está aberto somente para leitura. {documento.Formato.MotivoSomenteLeitura}");
        }

        if (documento.Salvando)
        {
            return new ResultadoDoSalvamento(SituacaoDoSalvamento.EmAndamento, $"{documento.Nome} já está sendo salvo.");
        }

        if (versao == documento.VersaoSalva && !gravarMesmoSemAlteracoes)
        {
            return new ResultadoDoSalvamento(SituacaoDoSalvamento.SemAlteracoes, $"Nenhuma alteração para salvar em {documento.Nome}.");
        }

        var caminho = CaminhoNoRepositorio.Resolver(repositorio, documento.CaminhoRelativo);
        if (!caminho.Sucesso)
        {
            return new ResultadoDoSalvamento(SituacaoDoSalvamento.ForaDoRepositorio, $"{caminho.Mensagem} Nada foi gravado. {BufferPreservado}");
        }

        documento.IniciarSalvamento();
        ResultadoDaGravacao gravacao;
        try
        {
            gravacao = await arquivos.GravarAsync(caminho.Valor!, documento.Local, texto, documento.Formato, impressaoEsperada, cancelamento);
        }
        catch (Exception excecao)
        {
            documento.FalharSalvamento(excecao is OperationCanceledException ? "O salvamento foi cancelado." : excecao.Message);
            throw;
        }

        if (gravacao.Situacao == SituacaoDoSalvamento.Gravado)
        {
            documento.ConcluirSalvamento(versao, gravacao.NovaImpressao!);
            return new ResultadoDoSalvamento(SituacaoDoSalvamento.Gravado, ComAviso($"{documento.Nome} salvo.", gravacao));
        }

        var mensagem = ComAviso($"{Descrever(documento, gravacao)} {BufferPreservado}", gravacao);
        documento.FalharSalvamento(mensagem);
        return new ResultadoDoSalvamento(gravacao.Situacao, mensagem);
    }

    private bool FicaFisicamenteNaRaiz(Repositorio repositorio, string local)
    {
        var raizFisica = caminhosFisicos.Resolver(repositorio.CaminhoLocal);
        return raizFisica is not null &&
            local.StartsWith(raizFisica.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    private static string ComAviso(string mensagem, ResultadoDaGravacao gravacao) =>
        gravacao.Aviso is { } aviso ? $"{mensagem} {aviso}" : mensagem;

    private static string Descrever(DocumentoEditavel documento, ResultadoDaGravacao gravacao) => gravacao.Situacao switch
    {
        SituacaoDoSalvamento.AlteradoExternamente => $"{documento.Nome} foi alterado fora do FADDA desde que foi aberto ou salvo. Nada foi gravado.",
        SituacaoDoSalvamento.LocalAlterado => $"O local de {documento.Nome} no disco mudou desde a abertura, por exemplo por uma junção ou link alterado. Nada foi gravado.",
        SituacaoDoSalvamento.GravacaoNaoConfirmada => $"O texto pode ter sido gravado em {documento.Nome}, mas o FADDA não confirmou que substituiu o arquivo aberto, que pode ter sido trocado durante o salvamento. O conteúdo que estava no disco ficou em {gravacao.Detalhe}. Compare as versões antes de salvar de novo.",
        SituacaoDoSalvamento.CaractereNulo => $"{documento.Nome} tem o caractere nulo, que o FADDA não grava em arquivos de texto. Nada foi gravado.",
        SituacaoDoSalvamento.Removido => $"{documento.Nome} não existe mais no disco. Nada foi gravado.",
        SituacaoDoSalvamento.SomenteLeitura => $"{documento.Nome} está marcado como somente leitura. Nada foi gravado.",
        SituacaoDoSalvamento.SemPermissao => $"Sem permissão para gravar {documento.Nome}. Nada foi gravado.",
        SituacaoDoSalvamento.AcimaDoLimite => $"{documento.Nome} ficaria acima do limite de {gravacao.Detalhe} do editor. Nada foi gravado.",
        SituacaoDoSalvamento.CaractereNaoRepresentavel => $"{documento.Nome} tem caracteres que não podem ser gravados em {documento.Formato.NomeDaCodificacao}. Nada foi gravado.",
        SituacaoDoSalvamento.FormatoNaoEditavel => $"{documento.Nome} não pode ser gravado. {documento.Formato.MotivoSomenteLeitura}",
        _ => $"Não foi possível gravar {documento.Nome}. {gravacao.Detalhe}",
    };
}
