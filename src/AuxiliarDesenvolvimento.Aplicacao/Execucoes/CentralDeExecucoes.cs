using AuxiliarDesenvolvimento.Aplicacao.Builds;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao.Execucoes;

public interface IBuildRunner
{
    Task<ResultadoDoProcesso> ExecutarAsync(string raiz, ComandoDeBuild comando, IProgress<LinhaDeSaida> saida, CancellationToken cancelamento);
}

public interface IContextPathSynchronizer
{
    Task<ResultadoDoProcesso> SincronizarAsync(
        Repositorio repositorio,
        string caminhoDoScript,
        string destino,
        IProgress<LinhaDeSaida> saida,
        CancellationToken cancelamento);
}

public sealed class CentralDeExecucoes(
    IBuildRunner buildRunner,
    IContextPathSynchronizer sincronizador,
    IGitRepositoryInfo git,
    PublicacaoDoContextPath publicacao)
{
    private readonly Dictionary<(Guid, TipoDeExecucao), Execucao> execucoes = [];
    private readonly Lock trava = new();

    public bool HaSincronizacaoEmAndamento
    {
        get
        {
            lock (trava)
            {
                return execucoes.Values.Any(execucao => execucao.Tipo == TipoDeExecucao.Sincronizacao && execucao.EmExecucao);
            }
        }
    }

    public event EventHandler<Execucao>? ExecucaoIniciada;

    public event EventHandler<Execucao>? ExecucaoConcluida;

    public Execucao? Obter(Guid idDoRepositorio, TipoDeExecucao tipo)
    {
        lock (trava)
        {
            return execucoes.GetValueOrDefault((idDoRepositorio, tipo));
        }
    }

    public IReadOnlyList<Execucao> EmAndamento(Guid idDoRepositorio)
    {
        lock (trava)
        {
            return [.. execucoes.Values.Where(execucao => execucao.IdDoRepositorio == idDoRepositorio && execucao.EmExecucao)];
        }
    }

    public static FerramentaDeBuild? FerramentaDe(Repositorio repositorio) =>
        repositorio.FerramentaDeBuild ?? ComandosDeBuild.Detectar(repositorio.CaminhoLocal);

    public async Task<IReadOnlyList<ClasseDeTeste>> ListarClassesDeTesteAsync(Repositorio repositorio, CancellationToken cancelamento = default)
    {
        if (await git.ObterAsync(repositorio.CaminhoLocal, cancelamento) is not { } informacoes ||
            !Caminhos.SaoIguais(informacoes.Raiz, repositorio.CaminhoLocal))
        {
            throw new FalhaDeOperacaoException(PastaNaoEncontrada(repositorio));
        }

        var arquivos = await git.ListarArquivosAsync(informacoes.Raiz, cancelamento);
        var classes = await Task.Run(() => ClasseDeTeste.Extrair(arquivos.Where(arquivo => Existe(informacoes.Raiz, arquivo, cancelamento))), cancelamento);
        cancelamento.ThrowIfCancellationRequested();
        return classes;
    }

    private static bool Existe(string raiz, string arquivo, CancellationToken cancelamento)
    {
        cancelamento.ThrowIfCancellationRequested();
        return File.Exists(Path.Combine(raiz, arquivo));
    }

    public async Task<Resultado<Execucao>> ExecutarBuildAsync(
        Repositorio repositorio,
        FerramentaDeBuild ferramenta,
        AcaoDeBuild acao,
        ClasseDeTeste? classe = null)
    {
        if (Obter(repositorio.Id, TipoDeExecucao.Build) is { EmExecucao: true } emExecucao)
        {
            return Resultado<Execucao>.Falha($"Já existe um build em execução: {emExecucao.Descricao}.");
        }

        if (await git.ObterAsync(repositorio.CaminhoLocal) is not { } informacoes ||
            !Caminhos.SaoIguais(informacoes.Raiz, repositorio.CaminhoLocal))
        {
            return Resultado<Execucao>.Falha(PastaNaoEncontrada(repositorio));
        }

        var comando = ComandosDeBuild.Montar(ferramenta, acao, classe);
        if (!File.Exists(Path.Combine(repositorio.CaminhoLocal, comando.Wrapper)))
        {
            return Resultado<Execucao>.Falha($"O {comando.Wrapper} não foi encontrado na raiz de {repositorio.NomeOriginal}. Confira se o repositório usa {ferramenta}.");
        }

        if (TentarRegistrar(repositorio, TipoDeExecucao.Build, $"{comando.Descricao} de {repositorio.NomeOriginal}", comando.Texto) is not { } execucao)
        {
            return Resultado<Execucao>.Falha($"Já existe um build de {repositorio.NomeOriginal} em execução.");
        }

        return await ExecutarEConcluirAsync(
            execucao,
            () => buildRunner.ExecutarAsync(repositorio.CaminhoLocal, comando, execucao, execucao.TokenDeCancelamento),
            resultado => InterpretadorDeBuild.Interpretar(execucao.Descricao, resultado, execucao.Linhas));
    }

    public async Task<Resultado<Execucao>> SincronizarAsync(Repositorio repositorio, string? caminhoDoScript)
    {
        if (Obter(repositorio.Id, TipoDeExecucao.Sincronizacao) is { EmExecucao: true })
        {
            return Resultado<Execucao>.Falha($"A sincronização de {repositorio.NomeOriginal} já está em execução.");
        }

        if (string.IsNullOrWhiteSpace(caminhoDoScript) || !File.Exists(caminhoDoScript))
        {
            return Resultado<Execucao>.Falha("Configure o script de sincronização antes de sincronizar.");
        }

        var calculado = publicacao.DestinoDe(repositorio.NomeOriginal, repositorio.CaminhoLocal);
        if (!calculado.Sucesso)
        {
            return Resultado<Execucao>.Falha($"A sincronização não foi iniciada. {calculado.Mensagem}");
        }

        var destino = calculado.Valor!;

        if (await git.ObterAsync(repositorio.CaminhoLocal) is not { } informacoes ||
            !Caminhos.SaoIguais(informacoes.Raiz, repositorio.CaminhoLocal))
        {
            return Resultado<Execucao>.Falha(PastaNaoEncontrada(repositorio));
        }

        if (LimitesDeCaminho.ValidarDestino(destino, informacoes.TamanhoDoHash) is { } erroDoDestino)
        {
            return Resultado<Execucao>.Falha($"A sincronização não foi iniciada. {erroDoDestino}");
        }

        var origem = LimitesDeCaminho.VerificarOrigem(informacoes.Raiz, await git.ListarArquivosAsync(informacoes.Raiz));
        if (origem.DescreverAviso() is { } aviso)
        {
            return Resultado<Execucao>.Falha($"A sincronização não foi iniciada. {aviso}");
        }

        if (TentarRegistrar(repositorio, TipoDeExecucao.Sincronizacao, $"sincronização de {repositorio.NomeOriginal}") is not { } execucao)
        {
            return Resultado<Execucao>.Falha($"A sincronização de {repositorio.NomeOriginal} já está em execução.");
        }

        return await ExecutarEConcluirAsync(
            execucao,
            () => sincronizador.SincronizarAsync(repositorio, caminhoDoScript, destino, execucao, execucao.TokenDeCancelamento),
            resultado => InterpretadorDeSincronizacao.Interpretar(repositorio.NomeOriginal, resultado, execucao.Linhas));
    }

    public Resultado Cancelar(Guid idDoRepositorio)
    {
        var emAndamento = EmAndamento(idDoRepositorio);
        if (emAndamento.Count == 0)
        {
            return Resultado.Falha("Não há build nem sincronização em execução para este repositório.");
        }

        foreach (var execucao in emAndamento)
        {
            execucao.Cancelar();
        }

        return Resultado.Ok($"Cancelamento solicitado: {string.Join(" e ", emAndamento.Select(execucao => execucao.Descricao))}.");
    }

    public Resultado Cancelar(Guid idDoRepositorio, TipoDeExecucao tipo)
    {
        var execucao = Obter(idDoRepositorio, tipo);
        if (execucao?.Cancelar() != true)
        {
            return Resultado.Falha(tipo == TipoDeExecucao.Build
                ? "Não há build em execução para este repositório."
                : "Não há sincronização em execução para este repositório.");
        }

        return Resultado.Ok($"Cancelamento solicitado: {execucao.Descricao}.");
    }

    private Execucao? TentarRegistrar(Repositorio repositorio, TipoDeExecucao tipo, string descricao, string? comando = null)
    {
        Execucao execucao;
        lock (trava)
        {
            var chave = (repositorio.Id, tipo);
            if (execucoes.GetValueOrDefault(chave) is { EmExecucao: true })
            {
                return null;
            }

            execucao = new Execucao(repositorio.Id, repositorio.NomeOriginal, tipo, descricao, comando);
            execucoes[chave] = execucao;
        }

        ExecucaoIniciada?.Invoke(this, execucao);
        return execucao;
    }

    private async Task<Resultado<Execucao>> ExecutarEConcluirAsync(
        Execucao execucao,
        Func<Task<ResultadoDoProcesso>> executar,
        Func<ResultadoDoProcesso, ResumoDaExecucao> interpretar)
    {
        ResultadoDoProcesso resultado;
        try
        {
            resultado = await executar();
        }
        catch (OperationCanceledException) when (execucao.TokenDeCancelamento.IsCancellationRequested)
        {
            resultado = ResultadoDoProcesso.Cancelado();
        }
        catch (FalhaDeOperacaoException falha)
        {
            return Concluir(execucao, new ResumoDaExecucao(SituacaoDaExecucao.Falhou, falha.Message));
        }

        return Concluir(execucao, interpretar(resultado));
    }

    private Resultado<Execucao> Concluir(Execucao execucao, ResumoDaExecucao resumo)
    {
        execucao.Concluir(resumo);
        ExecucaoConcluida?.Invoke(this, execucao);
        return Resultado<Execucao>.Ok(execucao, resumo.MensagemFinal);
    }

    private static string PastaNaoEncontrada(Repositorio repositorio) =>
        $"A pasta de {repositorio.NomeOriginal} não foi encontrada ou não é um repositório Git. Use Localizar repositório.";
}
