using AuxiliarDesenvolvimento.Aplicacao.Codigo;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao.Depuracao;

public enum EstadoDaSessao
{
    Desconectada,
    Conectando,
    EmExecucao,
    Pausada,
}

public sealed record ParadaAtual(ExecucaoParada Evento, LocalNoRepositorio Local);

public sealed class SessaoDeDepuracao(IFabricaDeDepurador fabrica, PontosDeParada pontosDeParada, ArquivosDeCodigo arquivos)
{
    private const string MensagemDeFechamento = "O aplicativo está fechando. A depuração não será iniciada.";
    private const string MensagemDeInterrupcao = "A conexão de depuração foi interrompida porque o repositório foi fechado.";

    private readonly Dictionary<(string Arquivo, int Linha), BreakpointAtualizado> estados = [];
    private readonly HashSet<(string Arquivo, int Linha)> emEnvio = [];
    private IReadOnlyList<string> arquivosDoRepositorio = [];
    private IJavaDebugger? depurador;
    private bool sincronizandoBreakpoints;
    private bool encerrandoPeloUsuario;
    private bool aplicativoFechando;
    private int geracao;
    private Task conexaoEmAndamento = Task.CompletedTask;
    private Task descarteEmAndamento = Task.CompletedTask;

    public event EventHandler? EstadoMudou;

    public event EventHandler<string>? Aviso;

    public event EventHandler<ParadaAtual>? Parou;

    public EstadoDaSessao Estado { get; private set; }

    public Repositorio? Repositorio { get; private set; }

    public ParadaAtual? Parada { get; private set; }

    public Task<Resultado> ConectarAsync(Repositorio repositorio, int porta)
    {
        if (aplicativoFechando)
        {
            return Task.FromResult(Resultado.Falha(MensagemDeFechamento));
        }

        if (Estado != EstadoDaSessao.Desconectada)
        {
            return Task.FromResult(Resultado.Falha($"Já existe uma sessão de depuração com {Repositorio?.NomeOriginal}. Desconecte antes de conectar de novo."));
        }

        var conexao = ConectarNaGeracaoAsync(repositorio, porta, geracao);
        conexaoEmAndamento = conexao;
        return conexao;
    }

    private async Task<Resultado> ConectarNaGeracaoAsync(Repositorio repositorio, int porta, int geracaoDaConexao)
    {
        Repositorio = repositorio;
        MudarEstado(EstadoDaSessao.Conectando);
        try
        {
            arquivosDoRepositorio = await arquivos.ListarAsync(repositorio);
            if (geracaoDaConexao != geracao)
            {
                return Resultado.Falha(MotivoDaInterrupcao());
            }

            var criado = fabrica.Criar();
            depurador = criado;
            criado.EventoRecebido += AoReceberEvento;
            var jvm = await criado.ConectarAsync(porta);
            if (geracaoDaConexao != geracao)
            {
                return Resultado.Falha(MotivoDaInterrupcao());
            }

            sincronizandoBreakpoints = true;
            await SincronizarBreakpointsAsync(criado, repositorio.Id);
            sincronizandoBreakpoints = false;
            if (geracaoDaConexao != geracao)
            {
                return Resultado.Falha(MotivoDaInterrupcao());
            }

            await criado.LiberarInicioAsync();
            if (geracaoDaConexao != geracao)
            {
                return Resultado.Falha(MotivoDaInterrupcao());
            }

            if (!ReferenceEquals(depurador, criado))
            {
                return Resultado.Falha("A aplicação encerrou a conexão de depuração logo após conectar.");
            }

            if (Estado == EstadoDaSessao.Conectando)
            {
                MudarEstado(EstadoDaSessao.EmExecucao);
            }

            return Resultado.Ok($"Conectado a {repositorio.NomeOriginal} na porta {porta}, {jvm}. {ResumoDosBreakpoints()}");
        }
        catch (FalhaDeOperacaoException falha)
        {
            if (geracaoDaConexao != geracao)
            {
                return Resultado.Falha(MotivoDaInterrupcao());
            }

            await DescartarAsync();
            return Resultado.Falha(falha.Message);
        }
        finally
        {
            sincronizandoBreakpoints = false;
        }
    }

    private string MotivoDaInterrupcao() => aplicativoFechando ? MensagemDeFechamento : MensagemDeInterrupcao;

    public async Task<Resultado> AlternarBreakpointAsync(Repositorio repositorio, string arquivo, int linha, string textoDaLinha)
    {
        var caminho = arquivo.Replace('\\', '/');
        if (pontosDeParada.Contem(repositorio.Id, caminho, linha))
        {
            pontosDeParada.Alternar(repositorio.Id, caminho, linha);
            estados.Remove(Chave(caminho, linha));
            if (EstaConectadoA(repositorio))
            {
                return await ExecutarAsync(depurador!.RemoverBreakpointAsync(caminho, linha), $"Breakpoint removido da linha {linha}.");
            }

            return Resultado.Ok($"Breakpoint removido da linha {linha}.");
        }

        if (RegrasDeBreakpoint.MotivoDeRecusa(caminho, textoDaLinha) is { } motivo)
        {
            return Resultado.Falha($"Não é possível marcar breakpoint na linha {linha}: {motivo}.");
        }

        pontosDeParada.Alternar(repositorio.Id, caminho, linha);
        var avisoDeModulos = await AvisoDeModulosAsync(repositorio, caminho);
        if (!EstaConectadoA(repositorio))
        {
            return Resultado.Ok($"Breakpoint marcado na linha {linha}. Ele será enviado à aplicação ao conectar.{avisoDeModulos}");
        }

        var chave = Chave(caminho, linha);
        emEnvio.Add(chave);
        try
        {
            await depurador!.DefinirBreakpointAsync(caminho, linha);
        }
        catch (FalhaDeOperacaoException falha)
        {
            return Resultado.Falha(falha.Message);
        }
        finally
        {
            emEnvio.Remove(chave);
        }

        return Resultado.Ok($"Breakpoint marcado na linha {linha}, {DescreverEstado(chave)}.{avisoDeModulos}");
    }

    public string DescreverBreakpoint(Guid repositorio, string arquivo, int linha)
    {
        var caminho = arquivo.Replace('\\', '/');
        if (!pontosDeParada.Contem(repositorio, caminho, linha))
        {
            return "sem breakpoint";
        }

        return Repositorio?.Id == repositorio && depurador is not null && !sincronizandoBreakpoints && Estado != EstadoDaSessao.Conectando
            ? $"com breakpoint {DescreverEstado(Chave(caminho, linha))}"
            : "com breakpoint, ainda não enviado à aplicação";
    }

    public Task<Resultado> ContinuarAsync() =>
        RetomarAsync(depurador => depurador.ContinuarAsync(), "Execução continuada.");

    public Task<Resultado> AvancarAsync(TipoDePasso passo) =>
        RetomarAsync(depurador => depurador.AvancarAsync(passo), passo switch
        {
            TipoDePasso.Entrar => "Entrando no método.",
            TipoDePasso.Sair => "Saindo do método.",
            _ => "Passando para a próxima linha.",
        });

    public async Task<Resultado> PausarAsync()
    {
        if (Estado != EstadoDaSessao.EmExecucao)
        {
            return Resultado.Falha(Estado == EstadoDaSessao.Pausada ? "A aplicação já está pausada." : "Conecte a uma aplicação antes de pausar.");
        }

        return await ExecutarAsync(depurador!.PausarAsync(), "Pausa solicitada.");
    }

    public async Task<Resultado> DesconectarAsync()
    {
        if (depurador is null)
        {
            return Resultado.Falha("Nenhuma sessão de depuração está conectada.");
        }

        encerrandoPeloUsuario = true;
        try
        {
            await depurador.DesconectarAsync();
        }
        catch (FalhaDeOperacaoException)
        {
        }
        finally
        {
            await DescartarAsync();
            encerrandoPeloUsuario = false;
        }

        return Resultado.Ok("Depuração encerrada. A aplicação continua em execução.");
    }

    public async Task FecharRepositorioAsync()
    {
        geracao++;
        encerrandoPeloUsuario = true;
        try
        {
            if (depurador is { } ativo && Estado is EstadoDaSessao.EmExecucao or EstadoDaSessao.Pausada)
            {
                try
                {
                    await ativo.DesconectarAsync();
                }
                catch (FalhaDeOperacaoException)
                {
                }
            }

            await DescartarAsync();
            await conexaoEmAndamento.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            await descarteEmAndamento;
        }
        finally
        {
            encerrandoPeloUsuario = false;
        }
    }

    public Task EncerrarAsync()
    {
        aplicativoFechando = true;
        return FecharRepositorioAsync();
    }

    public LocalNoRepositorio Resolver(LocalDeExecucao local) =>
        local.Arquivo is { } fonte
            ? LocalizacaoDoFonte.Resolver(arquivosDoRepositorio, fonte)
            : new LocalNoRepositorio(SituacaoDoLocal.Ausente, null, []);

    public Task<IReadOnlyList<QuadroDaPilha>> ObterPilhaAsync() => ExigirPausa().ObterPilhaAsync();

    public Task<VariaveisDoQuadro> ObterVariaveisAsync(int quadro) => ExigirPausa().ObterVariaveisAsync(quadro);

    public Task<IReadOnlyList<VariavelInspecionada>> ExpandirAsync(long objetoId) => ExigirPausa().ExpandirAsync(objetoId);

    public static string DescreverParada(ParadaAtual parada)
    {
        var evento = parada.Evento;
        var local = evento.Local;
        var motivo = evento.Motivo switch
        {
            "breakpoint" => "no breakpoint",
            "passo" => "após o passo",
            "pausa" => "pela pausa",
            _ => evento.Motivo,
        };
        var arquivo = local.Arquivo is null ? local.Classe : Path.GetFileName(local.Arquivo);
        var linha = local.Linha > 0 ? $"linha {local.Linha}" : "sem número de linha";
        var descricao = $"Parado {motivo} em {arquivo}, {linha}, método {local.Metodo}, thread {evento.Thread}.";
        if (evento.PassoInterrompido is { } thread)
        {
            descricao += $" O passo da thread {thread} foi interrompido.";
        }

        return descricao + parada.Local.Situacao switch
        {
            SituacaoDoLocal.Ausente when EhDaPlataformaJava(local.Classe) => " O código é da plataforma Java. A pilha de chamadas leva aos quadros do repositório.",
            SituacaoDoLocal.Ausente => $" O arquivo {local.Arquivo ?? local.Classe} não foi encontrado no repositório. Variáveis e pilha continuam disponíveis.",
            SituacaoDoLocal.Ambiguo => $" O arquivo existe em {parada.Local.Candidatos.Count} módulos: {string.Join(", ", parada.Local.Candidatos)}. Variáveis e pilha continuam disponíveis.",
            _ => string.Empty,
        };
    }

    private static bool EhDaPlataformaJava(string classe) =>
        new[] { "java.", "javax.", "jdk.", "sun.", "com.sun." }.Any(prefixo => classe.StartsWith(prefixo, StringComparison.Ordinal));

    private async Task<Resultado> RetomarAsync(Func<IJavaDebugger, Task> retomada, string mensagem)
    {
        if (Estado != EstadoDaSessao.Pausada)
        {
            return Resultado.Falha(depurador is null ? "Conecte a uma aplicação antes de controlar a execução." : "A aplicação não está pausada.");
        }

        var ativo = depurador!;
        var anterior = Parada;
        Parada = null;
        MudarEstado(EstadoDaSessao.EmExecucao);
        try
        {
            await retomada(ativo);
            return Resultado.Ok(mensagem);
        }
        catch (FalhaDeOperacaoException falha)
        {
            if (!ativo.Ativo && ReferenceEquals(depurador, ativo))
            {
                await DescartarAsync();
                return Resultado.Falha($"{falha.Message} Depuração encerrada.");
            }

            if (!ReferenceEquals(depurador, ativo) || Estado != EstadoDaSessao.EmExecucao || anterior is null)
            {
                return Resultado.Falha(falha.Message);
            }

            Parada = anterior;
            MudarEstado(EstadoDaSessao.Pausada);
            Parou?.Invoke(this, anterior);
            return Resultado.Falha($"{falha.Message} A aplicação continua pausada.");
        }
    }

    private async Task SincronizarBreakpointsAsync(IJavaDebugger alvo, Guid repositorio)
    {
        var enviados = new HashSet<(string Arquivo, int Linha)>();
        while (true)
        {
            var atuais = pontosDeParada.DoRepositorio(repositorio).Select(ponto => (ponto.Arquivo, ponto.Linha)).ToHashSet();
            var removidos = enviados.Except(atuais).ToList();
            var novos = atuais.Except(enviados).ToList();
            if (removidos.Count == 0 && novos.Count == 0)
            {
                return;
            }

            foreach (var (arquivo, linha) in removidos)
            {
                await alvo.RemoverBreakpointAsync(arquivo, linha);
                enviados.Remove((arquivo, linha));
            }

            foreach (var (arquivo, linha) in novos.Where(novo => pontosDeParada.Contem(repositorio, novo.Arquivo, novo.Linha)))
            {
                await alvo.DefinirBreakpointAsync(arquivo, linha);
                enviados.Add((arquivo, linha));
            }
        }
    }

    private static async Task<Resultado> ExecutarAsync(Task comando, string mensagem)
    {
        try
        {
            await comando;
            return Resultado.Ok(mensagem);
        }
        catch (FalhaDeOperacaoException falha)
        {
            return Resultado.Falha(falha.Message);
        }
    }

    private IJavaDebugger ExigirPausa() =>
        Estado == EstadoDaSessao.Pausada && depurador is not null
            ? depurador
            : throw new FalhaDeOperacaoException("A aplicação não está pausada.");

    private void AoReceberEvento(object? origem, EventoDeDepuracao evento)
    {
        if (!ReferenceEquals(origem, depurador))
        {
            return;
        }

        switch (evento)
        {
            case BreakpointAtualizado atualizado:
                RegistrarBreakpoint(atualizado);
                break;
            case ExecucaoParada parada:
                Parada = new ParadaAtual(parada, Resolver(parada.Local));
                MudarEstado(EstadoDaSessao.Pausada);
                Parou?.Invoke(this, Parada);
                break;
            case SessaoEncerrada encerrada when !encerrandoPeloUsuario:
                _ = DescartarAsync();
                Aviso?.Invoke(this, $"Depuração encerrada. {encerrada.Motivo}");
                break;
        }
    }

    private void RegistrarBreakpoint(BreakpointAtualizado atualizado)
    {
        if (Repositorio is not { } repositorio || !pontosDeParada.Contem(repositorio.Id, atualizado.Arquivo, atualizado.Linha))
        {
            return;
        }

        var chave = Chave(atualizado.Arquivo, atualizado.Linha);
        estados[chave] = atualizado;
        if (!sincronizandoBreakpoints && !emEnvio.Contains(chave))
        {
            Aviso?.Invoke(this, $"Breakpoint da linha {atualizado.Linha} de {Path.GetFileName(atualizado.Arquivo)} {DescreverEstado(chave)}.");
        }
    }

    private string DescreverEstado((string Arquivo, int Linha) chave)
    {
        if (!estados.TryGetValue(chave, out var atualizado))
        {
            return "aguardando a resposta da aplicação";
        }

        return atualizado.Estado switch
        {
            EstadoDoBreakpoint.Ativo => $"ativo no método {atualizado.Detalhe}",
            EstadoDoBreakpoint.Pendente => "pendente até a classe ser carregada",
            _ => $"indisponível: {atualizado.Detalhe}",
        };
    }

    private string ResumoDosBreakpoints()
    {
        var total = estados.Count;
        if (total == 0)
        {
            return "Nenhum breakpoint marcado.";
        }

        var ativos = estados.Values.Count(estado => estado.Estado == EstadoDoBreakpoint.Ativo);
        var pendentes = estados.Values.Count(estado => estado.Estado == EstadoDoBreakpoint.Pendente);
        var indisponiveis = total - ativos - pendentes;
        return $"{total} breakpoint(s): {ativos} ativo(s), {pendentes} pendente(s), {indisponiveis} indisponível(is).";
    }

    private async Task<string> AvisoDeModulosAsync(Repositorio repositorio, string caminho)
    {
        if (LocalizacaoDoFonte.CaminhoDoPacote(caminho) is not { } pacote)
        {
            return string.Empty;
        }

        IReadOnlyList<string> lista;
        try
        {
            lista = EstaConectadoA(repositorio) ? arquivosDoRepositorio : await arquivos.ListarAsync(repositorio);
        }
        catch (FalhaDeOperacaoException)
        {
            return string.Empty;
        }

        var outros = LocalizacaoDoFonte.ArquivosDoPacote(lista, pacote)
            .Where(outro => !outro.Equals(caminho, StringComparison.OrdinalIgnoreCase))
            .ToList();
        return outros.Count == 0
            ? string.Empty
            : $" Atenção: {pacote} também existe em {string.Join(", ", outros)}. A aplicação pode parar nesta linha por qualquer um desses arquivos.";
    }

    private bool EstaConectadoA(Repositorio repositorio) =>
        depurador is not null && !sincronizandoBreakpoints && Repositorio?.Id == repositorio.Id && Estado is EstadoDaSessao.EmExecucao or EstadoDaSessao.Pausada;

    private async Task DescartarAsync()
    {
        var anterior = depurador;
        depurador = null;
        Parada = null;
        estados.Clear();
        Repositorio = null;
        arquivosDoRepositorio = [];
        MudarEstado(EstadoDaSessao.Desconectada);
        if (anterior is not null)
        {
            anterior.EventoRecebido -= AoReceberEvento;
            var descarte = anterior.DisposeAsync().AsTask();
            descarteEmAndamento = Task.WhenAll(descarteEmAndamento, descarte).ContinueWith(static _ => { }, TaskScheduler.Default);
            await descarte;
        }
    }

    private void MudarEstado(EstadoDaSessao novo)
    {
        Estado = novo;
        EstadoMudou?.Invoke(this, EventArgs.Empty);
    }

    private static (string Arquivo, int Linha) Chave(string arquivo, int linha) => (arquivo.Replace('\\', '/').ToLowerInvariant(), linha);
}
