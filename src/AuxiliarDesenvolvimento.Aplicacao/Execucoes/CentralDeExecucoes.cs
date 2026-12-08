using AuxiliarDesenvolvimento.Aplicacao.Aplicacoes;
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
    PublicacaoDoContextPath publicacao,
    ICaminhosFisicos caminhosFisicos)
{
    private readonly Dictionary<(Guid, TipoDeExecucao), Execucao> execucoes = [];
    private readonly Dictionary<(Guid, TipoDeExecucao), Operacao> operacoes = [];
    private readonly HashSet<Guid> fechando = [];
    private readonly Dictionary<Guid, SemaphoreSlim> evidencias = [];
    private readonly HashSet<Guid> publicandoEvidencia = [];
    private readonly Dictionary<Guid, EvidenciaAdiada> evidenciasAdiadas = [];
    private readonly Lock trava = new();

    public bool HaSincronizacaoEmAndamento
    {
        get
        {
            lock (trava)
            {
                return operacoes.Keys.Any(chave => chave.Item2 == TipoDeExecucao.Sincronizacao);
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

    public IReadOnlyList<string> EmAndamento(Guid idDoRepositorio)
    {
        lock (trava)
        {
            return [.. DoRepositorio(idDoRepositorio).Select(operacao => operacao.Descricao)];
        }
    }

    public static FerramentaDeBuild? FerramentaDe(Repositorio repositorio) =>
        repositorio.FerramentaDeBuild ?? ComandosDeBuild.Detectar(repositorio.CaminhoLocal);

    public async Task<IReadOnlyList<ClasseDeTeste>> ListarClassesDeTesteAsync(Repositorio repositorio, CancellationToken cancelamento = default)
    {
        var operacao = Reservar(repositorio, TipoDeExecucao.Build, $"listagem das classes de teste de {repositorio.NomeOriginal}")
            ?? throw new FalhaDeOperacaoException(Recusa(repositorio, TipoDeExecucao.Build));
        using var vinculado = CancellationTokenSource.CreateLinkedTokenSource(cancelamento, operacao.Token);
        try
        {
            if (await git.ObterAsync(repositorio.CaminhoLocal, vinculado.Token) is not { } informacoes ||
                !Caminhos.SaoIguais(informacoes.Raiz, repositorio.CaminhoLocal))
            {
                throw new FalhaDeOperacaoException(PastaNaoEncontrada(repositorio));
            }

            var arquivos = await git.ListarArquivosAsync(informacoes.Raiz, vinculado.Token);
            var classes = await Task.Run(() => ClasseDeTeste.Extrair(arquivos.Where(arquivo => Existe(informacoes.Raiz, arquivo, vinculado.Token))), vinculado.Token);
            vinculado.Token.ThrowIfCancellationRequested();
            return classes;
        }
        catch (OperationCanceledException) when (operacao.Token.IsCancellationRequested && !cancelamento.IsCancellationRequested)
        {
            throw new FalhaDeOperacaoException($"A listagem das classes de teste de {repositorio.NomeOriginal} foi cancelada.");
        }
        finally
        {
            Liberar(repositorio.Id, TipoDeExecucao.Build, operacao);
        }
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
        var comando = ComandosDeBuild.Montar(ferramenta, acao, classe);
        var descricao = $"{comando.Descricao} de {repositorio.NomeOriginal}";
        if (Reservar(repositorio, TipoDeExecucao.Build, $"preparação do {descricao}") is not { } operacao)
        {
            return Resultado<Execucao>.Falha(Recusa(repositorio, TipoDeExecucao.Build));
        }

        try
        {
            if (await git.ObterAsync(repositorio.CaminhoLocal, operacao.Token) is not { } informacoes ||
                !Caminhos.SaoIguais(informacoes.Raiz, repositorio.CaminhoLocal))
            {
                return Resultado<Execucao>.Falha(PastaNaoEncontrada(repositorio));
            }

            operacao.Token.ThrowIfCancellationRequested();
            var execucao = Registrar(repositorio, TipoDeExecucao.Build, operacao, descricao, comando.Texto);
            if (!File.Exists(Path.Combine(repositorio.CaminhoLocal, comando.Wrapper)))
            {
                var motivo = $"O {comando.Wrapper} não foi encontrado na raiz de {repositorio.NomeOriginal}. Confira se o repositório usa {ferramenta}.";
                Concluir(execucao, new ResumoDaExecucao(SituacaoDaExecucao.FalhaAoIniciar, motivo));
                return Resultado<Execucao>.Falha($"{motivo} {await GravarLogAsync(execucao, repositorio)}", execucao);
            }

            var concluido = await ExecutarEConcluirAsync(
                execucao,
                () => buildRunner.ExecutarAsync(repositorio.CaminhoLocal, comando, execucao, execucao.TokenDeCancelamento),
                resultado => InterpretadorDeBuild.Interpretar(execucao.Descricao, resultado, execucao.Linhas));
            return Resultado<Execucao>.Ok(execucao, $"{concluido.Mensagem} {await GravarLogAsync(execucao, repositorio)}");
        }
        catch (OperationCanceledException) when (operacao.Token.IsCancellationRequested)
        {
            return Resultado<Execucao>.Falha($"O {descricao} foi cancelado antes de começar.");
        }
        finally
        {
            Liberar(repositorio.Id, TipoDeExecucao.Build, operacao);
        }
    }

    public static string? RecusaDasVariaveis(Repositorio repositorio)
    {
        var variaveis = repositorio.VariaveisDeAmbiente ?? [];
        if (variaveis.FirstOrDefault(variavel => !variavel.Disponivel) is { } ilegivel)
        {
            return $"O valor da variável de ambiente {ilegivel.Nome} não pôde ser lido neste usuário do Windows. Informe-o de novo em Variáveis de ambiente, na aba Build.";
        }

        return VariavelDeAmbiente.Validar(variaveis) is { } erro
            ? $"{erro} Corrija em Variáveis de ambiente, na aba Build."
            : null;
    }

    public async Task<Resultado<Execucao>> ExecutarAplicacaoAsync(Repositorio repositorio, FerramentaDeBuild ferramenta, ModoDeExecucao modo)
    {
        var porta = repositorio.ConfiguracaoDeDebug.Porta;
        var montado = ComandosDaAplicacao.Montar(ferramenta, repositorio.PerfilDoSpring, modo, porta);
        if (!montado.Sucesso)
        {
            return Resultado<Execucao>.Falha(montado.Mensagem);
        }

        if (RecusaDasVariaveis(repositorio) is { } recusa)
        {
            return Resultado<Execucao>.Falha(recusa);
        }

        var variaveis = repositorio.VariaveisDeAmbiente ?? [];
        var comando = montado.Valor! with
        {
            Ambiente = variaveis.Count == 0 ? null : variaveis.ToDictionary(variavel => variavel.Nome, variavel => variavel.Valor!, StringComparer.OrdinalIgnoreCase),
        };
        var descricao = $"{comando.Descricao} de {repositorio.NomeOriginal}";
        if (Reservar(repositorio, TipoDeExecucao.Aplicacao, $"preparação da {descricao}") is not { } operacao)
        {
            return Resultado<Execucao>.Falha(Recusa(repositorio, TipoDeExecucao.Aplicacao));
        }

        try
        {
            if (await git.ObterAsync(repositorio.CaminhoLocal, operacao.Token) is not { } informacoes ||
                !Caminhos.SaoIguais(informacoes.Raiz, repositorio.CaminhoLocal))
            {
                return Resultado<Execucao>.Falha(PastaNaoEncontrada(repositorio));
            }

            operacao.Token.ThrowIfCancellationRequested();
            var execucao = Registrar(repositorio, TipoDeExecucao.Aplicacao, operacao, descricao, comando.Texto);
            if (!File.Exists(Path.Combine(repositorio.CaminhoLocal, comando.Wrapper)))
            {
                var motivo = $"O {comando.Wrapper} não foi encontrado na raiz de {repositorio.NomeOriginal}. A execução da aplicação usa o wrapper do repositório.";
                Concluir(execucao, new ResumoDaExecucao(SituacaoDaExecucao.FalhaAoIniciar, motivo));
                return Resultado<Execucao>.Falha(motivo, execucao);
            }

            return await ExecutarEConcluirAsync(
                execucao,
                () => buildRunner.ExecutarAsync(repositorio.CaminhoLocal, comando, execucao, execucao.TokenDeCancelamento),
                resultado => SaidaDaAplicacao.Interpretar(repositorio.NomeOriginal, comando.Descricao, resultado, execucao.Linhas, porta));
        }
        catch (OperationCanceledException) when (operacao.Token.IsCancellationRequested)
        {
            return Resultado<Execucao>.Falha($"A {descricao} foi cancelada antes de começar.");
        }
        finally
        {
            Liberar(repositorio.Id, TipoDeExecucao.Aplicacao, operacao);
        }
    }

    private async Task<string> GravarLogAsync(Execucao execucao, Repositorio repositorio)
    {
        var conteudoNoRepositorio = await Task.Run(() => LogDeBuild.ConteudoNoRepositorio(execucao, repositorio.CaminhoLocal));
        var evidencia = EvidenciaDe(repositorio.Id);
        await evidencia.WaitAsync();
        try
        {
            bool adiar;
            lock (trava)
            {
                adiar = publicandoEvidencia.Contains(repositorio.Id);
                if (adiar)
                {
                    evidenciasAdiadas[repositorio.Id] = new EvidenciaAdiada(execucao, repositorio.CaminhoLocal, conteudoNoRepositorio);
                }
            }

            execucao.RegistrarLogNoRepositorio(adiar
                ? $"O {LogDeBuild.UltimoNoRepositorio} será atualizado ao fim da sincronização em andamento."
                : await Task.Run(() => LogDeBuild.GravarNoRepositorioAsync(repositorio.CaminhoLocal, conteudoNoRepositorio, caminhosFisicos)));
        }
        finally
        {
            evidencia.Release();
        }

        return execucao.MensagemDoLog!;
    }

    private async Task<string?> EncerrarPublicacaoDaEvidenciaAsync(Guid idDoRepositorio, SemaphoreSlim evidencia)
    {
        lock (trava)
        {
            if (!evidenciasAdiadas.ContainsKey(idDoRepositorio))
            {
                publicandoEvidencia.Remove(idDoRepositorio);
                return null;
            }
        }

        await evidencia.WaitAsync();
        try
        {
            EvidenciaAdiada? adiada;
            lock (trava)
            {
                publicandoEvidencia.Remove(idDoRepositorio);
                if (!evidenciasAdiadas.Remove(idDoRepositorio, out adiada))
                {
                    return null;
                }
            }

            var noRepositorio = await Task.Run(() => LogDeBuild.GravarNoRepositorioAsync(adiada.Raiz, adiada.Conteudo, caminhosFisicos));
            adiada.Execucao.RegistrarLogNoRepositorio(noRepositorio);
            return noRepositorio;
        }
        finally
        {
            evidencia.Release();
        }
    }

    private SemaphoreSlim EvidenciaDe(Guid idDoRepositorio)
    {
        lock (trava)
        {
            if (!evidencias.TryGetValue(idDoRepositorio, out var evidencia))
            {
                evidencia = new SemaphoreSlim(1, 1);
                evidencias[idDoRepositorio] = evidencia;
            }

            return evidencia;
        }
    }

    private Resultado<string> ValidarDestino(Repositorio repositorio, int tamanhoDoHash, IReadOnlyList<Repositorio> cadastrados)
    {
        var calculado = publicacao.DestinoDe(repositorio);
        if (!calculado.Sucesso)
        {
            return calculado;
        }

        var destino = calculado.Valor!;
        var erro = LimitesDeCaminho.ValidarDestino(destino, tamanhoDoHash, repositorio.CaminhoDoContextPath is not null)
            ?? publicacao.ConflitoComOutrosCadastros(destino, repositorio.Id, cadastrados)
            ?? AssociacaoDoContextPath.Verificar(destino, repositorio.CaminhoLocal);
        return erro is null ? Resultado<string>.Ok(destino, destino) : Resultado<string>.Falha(erro, destino);
    }
    public async Task<Resultado<Execucao>> SincronizarAsync(Repositorio repositorio, string? caminhoDoScript, IReadOnlyList<Repositorio> cadastrados)
    {
        if (Reservar(repositorio, TipoDeExecucao.Sincronizacao, $"preparação da sincronização de {repositorio.NomeOriginal}") is not { } operacao)
        {
            return Resultado<Execucao>.Falha(Recusa(repositorio, TipoDeExecucao.Sincronizacao));
        }

        try
        {
            if (string.IsNullOrWhiteSpace(caminhoDoScript) || !File.Exists(caminhoDoScript))
            {
                return Resultado<Execucao>.Falha("Configure o script de sincronização antes de sincronizar.");
            }

            if (await git.ObterAsync(repositorio.CaminhoLocal, operacao.Token) is not { } informacoes ||
                !Caminhos.SaoIguais(informacoes.Raiz, repositorio.CaminhoLocal))
            {
                return Resultado<Execucao>.Falha(PastaNaoEncontrada(repositorio));
            }

            var origem = LimitesDeCaminho.VerificarOrigem(informacoes.Raiz, await git.ListarArquivosAsync(informacoes.Raiz, operacao.Token));
            if (origem.DescreverAviso() is { } aviso)
            {
                return Resultado<Execucao>.Falha($"A sincronização não foi iniciada. {aviso}");
            }

            var validado = await Task.Run(() => ValidarDestino(repositorio, informacoes.TamanhoDoHash, cadastrados), operacao.Token);
            operacao.Token.ThrowIfCancellationRequested();
            if (!validado.Sucesso)
            {
                return Resultado<Execucao>.Falha($"A sincronização não foi iniciada. {validado.Mensagem}");
            }

            var destino = validado.Valor!;
            var evidencia = EvidenciaDe(repositorio.Id);
            lock (trava)
            {
                publicandoEvidencia.Add(repositorio.Id);
            }

            Resultado<Execucao>? sincronizado = null;
            try
            {
                await evidencia.WaitAsync(operacao.Token);
                evidencia.Release();
                operacao.Token.ThrowIfCancellationRequested();
                var execucao = Registrar(repositorio, TipoDeExecucao.Sincronizacao, operacao, $"sincronização de {repositorio.NomeOriginal}");
                sincronizado = await ExecutarEConcluirAsync(
                    execucao,
                    () => sincronizador.SincronizarAsync(repositorio, caminhoDoScript, destino, execucao, execucao.TokenDeCancelamento),
                    resultado => InterpretadorDeSincronizacao.Interpretar(repositorio.NomeOriginal, resultado, execucao.Linhas));
            }
            finally
            {
                var adiada = await EncerrarPublicacaoDaEvidenciaAsync(repositorio.Id, evidencia);
                if (sincronizado is not null && adiada is not null)
                {
                    sincronizado = sincronizado with { Mensagem = $"{sincronizado.Mensagem} Build concluído durante a sincronização: {adiada}" };
                }
            }

            return sincronizado!;
        }
        catch (OperationCanceledException) when (operacao.Token.IsCancellationRequested)
        {
            return Resultado<Execucao>.Falha($"A sincronização de {repositorio.NomeOriginal} foi cancelada antes de começar.");
        }
        finally
        {
            Liberar(repositorio.Id, TipoDeExecucao.Sincronizacao, operacao);
        }
    }

    public Resultado Cancelar(Guid idDoRepositorio)
    {
        List<Operacao> canceladas;
        lock (trava)
        {
            canceladas = [.. DoRepositorio(idDoRepositorio)];
        }

        if (canceladas.Count == 0)
        {
            return Resultado.Falha("Não há build nem sincronização em andamento para este repositório.");
        }

        foreach (var operacao in canceladas)
        {
            operacao.Cancelar();
        }

        return Resultado.Ok($"Cancelamento solicitado: {string.Join(" e ", canceladas.Select(operacao => operacao.Descricao))}.");
    }

    public Resultado Cancelar(Guid idDoRepositorio, TipoDeExecucao tipo)
    {
        Operacao? operacao;
        lock (trava)
        {
            operacao = operacoes.GetValueOrDefault((idDoRepositorio, tipo));
        }

        if (operacao is null)
        {
            return Resultado.Falha(tipo switch
            {
                TipoDeExecucao.Build => "Não há build em andamento para este repositório.",
                TipoDeExecucao.Aplicacao => "A aplicação deste repositório não está em execução pelo FADDA.",
                _ => "Não há sincronização em andamento para este repositório.",
            });
        }

        operacao.Cancelar();
        return Resultado.Ok($"Cancelamento solicitado: {operacao.Descricao}.");
    }

    public IReadOnlyList<string> IniciarFechamento(Guid idDoRepositorio)
    {
        lock (trava)
        {
            fechando.Add(idDoRepositorio);
            return [.. DoRepositorio(idDoRepositorio).Select(operacao => operacao.Descricao)];
        }
    }

    public void ConcluirFechamento(Guid idDoRepositorio)
    {
        lock (trava)
        {
            fechando.Remove(idDoRepositorio);
        }
    }

    public async Task<Resultado> CancelarEAguardarAsync(Guid idDoRepositorio, TimeSpan prazo)
    {
        var limite = Task.Delay(prazo);
        List<Operacao> ativas;
        lock (trava)
        {
            ativas = [.. DoRepositorio(idDoRepositorio)];
        }

        foreach (var operacao in ativas)
        {
            operacao.Cancelar();
        }

        await Task.WhenAny(Task.WhenAll(ativas.Select(operacao => operacao.Termino)), limite);
        var restantes = ativas.Where(operacao => !operacao.Termino.IsCompleted).Select(operacao => operacao.Descricao).ToList();
        return restantes.Count == 0
            ? Resultado.Ok("Operações encerradas.")
            : Resultado.Falha($"Ainda não terminou: {string.Join(" e ", restantes)}.");
    }

    private IEnumerable<Operacao> DoRepositorio(Guid idDoRepositorio) =>
        operacoes.Where(par => par.Key.Item1 == idDoRepositorio).Select(par => par.Value);

    private Operacao? Reservar(Repositorio repositorio, TipoDeExecucao tipo, string descricao)
    {
        lock (trava)
        {
            if (fechando.Contains(repositorio.Id) || operacoes.ContainsKey((repositorio.Id, tipo)))
            {
                return null;
            }

            var operacao = new Operacao(descricao);
            operacoes[(repositorio.Id, tipo)] = operacao;
            return operacao;
        }
    }

    private string Recusa(Repositorio repositorio, TipoDeExecucao tipo)
    {
        lock (trava)
        {
            if (fechando.Contains(repositorio.Id))
            {
                return $"{repositorio.NomeOriginal} está sendo fechado. Nenhuma operação nova foi iniciada.";
            }

            var emAndamento = operacoes.GetValueOrDefault((repositorio.Id, tipo))?.Descricao;
            return tipo switch
            {
                TipoDeExecucao.Build => $"Já existe um build de {repositorio.NomeOriginal} em andamento: {emAndamento}.",
                TipoDeExecucao.Aplicacao => $"A aplicação {repositorio.NomeOriginal} já está em execução: {emAndamento}. Use Ctrl+F2 para parar.",
                _ => $"A sincronização de {repositorio.NomeOriginal} já está em andamento.",
            };
        }
    }

    private void Liberar(Guid idDoRepositorio, TipoDeExecucao tipo, Operacao operacao)
    {
        lock (trava)
        {
            operacoes.Remove((idDoRepositorio, tipo));
        }

        operacao.Concluir();
    }

    private Execucao Registrar(Repositorio repositorio, TipoDeExecucao tipo, Operacao operacao, string descricao, string? comando = null)
    {
        var execucao = new Execucao(repositorio.Id, repositorio.NomeOriginal, tipo, descricao, comando);
        lock (trava)
        {
            execucoes[(repositorio.Id, tipo)] = execucao;
        }

        operacao.Iniciar(execucao);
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

    private sealed record EvidenciaAdiada(Execucao Execucao, string Raiz, string Conteudo);

    private sealed class Operacao(string descricao)
    {
        private readonly CancellationTokenSource cancelamento = new();
        private readonly TaskCompletionSource termino = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly Lock trava = new();
        private Execucao? execucao;

        public string Descricao { get; private set; } = descricao;

        public CancellationToken Token => cancelamento.Token;

        public Task Termino => termino.Task;

        public void Iniciar(Execucao iniciada)
        {
            lock (trava)
            {
                execucao = iniciada;
                Descricao = iniciada.Descricao;
                if (cancelamento.IsCancellationRequested)
                {
                    iniciada.Cancelar();
                }
            }
        }

        public void Cancelar()
        {
            lock (trava)
            {
                cancelamento.Cancel();
                execucao?.Cancelar();
            }
        }

        public void Concluir() => termino.TrySetResult();
    }
}
