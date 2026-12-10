using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;

namespace AuxiliarDesenvolvimento.Infraestrutura.Git;

public sealed partial class GitCli
{
    public async Task<CopiaDoDescarte> CopiarAntesDoDescarteAsync(string raiz, AlteracaoNoGit alteracao, CancellationToken cancelamento = default)
    {
        string[] caminhos = alteracao.Tipo == TipoDeAlteracao.Renomeado && alteracao.CaminhoAnterior is { } anterior ? [anterior, alteracao.Caminho] : [alteracao.Caminho];
        var arquivos = new List<CopiaDeArquivo>();
        foreach (var relativo in caminhos)
        {
            var noDisco = CaminhoNaPasta(raiz, relativo);
            byte[]? conteudo;
            try
            {
                RecusarLinksNoCaminho(raiz, noDisco);
                if (File.Exists(noDisco) && new FileInfo(noDisco).Length > 16 * 1024 * 1024)
                {
                    throw new FalhaDeOperacaoException("O arquivo excede o limite de 16 MB para desfazer nesta sessão. Nada foi descartado.");
                }
                var apenasCaixa = alteracao.Tipo == TipoDeAlteracao.Renomeado
                    && string.Equals(alteracao.Caminho, alteracao.CaminhoAnterior, StringComparison.OrdinalIgnoreCase)
                    && relativo == alteracao.CaminhoAnterior;
                conteudo = File.Exists(noDisco) && !apenasCaixa ? await File.ReadAllBytesAsync(noDisco, cancelamento) : null;
            }
            catch (Exception falha) when (falha is IOException or UnauthorizedAccessException)
            {
                throw new FalhaDeOperacaoException($"Não foi possível guardar {relativo} para desfazer. Nada foi descartado. {falha.Message}", falha);
            }
            arquivos.Add(new CopiaDeArquivo(
                relativo,
                conteudo,
                await LerEntradaNoIndiceAsync(raiz, relativo, cancelamento),
                await TemIntencaoDeAdicionarAsync(raiz, relativo, cancelamento)));
        }

        var copia = new CopiaDoDescarte(arquivos) { Cabeca = await LerCabecaAsync(raiz, cancelamento), Alteracao = alteracao };
        return copia with { PastaDeRecuperacao = await GuardarRecuperacaoAsync(raiz, copia, cancelamento) };
    }

    public async Task<bool> ConfirmarResultadoDoDescarteAsync(string raiz, AlteracaoNoGit alteracao, CopiaDoDescarte copia, CancellationToken cancelamento = default)
    {
        if (await LerCabecaAsync(raiz, cancelamento) != copia.Cabeca)
        {
            return false;
        }

        var situacao = await ObterSituacaoAsync(raiz, cancelamento);
        if (situacao.Preparadas.Concat(situacao.NaoPreparadas).Any(item => copia.Arquivos.Any(arquivo =>
            string.Equals(arquivo.Caminho, item.Caminho, StringComparison.OrdinalIgnoreCase)
            || string.Equals(arquivo.Caminho, item.CaminhoAnterior, StringComparison.OrdinalIgnoreCase))))
        {
            return false;
        }

        var destinoDeveSumir = alteracao.Tipo is TipoDeAlteracao.Adicionado or TipoDeAlteracao.NaoRastreado or TipoDeAlteracao.Copiado or TipoDeAlteracao.Renomeado || copia.Cabeca is null;
        var mesmoCaminho = alteracao.Tipo == TipoDeAlteracao.Renomeado && string.Equals(alteracao.Caminho, alteracao.CaminhoAnterior, StringComparison.OrdinalIgnoreCase);
        var destino = CaminhoNaPasta(raiz, alteracao.Caminho);
        var pastaDaOrigem = alteracao.Tipo == TipoDeAlteracao.Renomeado
            && alteracao.CaminhoAnterior?.StartsWith(alteracao.Caminho + "/", StringComparison.OrdinalIgnoreCase) == true
            && Directory.Exists(destino)
            && !PastaTemOutrosItens(destino, CaminhoNaPasta(raiz, alteracao.CaminhoAnterior));
        return !destinoDeveSumir || mesmoCaminho || (!File.Exists(destino) && (!Directory.Exists(destino) || pastaDaOrigem));
    }

    private async Task<string> GuardarRecuperacaoAsync(string raiz, CopiaDoDescarte copia, CancellationToken cancelamento)
    {
        var recuperacao = Path.Combine(Path.GetTempPath(), "FADDA-recuperacao", Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(recuperacao);
            var diretorioGit = await ExecutarAsync(raiz, cancelamento, "rev-parse", "--absolute-git-dir");
            GarantirSucesso(diretorioGit, "localizar os objetos preparados");
            await File.WriteAllTextAsync(Path.Combine(recuperacao, "copia.json"), System.Text.Json.JsonSerializer.Serialize(copia), cancelamento);
            var instrucoes = new List<string> { "Cópia preservada após tentativa de desfazer. Não substitua arquivos editados depois sem conferir seu conteúdo.", $"Repositório: {raiz}" };
            for (var indice = 0; indice < copia.Arquivos.Count; indice++)
            {
                var arquivo = copia.Arquivos[indice];
                var nome = $"{indice + 1}-pasta.bin";
                if (arquivo.Conteudo is { } conteudo)
                {
                    await File.WriteAllBytesAsync(Path.Combine(recuperacao, nome), conteudo, cancelamento);
                }
                if (arquivo.EntradaNoIndice is { } entrada && !arquivo.IntencaoDeAdicionar)
                {
                    var objeto = entrada.Split(' ', 3)[1];
                    var extraido = await ExecutarAsync(raiz, cancelamento, "-C", recuperacao, "--git-dir", diretorioGit.Saida.Trim(), "unpack-file", objeto);
                    GarantirSucesso(extraido, "guardar a versão preparada");
                    var temporario = Path.GetFullPath(Path.Combine(recuperacao, extraido.Saida.Trim()));
                    if (!temporario.StartsWith(recuperacao + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new FalhaDeOperacaoException("O Git não devolveu um arquivo dentro da cópia de recuperação. Nada foi descartado.");
                    }
                    File.Move(temporario, Path.Combine(recuperacao, $"{indice + 1}-preparada.blob"));
                }
                instrucoes.Add($"{arquivo.Caminho}: {(arquivo.Conteudo is null ? "não existia na pasta" : nome)}. Entrada preparada: {arquivo.EntradaNoIndice ?? "nenhuma"}.");
            }
            await File.WriteAllLinesAsync(Path.Combine(recuperacao, "LEIA-ME.txt"), instrucoes, cancelamento);
        }
        catch (Exception falha) when (falha is IOException or UnauthorizedAccessException)
        {
            throw new FalhaDeOperacaoException($"Não foi possível guardar a recuperação. Nada foi alterado. {falha.Message}", falha);
        }
        return recuperacao;
    }

    public async Task RestaurarDescarteAsync(string raiz, CopiaDoDescarte copia, CancellationToken cancelamento = default)
    {
        var recuperacao = copia.PastaDeRecuperacao ?? await GuardarRecuperacaoAsync(raiz, copia, cancelamento);
        copia = copia with { PastaDeRecuperacao = recuperacao };
        try
        {
            await RestaurarCopiaAsync(raiz, copia, cancelamento);
        }
        catch (RestauracaoParcialException falha)
        {
            throw new RestauracaoParcialException($"{falha.Message} Cópia de recuperação: {recuperacao}.", falha.Impressao, falha);
        }
        catch (GitAindaEmExecucaoException falha)
        {
            throw new GitAindaEmExecucaoException($"{falha.Message} Cópia de recuperação: {recuperacao}.", falha.Processos);
        }
        catch (Exception falha) when (falha is IOException or UnauthorizedAccessException or FalhaDeOperacaoException)
        {
            throw new FalhaDeOperacaoException($"Não foi possível concluir o desfazer. A cópia original foi preservada em {recuperacao} para recuperação. {falha.Message}", falha);
        }

        LiberarCopia(copia with { PastaDeRecuperacao = recuperacao });
    }

    public void LiberarCopia(CopiaDoDescarte copia)
    {
        if (copia.PastaDeRecuperacao is not { } recuperacao
            || !string.Equals(Path.GetDirectoryName(recuperacao), Path.Combine(Path.GetTempPath(), "FADDA-recuperacao"), StringComparison.OrdinalIgnoreCase)
            || !Guid.TryParseExact(Path.GetFileName(recuperacao), "N", out _)
            || new DirectoryInfo(recuperacao).LinkTarget is not null)
        {
            return;
        }
        try
        {
            foreach (var arquivo in Directory.EnumerateFiles(recuperacao))
            {
                File.Delete(arquivo);
            }
            Directory.Delete(recuperacao);
        }
        catch (Exception falha) when (falha is IOException or UnauthorizedAccessException)
        {
        }
    }

    private async Task RestaurarCopiaAsync(string raiz, CopiaDoDescarte copia, CancellationToken cancelamento)
    {
        for (var indice = 0; indice < copia.Arquivos.Count; indice++)
        {
            var arquivo = copia.Arquivos[indice];
            if (arquivo.EntradaNoIndice is { } entrada && !arquivo.IntencaoDeAdicionar && copia.PastaDeRecuperacao is { } pasta)
            {
                var objeto = await ExecutarAsync(raiz, cancelamento, "hash-object", "-w", "--no-filters", "--", Path.Combine(pasta, $"{indice + 1}-preparada.blob"));
                GarantirSucesso(objeto, "recuperar a versão preparada");
                if (objeto.Saida.Trim() != entrada.Split(' ', 3)[1])
                {
                    throw new FalhaDeOperacaoException("A cópia da versão preparada mudou. Nada foi restaurado.");
                }
            }
        }
        try
        {
            foreach (var arquivo in copia.Arquivos)
            {
                RecusarLinksNoCaminho(raiz, CaminhoNaPasta(raiz, arquivo.Caminho));
            }

            foreach (var arquivo in copia.Arquivos.Where(arquivo => arquivo.Conteudo is null).OrderByDescending(arquivo => arquivo.Caminho.Length))
            {
                var noDisco = CaminhoNaPasta(raiz, arquivo.Caminho);
                if (File.Exists(noDisco))
                {
                    File.Delete(noDisco);
                }
            }

            foreach (var arquivo in copia.Arquivos.Where(arquivo => arquivo.Conteudo is not null))
            {
                var noDisco = CaminhoNaPasta(raiz, arquivo.Caminho);
                if (arquivo.Conteudo is { } conteudo)
                {
                    if (Directory.Exists(noDisco))
                    {
                        var pastas = Directory.EnumerateDirectories(noDisco, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint }).ToArray();
                        foreach (var pasta in pastas.OrderByDescending(pasta => pasta.Length))
                        {
                            Directory.Delete(pasta, recursive: false);
                        }
                        Directory.Delete(noDisco, recursive: false);
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(noDisco)!);
                    var temporario = Path.Combine(Path.GetDirectoryName(noDisco)!, $".fadda-restaurar-{Guid.NewGuid():N}");
                    try
                    {
                        await File.WriteAllBytesAsync(temporario, conteudo, CancellationToken.None);
                        File.Move(temporario, noDisco, overwrite: true);
                    }
                    finally
                    {
                        if (File.Exists(temporario))
                        {
                            File.Delete(temporario);
                        }
                    }
                }
            }
        }
        catch (Exception falha) when (falha is IOException or UnauthorizedAccessException)
        {
            throw new FalhaDeOperacaoException($"Não foi possível devolver os arquivos à pasta: {falha.Message} Atualize e confira as listas.", falha);
        }

        var impressaoParcial = copia.Alteracao is { } alteracao ? await LerImpressaoAsync(raiz, alteracao, CancellationToken.None) : null;
        try
        {
            var semEntrada = copia.Arquivos.Where(arquivo => arquivo.EntradaNoIndice is null || arquivo.IntencaoDeAdicionar).Select(arquivo => arquivo.Caminho).ToArray();
            if (semEntrada.Length > 0)
            {
                GarantirSucessoAoDesfazer(await ExecutarAsync(raiz, CancellationToken.None, ["update-index", "--force-remove", "--", .. semEntrada]));
                impressaoParcial = copia.Alteracao is { } aposRemover ? await LerImpressaoAsync(raiz, aposRemover, CancellationToken.None) : null;
            }

            var entradas = string.Concat(copia.Arquivos
                .Where(arquivo => arquivo.EntradaNoIndice is not null && !arquivo.IntencaoDeAdicionar)
                .Select(arquivo => arquivo.EntradaNoIndice + "\0"));
            if (entradas.Length > 0)
            {
                GarantirSucessoAoDesfazer(await ExecutarAsync(raiz, entradas, prazoDeResposta, CancellationToken.None, "update-index", "-z", "--index-info"));
                impressaoParcial = copia.Alteracao is { } aposPreparar ? await LerImpressaoAsync(raiz, aposPreparar, CancellationToken.None) : null;
            }

            var intencoes = copia.Arquivos.Where(arquivo => arquivo.IntencaoDeAdicionar).Select(arquivo => arquivo.Caminho).ToArray();
            if (intencoes.Length > 0)
            {
                GarantirSucessoAoDesfazer(await ExecutarAsync(raiz, CancellationToken.None, ["--literal-pathspecs", "add", "--intent-to-add", "--force", "--", .. intencoes]));
            }
        }
        catch (FalhaDeOperacaoException falha) when (impressaoParcial is not null && falha is not GitAindaEmExecucaoException)
        {
            throw new RestauracaoParcialException(falha.Message + " A cópia foi mantida; depois de resolver o impedimento, Ctrl+Z tenta concluir.", impressaoParcial, falha);
        }
    }

    private static void RecusarLinksNoCaminho(string raiz, string caminho)
    {
        var atual = caminho;
        var limite = Path.GetFullPath(raiz).TrimEnd(Path.DirectorySeparatorChar).Length;
        while (atual.Length >= limite)
        {
            if (new FileInfo(atual).LinkTarget is not null || new DirectoryInfo(atual).LinkTarget is not null)
            {
                throw new FalhaDeOperacaoException("O caminho contém um link. Nada foi alterado, para preservar o destino externo.");
            }
            atual = Path.GetDirectoryName(atual)!;
            if (atual is null)
            {
                break;
            }
        }
    }

    private static void GarantirSucessoAoDesfazer((int Codigo, string Saida, string Erro) resultado)
    {
        if (resultado.Codigo != 0)
        {
            throw new FalhaDeOperacaoException($"Os arquivos voltaram à pasta, mas a preparação não pôde ser refeita. Atualize e confira as listas. {MensagemDoGit.Resumir(resultado.Erro, resultado.Saida)}");
        }
    }

    private async Task<string?> LerEntradaNoIndiceAsync(string raiz, string caminho, CancellationToken cancelamento)
    {
        var resultado = await ExecutarAsync(raiz, cancelamento, "--literal-pathspecs", "ls-files", "--stage", "-z", "--", caminho);
        GarantirSucesso(resultado, $"guardar {caminho}");
        return resultado.Saida.Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(entrada => entrada.Split('\t', 2) is [_, var nome] && string.Equals(nome, caminho, StringComparison.Ordinal));
    }

    private async Task<bool> TemIntencaoDeAdicionarAsync(string raiz, string caminho, CancellationToken cancelamento)
    {
        var resultado = await ExecutarAsync(raiz, cancelamento, "--no-optional-locks", "--literal-pathspecs", "status", "--porcelain=v2", "-z", "--untracked-files=no", "--", caminho);
        GarantirSucesso(resultado, $"guardar {caminho}");
        return resultado.Saida.Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Any(registro => registro.StartsWith("1 .A ", StringComparison.Ordinal) && registro.EndsWith(" " + caminho, StringComparison.Ordinal));
    }
}
