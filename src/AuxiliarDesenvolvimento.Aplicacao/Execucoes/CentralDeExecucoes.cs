using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao.Execucoes;

public interface IBuildRunner
{
    Task<ResultadoDoProcesso> ExecutarAsync(Repositorio repositorio, IProgress<LinhaDeSaida> saida, CancellationToken cancelamento);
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

    public event EventHandler<Execucao>? ExecucaoIniciada;

    public event EventHandler<Execucao>? ExecucaoConcluida;

    public Execucao? Obter(Guid idDoRepositorio, TipoDeExecucao tipo) => execucoes.GetValueOrDefault((idDoRepositorio, tipo));

    public IReadOnlyList<Execucao> EmAndamento(Guid idDoRepositorio) =>
        [.. execucoes.Values.Where(execucao => execucao.IdDoRepositorio == idDoRepositorio && execucao.EmExecucao)];

    public async Task<Resultado<Execucao>> ExecutarBuildAsync(Repositorio repositorio)
    {
        if (Obter(repositorio.Id, TipoDeExecucao.Build) is { EmExecucao: true })
        {
            return Resultado<Execucao>.Falha($"O build de {repositorio.NomeOriginal} já está em execução.");
        }

        if (string.IsNullOrWhiteSpace(repositorio.ComandoDeBuild))
        {
            return Resultado<Execucao>.Falha($"Configure o comando de build de {repositorio.NomeOriginal} antes de executar.");
        }

        if (await git.ObterAsync(repositorio.CaminhoLocal) is null)
        {
            return Resultado<Execucao>.Falha(PastaNaoEncontrada(repositorio));
        }

        var execucao = Registrar(repositorio, TipoDeExecucao.Build);
        var resultado = await buildRunner.ExecutarAsync(repositorio, execucao, execucao.TokenDeCancelamento);
        return Concluir(execucao, InterpretadorDeBuild.Interpretar(repositorio.NomeOriginal, resultado, execucao.Linhas));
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

        if (publicacao.DestinoDe(repositorio.NomeOriginal) is not { Sucesso: true, Valor: { } destino })
        {
            return Resultado<Execucao>.Falha($"A sincronização não foi iniciada. {PublicacaoDoContextPath.OneDriveNaoEncontrado}");
        }

        if (await git.ObterAsync(repositorio.CaminhoLocal) is not { } informacoes)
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

        var execucao = Registrar(repositorio, TipoDeExecucao.Sincronizacao);
        var resultado = await sincronizador.SincronizarAsync(repositorio, caminhoDoScript, destino, execucao, execucao.TokenDeCancelamento);
        return Concluir(execucao, InterpretadorDeSincronizacao.Interpretar(repositorio.NomeOriginal, resultado, execucao.Linhas));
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

    private Execucao Registrar(Repositorio repositorio, TipoDeExecucao tipo)
    {
        var execucao = new Execucao(repositorio.Id, repositorio.NomeOriginal, tipo);
        execucoes[(repositorio.Id, tipo)] = execucao;
        ExecucaoIniciada?.Invoke(this, execucao);
        return execucao;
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
