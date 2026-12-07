using AuxiliarDesenvolvimento.Aplicacao.Codigo;
using AuxiliarDesenvolvimento.Aplicacao.Depuracao;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.Aplicacao.Tests.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Depuracao;

public sealed class LocalizacaoDoFonteTests
{
    private static readonly string[] Arquivos =
    [
        "pom.xml",
        "api/src/main/java/br/exemplo/Servico.java",
        "api/src/test/java/br/exemplo/ServicoTest.java",
        "comum/src/main/java/br/exemplo/Util.java",
        "batch/src/main/java/br/exemplo/Util.java",
        "docs/br/exemplo/Servico.java",
    ];

    [Theory]
    [InlineData("api/src/main/java/br/exemplo/Servico.java", "br/exemplo/Servico.java")]
    [InlineData("src/test/java/br/A.java", "br/A.java")]
    [InlineData("api\\src\\main\\java\\br\\B.java", "br/B.java")]
    [InlineData("docs/br/exemplo/Servico.java", null)]
    [InlineData("api/src/main/resources/app.properties", null)]
    [InlineData("api/xsrc/main/java/br/C.java", null)]
    public void ExtraiOCaminhoDoPacoteDasRaizesJava(string caminho, string? esperado)
    {
        Assert.Equal(esperado, LocalizacaoDoFonte.CaminhoDoPacote(caminho));
    }

    [Fact]
    public void ResolveOArquivoEmQualquerModuloEEmTestes()
    {
        var principal = LocalizacaoDoFonte.Resolver(Arquivos, "br/exemplo/Servico.java");
        var teste = LocalizacaoDoFonte.Resolver(Arquivos, "br/exemplo/ServicoTest.java");

        Assert.Equal(SituacaoDoLocal.Encontrado, principal.Situacao);
        Assert.Equal("api/src/main/java/br/exemplo/Servico.java", principal.Arquivo);
        Assert.Equal("api/src/test/java/br/exemplo/ServicoTest.java", teste.Arquivo);
    }

    [Fact]
    public void InformaArquivoAusenteEAmbiguo()
    {
        var ausente = LocalizacaoDoFonte.Resolver(Arquivos, "br/exemplo/Outro.java");
        var ambiguo = LocalizacaoDoFonte.Resolver(Arquivos, "br/exemplo/Util.java");

        Assert.Equal(SituacaoDoLocal.Ausente, ausente.Situacao);
        Assert.Equal(SituacaoDoLocal.Ambiguo, ambiguo.Situacao);
        Assert.Null(ambiguo.Arquivo);
        Assert.Equal(["batch/src/main/java/br/exemplo/Util.java", "comum/src/main/java/br/exemplo/Util.java"], ambiguo.Candidatos);
    }
}

public sealed class RegrasDeBreakpointTests
{
    private const string Arquivo = "src/main/java/br/A.java";

    [Theory]
    [InlineData("", "em branco")]
    [InlineData("   \t", "em branco")]
    [InlineData("  // comentario", "comentário")]
    [InlineData("/* bloco", "comentário")]
    [InlineData("   * continuação", "comentário")]
    [InlineData("package br;", "pacote")]
    [InlineData("import java.util.List;", "import")]
    public void RecusaLinhasSemCodigoExecutavel(string linha, string trecho)
    {
        Assert.Contains(trecho, RegrasDeBreakpoint.MotivoDeRecusa(Arquivo, linha));
    }

    [Theory]
    [InlineData("        int dobro = premio * 2;")]
    [InlineData("    void executar() {")]
    [InlineData("        return importado;")]
    public void AceitaLinhasDeCodigo(string linha)
    {
        Assert.Null(RegrasDeBreakpoint.MotivoDeRecusa(Arquivo, linha));
    }

    [Fact]
    public void RecusaArquivosForaDasRaizesJava()
    {
        Assert.Contains("src/main/java", RegrasDeBreakpoint.MotivoDeRecusa("README.md", "texto"));
    }

    [Fact]
    public void LeOTextoDeUmaLinhaSemAQuebra()
    {
        var texto = new TextoDeCodigo("package br;\r\n\r\nclass A {}");

        Assert.Equal("package br;", texto.TextoDaLinha(1));
        Assert.Equal(string.Empty, texto.TextoDaLinha(2));
        Assert.Equal("class A {}", texto.TextoDaLinha(3));
    }
}

public sealed class SessaoDeDepuracaoTests : IDisposable
{
    private const string Servico = "api/src/main/java/br/exemplo/Servico.java";
    private const string Util = "comum/src/main/java/br/exemplo/Util.java";
    private const string UtilDoBatch = "batch/src/main/java/br/exemplo/Util.java";
    private readonly string raiz = Path.Combine(Path.GetTempPath(), "auxiliar-depuracao-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly GitSimulado git = new();
    private readonly PontosDeParada pontos = new();
    private readonly FabricaSimulada fabrica = new();
    private readonly Repositorio repositorio;
    private readonly SessaoDeDepuracao sessao;
    private readonly List<string> avisos = [];

    public SessaoDeDepuracaoTests()
    {
        Directory.CreateDirectory(raiz);
        git.Adicionar(raiz, raiz, null, 40, Servico, Util, UtilDoBatch);
        repositorio = new Repositorio(Guid.NewGuid(), "servico", raiz, null, ConfiguracaoDeDebug.Padrao);
        sessao = new SessaoDeDepuracao(fabrica, pontos, new ArquivosDeCodigo(git, new LeitorVazio()));
        sessao.Aviso += (_, aviso) => avisos.Add(aviso);
    }

    public void Dispose() => Directory.Delete(raiz, recursive: true);

    [Fact]
    public async Task MarcaBreakpointAntesDeConectarEEnviaAoConectar()
    {
        var marcado = await sessao.AlternarBreakpointAsync(repositorio, Servico, 8, "int x = 1;");
        fabrica.Depurador.Estados[(Servico, 8)] = EstadoDoBreakpoint.Pendente;

        var conectado = await sessao.ConectarAsync(repositorio, 5005);

        Assert.Contains("será enviado à aplicação ao conectar", marcado.Mensagem);
        Assert.True(conectado.Sucesso);
        Assert.Contains("1 breakpoint(s): 0 ativo(s), 1 pendente(s)", conectado.Mensagem);
        Assert.Equal([$"definir {Servico}:8", "liberarInicio"], fabrica.Depurador.Comandos.Skip(1));
        Assert.Equal(5005, fabrica.Depurador.Porta);
        Assert.Equal(EstadoDaSessao.EmExecucao, sessao.Estado);
        Assert.Empty(avisos);
        Assert.Equal("com breakpoint pendente até a classe ser carregada", sessao.DescreverBreakpoint(repositorio.Id, Servico, 8));
    }

    [Fact]
    public async Task MarcaERemoveDuranteASessaoInformandoOEstado()
    {
        await sessao.ConectarAsync(repositorio, 5005);

        var marcado = await sessao.AlternarBreakpointAsync(repositorio, Servico, 8, "int x = 1;");
        var removido = await sessao.AlternarBreakpointAsync(repositorio, Servico, 8, "int x = 1;");

        Assert.Equal("Breakpoint marcado na linha 8, ativo no método executar.", marcado.Mensagem);
        Assert.Equal("Breakpoint removido da linha 8.", removido.Mensagem);
        Assert.Equal(["liberarInicio", $"definir {Servico}:8", $"remover {Servico}:8"], fabrica.Depurador.Comandos.Skip(1));
        Assert.Equal("sem breakpoint", sessao.DescreverBreakpoint(repositorio.Id, Servico, 8));
        Assert.Empty(avisos);
    }

    [Fact]
    public async Task RecusaLinhaSemCodigoMasPermiteRemoverBreakpointExistente()
    {
        pontos.Alternar(repositorio.Id, Servico, 1);

        var recusado = await sessao.AlternarBreakpointAsync(repositorio, Servico, 2, "import java.util.List;");
        var removido = await sessao.AlternarBreakpointAsync(repositorio, Servico, 1, "package br.exemplo;");

        Assert.False(recusado.Sucesso);
        Assert.Equal("Não é possível marcar breakpoint na linha 2: a linha é um import.", recusado.Mensagem);
        Assert.True(removido.Sucesso);
        Assert.False(pontos.Contem(repositorio.Id, Servico, 1));
    }

    [Fact]
    public async Task AvisaQuandoOPacoteExisteEmOutroModulo()
    {
        var marcado = await sessao.AlternarBreakpointAsync(repositorio, Util, 5, "registrar();");

        Assert.Contains($"br/exemplo/Util.java também existe em {UtilDoBatch}", marcado.Mensagem);
    }

    [Fact]
    public async Task ParadaResolveOArquivoEContinuarRetiraAPausa()
    {
        await sessao.ConectarAsync(repositorio, 5005);
        ParadaAtual? anunciada = null;
        sessao.Parou += (_, parada) => anunciada = parada;

        fabrica.Depurador.Emitir(new ExecucaoParada("breakpoint", "main", null, new LocalDeExecucao("br.exemplo.Servico", "executar", "br/exemplo/Servico.java", 8)));

        Assert.Equal(EstadoDaSessao.Pausada, sessao.Estado);
        Assert.Equal(Servico, anunciada!.Local.Arquivo);
        Assert.Equal("Parado no breakpoint em Servico.java, linha 8, método executar, thread main.", SessaoDeDepuracao.DescreverParada(anunciada));

        var continuado = await sessao.ContinuarAsync();

        Assert.True(continuado.Sucesso);
        Assert.Equal(EstadoDaSessao.EmExecucao, sessao.Estado);
        Assert.Null(sessao.Parada);
        Assert.Equal("continuar", fabrica.Depurador.Comandos[^1]);
    }

    [Fact]
    public async Task DescreveParadaAmbiguaComPassoInterrompido()
    {
        await sessao.ConectarAsync(repositorio, 5005);
        fabrica.Depurador.Emitir(new ExecucaoParada("breakpoint", "http-1", "main", new LocalDeExecucao("br.exemplo.Util", "registrar", "br/exemplo/Util.java", 5)));

        var descricao = SessaoDeDepuracao.DescreverParada(sessao.Parada!);

        Assert.Contains("O passo da thread main foi interrompido.", descricao);
        Assert.Contains($"O arquivo existe em 2 módulos: {UtilDoBatch}, {Util}.", descricao);
    }

    [Fact]
    public async Task RemocaoDuranteASincronizacaoInicialPrevaleceNoAuxiliar()
    {
        await sessao.AlternarBreakpointAsync(repositorio, Servico, 8, "int x = 1;");
        await sessao.AlternarBreakpointAsync(repositorio, Servico, 9, "int y = 2;");
        fabrica.Depurador.AoDefinir = ponto =>
        {
            if (ponto == $"{Servico}:8")
            {
                _ = sessao.AlternarBreakpointAsync(repositorio, Servico, 9, "int y = 2;");
            }
        };

        var conectado = await sessao.ConectarAsync(repositorio, 5005);

        Assert.True(conectado.Sucesso);
        Assert.DoesNotContain($"definir {Servico}:9", fabrica.Depurador.Comandos);
        Assert.Contains("1 breakpoint(s)", conectado.Mensagem);
        Assert.Equal(EstadoDaSessao.EmExecucao, sessao.Estado);
    }

    [Fact]
    public async Task FalhaAoRetomarMantemAPausa()
    {
        var parou = 0;
        sessao.Parou += (_, _) => parou++;
        await sessao.ConectarAsync(repositorio, 5005);
        fabrica.Depurador.Emitir(new ExecucaoParada("breakpoint", "main", null, new LocalDeExecucao("br.exemplo.Servico", "executar", "br/exemplo/Servico.java", 8)));
        fabrica.Depurador.FalhaAoRetomar = "Comando recusado.";

        var resultado = await sessao.ContinuarAsync();

        Assert.False(resultado.Sucesso);
        Assert.Equal("Comando recusado. A aplicação continua pausada.", resultado.Mensagem);
        Assert.Equal(EstadoDaSessao.Pausada, sessao.Estado);
        Assert.Equal(8, sessao.Parada!.Evento.Local.Linha);
        Assert.Equal(2, parou);
    }

    [Fact]
    public async Task PerdaDoAuxiliarAoRetomarEncerraASessao()
    {
        var parou = 0;
        sessao.Parou += (_, _) => parou++;
        await sessao.ConectarAsync(repositorio, 5005);
        fabrica.Depurador.Emitir(new ExecucaoParada("breakpoint", "main", null, new LocalDeExecucao("br.exemplo.Servico", "executar", "br/exemplo/Servico.java", 8)));
        fabrica.Depurador.FalhaAoRetomar = "O auxiliar de depuração não respondeu ao comando continuar e foi encerrado.";
        fabrica.Depurador.AoRetomar = () => fabrica.Depurador.Ativo = false;

        var resultado = await sessao.ContinuarAsync();
        fabrica.Depurador.Emitir(new SessaoEncerrada("O auxiliar de depuração foi encerrado."));

        Assert.False(resultado.Sucesso);
        Assert.EndsWith("Depuração encerrada.", resultado.Mensagem);
        Assert.Equal(EstadoDaSessao.Desconectada, sessao.Estado);
        Assert.True(fabrica.Depurador.Descartado);
        Assert.Equal(1, parou);
        Assert.Empty(avisos);
    }

    [Fact]
    public async Task NaoConectaDepoisDoFechamentoDoAplicativo()
    {
        await sessao.EncerrarAsync();

        var conectado = await sessao.ConectarAsync(repositorio, 5005);

        Assert.False(conectado.Sucesso);
        Assert.Equal("O aplicativo está fechando. A depuração não será iniciada.", conectado.Mensagem);
        Assert.Empty(fabrica.Depurador.Comandos);
        Assert.Equal(EstadoDaSessao.Desconectada, sessao.Estado);
    }

    [Fact]
    public async Task FechamentoDuranteAConexaoNaoEnviaBreakpoints()
    {
        await sessao.AlternarBreakpointAsync(repositorio, Servico, 8, "int x = 1;");
        fabrica.Depurador.AoConectar = () => _ = sessao.EncerrarAsync();

        var conectado = await sessao.ConectarAsync(repositorio, 5005);

        Assert.False(conectado.Sucesso);
        Assert.Equal("O aplicativo está fechando. A depuração não será iniciada.", conectado.Mensagem);
        Assert.Equal(["conectar"], fabrica.Depurador.Comandos);
        Assert.True(fabrica.Depurador.Descartado);
        Assert.Equal(EstadoDaSessao.Desconectada, sessao.Estado);
    }

    [Fact]
    public async Task EncerramentoLogoAposConectarNaoAnunciaSucesso()
    {
        fabrica.Depurador.AoConectar = () => fabrica.Depurador.Emitir(new SessaoEncerrada("A aplicação encerrou a conexão de depuração."));

        var conectado = await sessao.ConectarAsync(repositorio, 5005);

        Assert.False(conectado.Sucesso);
        Assert.Equal("A aplicação encerrou a conexão de depuração logo após conectar.", conectado.Mensagem);
        Assert.Equal(EstadoDaSessao.Desconectada, sessao.Estado);
        Assert.True(fabrica.Depurador.Descartado);
    }

    [Fact]
    public async Task EncerrarDescartaOAuxiliarSemAviso()
    {
        await sessao.ConectarAsync(repositorio, 5005);

        await sessao.EncerrarAsync();

        Assert.True(fabrica.Depurador.Descartado);
        Assert.Equal(EstadoDaSessao.Desconectada, sessao.Estado);
        Assert.Empty(avisos);
    }

    [Fact]
    public async Task DescrevePausaEmCodigoDaPlataformaSemNumeroDeLinha()
    {
        await sessao.ConectarAsync(repositorio, 5005);
        fabrica.Depurador.Emitir(new ExecucaoParada("pausa", "main", null, new LocalDeExecucao("java.lang.Thread", "sleep0", "java/lang/Thread.java", -1)));

        Assert.Equal(
            "Parado pela pausa em Thread.java, sem número de linha, método sleep0, thread main. O código é da plataforma Java. A pilha de chamadas leva aos quadros do repositório.",
            SessaoDeDepuracao.DescreverParada(sessao.Parada!));
    }

    [Fact]
    public async Task NovaParadaDuranteOComandoDeRetomadaPermanece()
    {
        await sessao.ConectarAsync(repositorio, 5005);
        fabrica.Depurador.Emitir(new ExecucaoParada("breakpoint", "main", null, new LocalDeExecucao("br.exemplo.Servico", "executar", "br/exemplo/Servico.java", 8)));
        fabrica.Depurador.AoRetomar = () => fabrica.Depurador.Emitir(new ExecucaoParada("passo", "main", null, new LocalDeExecucao("br.exemplo.Servico", "executar", "br/exemplo/Servico.java", 9)));

        await sessao.AvancarAsync(TipoDePasso.PassarPor);

        Assert.Equal(EstadoDaSessao.Pausada, sessao.Estado);
        Assert.Equal(9, sessao.Parada!.Evento.Local.Linha);
    }

    [Fact]
    public async Task RecusaPassoSemPausaEPausaSemConexao()
    {
        var pausa = await sessao.PausarAsync();
        await sessao.ConectarAsync(repositorio, 5005);
        var passo = await sessao.AvancarAsync(TipoDePasso.PassarPor);

        Assert.Equal("Conecte a uma aplicação antes de pausar.", pausa.Mensagem);
        Assert.Equal("A aplicação não está pausada.", passo.Mensagem);
    }

    [Fact]
    public async Task AnunciaBreakpointQueMudaDeEstadoDepois()
    {
        await sessao.AlternarBreakpointAsync(repositorio, Servico, 8, "int x = 1;");
        fabrica.Depurador.Estados[(Servico, 8)] = EstadoDoBreakpoint.Pendente;
        await sessao.ConectarAsync(repositorio, 5005);

        fabrica.Depurador.Emitir(new BreakpointAtualizado(Servico, 8, EstadoDoBreakpoint.Ativo, "br.exemplo.Servico", "executar"));

        Assert.Equal(["Breakpoint da linha 8 de Servico.java ativo no método executar."], avisos);
    }

    [Fact]
    public async Task EncerramentoPelaAplicacaoDescartaASessao()
    {
        await sessao.ConectarAsync(repositorio, 5005);

        fabrica.Depurador.Emitir(new SessaoEncerrada("A aplicação foi encerrada."));

        Assert.Equal(EstadoDaSessao.Desconectada, sessao.Estado);
        Assert.True(fabrica.Depurador.Descartado);
        Assert.Equal(["Depuração encerrada. A aplicação foi encerrada."], avisos);
    }

    [Fact]
    public async Task FalhaAoConectarVoltaADesconectada()
    {
        fabrica.Depurador.FalhaAoConectar = "Não foi possível conectar a 127.0.0.1:5005.";

        var conectado = await sessao.ConectarAsync(repositorio, 5005);

        Assert.False(conectado.Sucesso);
        Assert.Equal(EstadoDaSessao.Desconectada, sessao.Estado);
        Assert.True(fabrica.Depurador.Descartado);
    }

    [Fact]
    public async Task DesconectarPeloUsuarioNaoGeraAvisoDuplicado()
    {
        await sessao.ConectarAsync(repositorio, 5005);

        var desconectado = await sessao.DesconectarAsync();

        Assert.Equal("Depuração encerrada. A aplicação continua em execução.", desconectado.Mensagem);
        Assert.Equal(EstadoDaSessao.Desconectada, sessao.Estado);
        Assert.Empty(avisos);
    }

    [Fact]
    public async Task FecharORepositorioDuranteAConexaoInterrompeEPermiteConectarDeNovo()
    {
        fabrica.Depurador.SegurarConexao = true;
        var conexao = sessao.ConectarAsync(repositorio, 5005);

        await sessao.FecharRepositorioAsync();
        var interrompida = await conexao;
        fabrica.Depurador.SegurarConexao = false;
        var nova = await sessao.ConectarAsync(repositorio, 5005);

        Assert.False(interrompida.Sucesso);
        Assert.Contains("repositório foi fechado", interrompida.Mensagem);
        Assert.True(fabrica.Depurador.Descartado);
        Assert.True(nova.Sucesso);
        Assert.Equal(EstadoDaSessao.EmExecucao, sessao.Estado);
    }

    [Fact]
    public async Task FecharORepositorioDesconectaSemAvisoEPermiteAbrirOutro()
    {
        await sessao.ConectarAsync(repositorio, 5005);

        await sessao.FecharRepositorioAsync();
        var outro = repositorio with { Id = Guid.NewGuid() };
        var conectado = await sessao.ConectarAsync(outro, 5006);

        Assert.Contains("desconectar", fabrica.Depurador.Comandos);
        Assert.Empty(avisos);
        Assert.True(conectado.Sucesso);
        Assert.Same(outro, sessao.Repositorio);
    }

    [Fact]
    public async Task FalhaNoDescarteNaoImpedeFecharDeNovo()
    {
        fabrica.Depurador.FalhaAoConectar = "Porta recusada.";
        fabrica.Depurador.FalhaAoDescartar = new InvalidOperationException("Processo preso.");
        await Assert.ThrowsAsync<InvalidOperationException>(() => sessao.ConectarAsync(repositorio, 5005));
        fabrica.Depurador.FalhaAoDescartar = null;

        await sessao.FecharRepositorioAsync();
        await sessao.FecharRepositorioAsync();

        Assert.Equal(EstadoDaSessao.Desconectada, sessao.Estado);
    }

    private sealed class LeitorVazio : ILeitorDeCodigo
    {
        public Task<string> LerAsync(string caminho, CancellationToken cancelamento = default) => Task.FromResult(string.Empty);
    }

    private sealed class FabricaSimulada : IFabricaDeDepurador
    {
        public DepuradorSimulado Depurador { get; } = new();

        public IJavaDebugger Criar() => Depurador;
    }

    private sealed class DepuradorSimulado : IJavaDebugger
    {
        public event EventHandler<EventoDeDepuracao>? EventoRecebido;

        public bool Ativo { get; set; } = true;

        public List<string> Comandos { get; } = [];

        public Dictionary<(string, int), EstadoDoBreakpoint> Estados { get; } = [];

        public string? FalhaAoConectar { get; set; }

        public int? Porta { get; private set; }

        public bool Descartado { get; private set; }

        public void Emitir(EventoDeDepuracao evento) => EventoRecebido?.Invoke(this, evento);

        public bool SegurarConexao { get; set; }

        public Task<string> ConectarAsync(int porta, CancellationToken cancelamento = default)
        {
            Comandos.Add("conectar");
            Porta = porta;
            AoConectar?.Invoke();
            if (SegurarConexao)
            {
                conexaoSegura = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                return conexaoSegura.Task;
            }

            return FalhaAoConectar is { } falha
                ? Task.FromException<string>(new FalhaDeOperacaoException(falha))
                : Task.FromResult("OpenJDK 21");
        }

        public Task DefinirBreakpointAsync(string arquivo, int linha, CancellationToken cancelamento = default)
        {
            Comandos.Add($"definir {arquivo}:{linha}");
            AoDefinir?.Invoke($"{arquivo}:{linha}");
            var estado = Estados.GetValueOrDefault((arquivo, linha), EstadoDoBreakpoint.Ativo);
            Emitir(new BreakpointAtualizado(arquivo, linha, estado, "br.exemplo.Servico", estado == EstadoDoBreakpoint.Ativo ? "executar" : "a classe ainda não foi carregada"));
            return Task.CompletedTask;
        }

        public Task RemoverBreakpointAsync(string arquivo, int linha, CancellationToken cancelamento = default)
        {
            Comandos.Add($"remover {arquivo}:{linha}");
            return Task.CompletedTask;
        }

        public Task LiberarInicioAsync(CancellationToken cancelamento = default)
        {
            Comandos.Add("liberarInicio");
            return Task.CompletedTask;
        }

        public Task ContinuarAsync(CancellationToken cancelamento = default) => Registrar("continuar");

        public Task PausarAsync(CancellationToken cancelamento = default) => Registrar("pausar");

        public Task AvancarAsync(TipoDePasso passo, CancellationToken cancelamento = default) => Registrar(passo.ToString());

        public Task<IReadOnlyList<QuadroDaPilha>> ObterPilhaAsync(CancellationToken cancelamento = default) =>
            Task.FromResult<IReadOnlyList<QuadroDaPilha>>([]);

        public Task<VariaveisDoQuadro> ObterVariaveisAsync(int quadro, CancellationToken cancelamento = default) =>
            Task.FromResult(new VariaveisDoQuadro([], false));

        public Task<IReadOnlyList<VariavelInspecionada>> ExpandirAsync(long objetoId, CancellationToken cancelamento = default) =>
            Task.FromResult<IReadOnlyList<VariavelInspecionada>>([]);

        public Task DesconectarAsync(CancellationToken cancelamento = default)
        {
            Comandos.Add("desconectar");
            Emitir(new SessaoEncerrada("Depuração encerrada. A aplicação continua em execução."));
            return Task.CompletedTask;
        }

        private TaskCompletionSource<string>? conexaoSegura;

        public Exception? FalhaAoDescartar { get; set; }

        public ValueTask DisposeAsync()
        {
            Descartado = true;
            conexaoSegura?.TrySetException(new FalhaDeOperacaoException("O depurador foi encerrado."));
            return FalhaAoDescartar is null ? ValueTask.CompletedTask : ValueTask.FromException(FalhaAoDescartar);
        }

        public Action? AoRetomar { get; set; }

        public Action<string>? AoDefinir { get; set; }

        public Action? AoConectar { get; set; }

        public string? FalhaAoRetomar { get; set; }

        private Task Registrar(string comando)
        {
            Comandos.Add(comando);
            AoRetomar?.Invoke();
            return FalhaAoRetomar is { } falha
                ? Task.FromException(new FalhaDeOperacaoException(falha))
                : Task.CompletedTask;
        }
    }
}
