using AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;
using Microsoft.Win32.SafeHandles;

namespace AuxiliarDesenvolvimento.Infraestrutura.Arquivos;

internal sealed class GravacaoProtegida
{
    public const string ExtensaoTemporaria = ".fadda-tmp";
    public const string ExtensaoDaVersaoAnterior = ".fadda-bak";

    private readonly string caminho;
    private readonly string localEsperado;
    private readonly string diretorioEsperado;
    private readonly string temporario;
    private readonly string versaoAnterior;
    private readonly string versaoAnteriorFisica;
    private string? temporarioFisico;
    private bool manterVersaoAnterior;

    public GravacaoProtegida(string caminho, string localEsperado)
    {
        this.caminho = caminho;
        this.localEsperado = localEsperado;
        diretorioEsperado = Path.GetDirectoryName(localEsperado)!;
        var prefixo = Path.Combine(Path.GetDirectoryName(caminho)!, $".{Path.GetFileName(caminho)}.{Guid.NewGuid():N}");
        temporario = prefixo + ExtensaoTemporaria;
        versaoAnterior = prefixo + ExtensaoDaVersaoAnterior;
        versaoAnteriorFisica = Path.Combine(diretorioEsperado, Path.GetFileName(versaoAnterior));
    }

    public async Task<ResultadoDaGravacao> ExecutarAsync(byte[] novos, ImpressaoDoConteudo? impressaoEsperada, CancellationToken cancelamento)
    {
        ResultadoDaGravacao resultado;
        try
        {
            resultado = await TentarAsync(novos, impressaoEsperada, cancelamento);
        }
        catch (UnauthorizedAccessException)
        {
            resultado = new ResultadoDaGravacao(SituacaoDoSalvamento.SemPermissao);
        }
        catch (IOException excecao)
        {
            resultado = new ResultadoDaGravacao(SituacaoDoSalvamento.Falha, Detalhe: excecao.Message);
        }
        catch (OperationCanceledException)
        {
            resultado = new ResultadoDaGravacao(SituacaoDoSalvamento.Falha, Detalhe: "O salvamento foi cancelado antes de substituir o arquivo.");
        }

        return resultado with { Aviso = RemoverResiduos() };
    }

    private async Task<ResultadoDaGravacao> TentarAsync(byte[] novos, ImpressaoDoConteudo? impressaoEsperada, CancellationToken cancelamento)
    {
        using var destino = AbrirDestino();
        if (destino is null)
        {
            return impressaoEsperada is null || impressaoEsperada == ImpressaoDoConteudo.Ausente
                ? await CriarAsync(novos, cancelamento)
                : new ResultadoDaGravacao(SituacaoDoSalvamento.Removido);
        }

        if (File.GetAttributes(destino).HasFlag(FileAttributes.ReadOnly))
        {
            return new ResultadoDaGravacao(SituacaoDoSalvamento.SomenteLeitura);
        }

        if (!CaminhosFisicosDoWindows.MesmoLocal(CaminhosFisicosDoWindows.LocalDoArquivo(destino), localEsperado))
        {
            return new ResultadoDaGravacao(SituacaoDoSalvamento.LocalAlterado);
        }

        var tamanhoAtual = RandomAccess.GetLength(destino);
        if (impressaoEsperada is not null && tamanhoAtual != impressaoEsperada.Tamanho)
        {
            return new ResultadoDaGravacao(SituacaoDoSalvamento.AlteradoExternamente);
        }

        if (impressaoEsperada is not null || tamanhoAtual == novos.Length)
        {
            var atuais = await LeituraDeTexto.LerBytesAsync(destino, cancelamento);
            if (impressaoEsperada is not null && ImpressaoDoConteudo.De(atuais) != impressaoEsperada)
            {
                return new ResultadoDaGravacao(SituacaoDoSalvamento.AlteradoExternamente);
            }

            if (atuais.AsSpan().SequenceEqual(novos))
            {
                return ResultadoDaGravacao.Gravado(ImpressaoDoConteudo.De(novos));
            }
        }

        if (!await GravarTemporarioAsync(novos, cancelamento))
        {
            return new ResultadoDaGravacao(SituacaoDoSalvamento.LocalAlterado);
        }

        cancelamento.ThrowIfCancellationRequested();
        return Substituir(destino, novos);
    }

    private SafeFileHandle? AbrirDestino()
    {
        try
        {
            return LeituraDeTexto.AbrirParaLeitura(caminho);
        }
        catch (Exception excecao) when (excecao is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    private async Task<ResultadoDaGravacao> CriarAsync(byte[] novos, CancellationToken cancelamento)
    {
        if (!await GravarTemporarioAsync(novos, cancelamento))
        {
            return new ResultadoDaGravacao(SituacaoDoSalvamento.LocalAlterado);
        }

        cancelamento.ThrowIfCancellationRequested();
        try
        {
            File.Move(temporario, caminho, overwrite: false);
        }
        catch (IOException) when (File.Exists(caminho))
        {
            return new ResultadoDaGravacao(SituacaoDoSalvamento.AlteradoExternamente);
        }

        return ResultadoDaGravacao.Gravado(ImpressaoDoConteudo.De(novos));
    }

    private async Task<bool> GravarTemporarioAsync(byte[] bytes, CancellationToken cancelamento)
    {
        await using var fluxo = new FileStream(temporario, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough | FileOptions.Asynchronous);
        temporarioFisico = CaminhosFisicosDoWindows.LocalDoArquivo(fluxo.SafeFileHandle);
        if (!CaminhosFisicosDoWindows.MesmoLocal(Path.GetDirectoryName(temporarioFisico), diretorioEsperado))
        {
            return false;
        }

        await fluxo.WriteAsync(bytes, cancelamento);
        fluxo.Flush(flushToDisk: true);
        return true;
    }

    private ResultadoDaGravacao Substituir(SafeFileHandle destino, byte[] novos)
    {
        try
        {
            File.Replace(temporario, caminho, versaoAnterior);
        }
        catch (Exception excecao) when (excecao is IOException or UnauthorizedAccessException)
        {
            return RecuperarDaFalha(excecao);
        }

        if (SubstituiuOArquivoConferido(destino))
        {
            return ResultadoDaGravacao.Gravado(ImpressaoDoConteudo.De(novos));
        }

        manterVersaoAnterior = true;
        return new ResultadoDaGravacao(SituacaoDoSalvamento.GravacaoNaoConfirmada, Detalhe: LocalizarVersaoAnterior());
    }

    private bool SubstituiuOArquivoConferido(SafeFileHandle destino)
    {
        try
        {
            return CaminhosFisicosDoWindows.MesmoLocal(CaminhosFisicosDoWindows.LocalDoArquivo(destino), versaoAnteriorFisica);
        }
        catch (IOException)
        {
            return false;
        }
    }

    private string LocalizarVersaoAnterior()
    {
        if (File.Exists(versaoAnteriorFisica))
        {
            return versaoAnteriorFisica;
        }

        try
        {
            using var copia = LeituraDeTexto.AbrirParaLeitura(versaoAnterior);
            return CaminhosFisicosDoWindows.LocalDoArquivo(copia);
        }
        catch (Exception excecao) when (excecao is IOException or UnauthorizedAccessException)
        {
            return versaoAnterior;
        }
    }

    private ResultadoDaGravacao RecuperarDaFalha(Exception excecao)
    {
        var situacao = excecao is UnauthorizedAccessException ? SituacaoDoSalvamento.SemPermissao : SituacaoDoSalvamento.Falha;
        if (!File.Exists(versaoAnterior))
        {
            return new ResultadoDaGravacao(situacao, Detalhe: excecao.Message);
        }

        if (!File.Exists(caminho))
        {
            try
            {
                File.Move(versaoAnterior, caminho, overwrite: false);
                return new ResultadoDaGravacao(situacao, Detalhe: $"{excecao.Message} O arquivo original foi restaurado.");
            }
            catch (Exception restauracao) when (restauracao is IOException or UnauthorizedAccessException)
            {
            }
        }

        manterVersaoAnterior = true;
        return new ResultadoDaGravacao(SituacaoDoSalvamento.Falha, Detalhe: $"{excecao.Message} O conteúdo anterior do arquivo ficou em {versaoAnterior}.");
    }

    private string? RemoverResiduos()
    {
        var avisos = new List<string>();
        var temporarioCriado = temporarioFisico ?? temporario;
        if (!Remover(temporarioCriado))
        {
            avisos.Add($"Uma cópia temporária do texto ficou em {temporarioCriado}.");
        }

        if (!manterVersaoAnterior && !Remover(versaoAnteriorFisica))
        {
            avisos.Add($"A versão anterior do arquivo ficou em {versaoAnteriorFisica}.");
        }

        return avisos.Count == 0 ? null : string.Join(' ', avisos);
    }

    private static bool Remover(string arquivo)
    {
        try
        {
            File.Delete(arquivo);
            return true;
        }
        catch (DirectoryNotFoundException)
        {
            return true;
        }
        catch (Exception excecao) when (excecao is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
