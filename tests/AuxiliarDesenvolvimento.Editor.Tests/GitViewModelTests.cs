using System.Diagnostics;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Aplicacoes;
using AuxiliarDesenvolvimento.Aplicacao.Builds;
using AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;
using AuxiliarDesenvolvimento.Aplicacao.Execucoes;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.App.Servicos;
using AuxiliarDesenvolvimento.App.ViewModels;
using AuxiliarDesenvolvimento.App.Views;

namespace AuxiliarDesenvolvimento.Editor.Tests;

public sealed class GitViewModelTests
{
    private static readonly AlteracaoNoGit AppModificado = new("src/App.java", TipoDeAlteracao.Modificado, AreaDaAlteracao.NaoPreparada);
    private static readonly AlteracaoNoGit LeiaMeNovo = new("LEIA-ME.md", TipoDeAlteracao.NaoRastreado, AreaDaAlteracao.NaoPreparada);
    private static readonly AlteracaoNoGit AppPreparado = AppModificado with { Area = AreaDaAlteracao.Preparada };

    private readonly Repositorio primeiro = new(Guid.NewGuid(), "primeiro", @"C:\repos\primeiro", null, ConfiguracaoDeDebug.Padrao);
    private readonly Repositorio segundo = new(Guid.NewGuid(), "segundo", @"C:\repos\segundo", null, ConfiguracaoDeDebug.Padrao);
    private readonly ControleDeVersaoSimulado git = new();
    private readonly DialogosSimulados dialogos = new();
    private readonly Notificador notificador = new(new AnunciadorSimulado());
    private readonly GitViewModel viewModel;

    public GitViewModelTests()
    {
        var cadastro = new CadastroDeRepositorios(new StoreEmMemoria([primeiro, segundo]), new InformacoesSimuladas(), new PublicacaoDoContextPath(@"C:\onedrive"));
        cadastro.CarregarAsync().GetAwaiter().GetResult();
        viewModel = new GitViewModel(git, cadastro, dialogos, notificador);
    }

    [Fact]
    public async Task PacoteMostraCadaRepositorioComAsPropriasAlteracoesEMensagem()
    {
        var idDoPacote = Guid.NewGuid();
        var api = primeiro with { IdDoPacote = idDoPacote };
        var web = segundo with { IdDoPacote = idDoPacote };
        var pacote = new Repositorio(idDoPacote, "repos", @"C:\repos", null, ConfiguracaoDeDebug.Padrao, Membros: [api.Id, web.Id], IdDoAtivo: web.Id);
        var cadastro = new CadastroDeRepositorios(new StoreEmMemoria([pacote, api, web]), new InformacoesSimuladas(), new PublicacaoDoContextPath(@"C:\onedrive"));
        await cadastro.CarregarAsync();
        var pacoteViewModel = new GitViewModel(git, cadastro, dialogos, notificador);
        git.SituacoesPorRaiz[api.CaminhoLocal] = Situacao([], [AppModificado]);
        git.SituacoesPorRaiz[web.CaminhoLocal] = Situacao([], [LeiaMeNovo]);
        string? arquivoAberto = null;
        pacoteViewModel.AberturaDeArquivoSolicitada += (_, caminho) => arquivoAberto = caminho;

        pacoteViewModel.Exibir(new AmbienteDoRepositorio(idDoPacote));
        await pacoteViewModel.AtualizarAsync(anunciar: true);

        Assert.True(pacoteViewModel.EhPacote);
        Assert.Equal(["primeiro", "segundo"], pacoteViewModel.Repositorios.Select(item => item.Nome));
        Assert.Equal("segundo", pacoteViewModel.RepositorioSelecionado?.Nome);
        Assert.Equal("LEIA-ME.md", Assert.Single(pacoteViewModel.NaoPreparadas).Alteracao.Caminho);
        Assert.StartsWith("1 alteração", pacoteViewModel.Repositorios[0].Resumo);
        pacoteViewModel.MensagemDoCommit = "docs: leia-me";

        pacoteViewModel.RepositorioSelecionado = pacoteViewModel.Repositorios[0];
        await pacoteViewModel.AtualizarAsync(anunciar: false);

        Assert.Equal("src/App.java", Assert.Single(pacoteViewModel.NaoPreparadas).Alteracao.Caminho);
        Assert.Equal(string.Empty, pacoteViewModel.MensagemDoCommit);
        pacoteViewModel.AbrirArquivoCommand.Execute(pacoteViewModel.NaoPreparadas[0]);
        Assert.Equal("primeiro/src/App.java", arquivoAberto);

        pacoteViewModel.RepositorioSelecionado = pacoteViewModel.Repositorios[1];

        Assert.Equal("docs: leia-me", pacoteViewModel.MensagemDoCommit);
    }

    [Fact]
    public async Task AtualizarPreencheListasESituacaoEAnunciaResumo()
    {
        git.Situacao = Situacao([AppPreparado], [LeiaMeNovo]);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));

        await viewModel.AtualizarAsync(anunciar: true);

        Assert.Equal("LEIA-ME.md", Assert.Single(viewModel.NaoPreparadas).Nome);
        Assert.Equal("src/App.java", Assert.Single(viewModel.Preparadas).Alteracao.Caminho);
        Assert.Equal("Preparadas, 1 arquivo", viewModel.NomeDasPreparadas);
        Assert.Equal("Branch main, sincronizada com origin/main.", viewModel.SituacaoDaBranch);
        Assert.Equal("1 alteração e 1 preparada para o commit. Branch main, sincronizada com origin/main.", notificador.UltimoStatus);
    }

    [Fact]
    public async Task PrepararMantemSelecaoNaMesmaPosicaoDaLista()
    {
        var outro = AppModificado with { Caminho = "src/Outro.java" };
        git.Situacao = Situacao([], [LeiaMeNovo, AppModificado, outro]);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        viewModel.NaoPreparadaSelecionada = viewModel.NaoPreparadas[1];
        git.Situacao = Situacao([AppPreparado], [LeiaMeNovo, outro]);

        await viewModel.AlternarPreparacaoCommand.ExecuteAsync(viewModel.NaoPreparadas[1]);

        Assert.Equal([("preparar", "src/App.java")], git.Chamadas);
        Assert.Equal("src/Outro.java", viewModel.NaoPreparadaSelecionada?.Alteracao.Caminho);
        Assert.Equal("App.java preparado para o commit.", notificador.UltimoStatus);
    }

    [Fact]
    public async Task CommitSemMensagemNaoChamaOGitEPedeFocoNaMensagem()
    {
        git.Situacao = Situacao([AppPreparado], []);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        var focoPedido = false;
        viewModel.FocoNaMensagemSolicitado += (_, _) => focoPedido = true;
        viewModel.MensagemDoCommit = "  \r\n ";

        await viewModel.FazerCommitCommand.ExecuteAsync(null);

        Assert.True(focoPedido);
        Assert.Empty(git.Chamadas);
        Assert.Equal("Escreva a mensagem do commit antes de fazer o commit.", notificador.UltimoStatus);
    }

    [Fact]
    public async Task CommitSemPreparadasConfirmaPreparaTodasELimpaAMensagem()
    {
        git.Situacao = Situacao([], [AppModificado, LeiaMeNovo]);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        viewModel.MensagemDoCommit = "feat: resumo  \r\n\r\ndetalhe";
        dialogos.Respostas.Enqueue(true);
        git.Situacao = Situacao([], []);

        await viewModel.FazerCommitCommand.ExecuteAsync(null);

        Assert.Contains("Preparar as 2 alterações", dialogos.Perguntas.Single());
        Assert.Equal([("preparar", "todas"), ("commit", "feat: resumo\n\ndetalhe")], git.Chamadas);
        Assert.Equal(string.Empty, viewModel.MensagemDoCommit);
        Assert.Equal("Commit feito: feat: resumo. Para enviar, use Enviar (push), Alt+U.", notificador.UltimoStatus);
    }

    [Fact]
    public async Task CommitRecusadoMantemAMensagemEAnunciaOMotivo()
    {
        git.Situacao = Situacao([AppPreparado], []);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        viewModel.MensagemDoCommit = "feat: algo";
        git.FalhaDoCommit = "Não foi possível fazer o commit. hook recusou.";

        await viewModel.FazerCommitCommand.ExecuteAsync(null);

        Assert.Equal("feat: algo", viewModel.MensagemDoCommit);
        Assert.Equal("Não foi possível fazer o commit. hook recusou.", notificador.UltimoStatus);
    }

    [Fact]
    public async Task AlterarUltimoCommitCarregaMensagemEDesmarcarDevolveCampoVazio()
    {
        git.Situacao = Situacao([], []);
        git.UltimaMensagem = "fix: primeira linha\n\ncorpo";
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);

        viewModel.AlterarUltimoCommit = true;
        await git.LeituraDaMensagem;

        Assert.Equal($"fix: primeira linha{Environment.NewLine}{Environment.NewLine}corpo", viewModel.MensagemDoCommit);
        viewModel.AlterarUltimoCommit = false;
        Assert.Equal(string.Empty, viewModel.MensagemDoCommit);
    }

    [Fact]
    public async Task AlterarCommitJaEnviadoPedeConfirmacaoECommitaComAmend()
    {
        git.Situacao = Situacao([], []);
        git.UltimaMensagem = "fix: antiga";
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        viewModel.AlterarUltimoCommit = true;
        await git.LeituraDaMensagem;
        viewModel.MensagemDoCommit = "fix: nova";
        dialogos.Respostas.Enqueue(true);

        await viewModel.FazerCommitCommand.ExecuteAsync(null);

        Assert.Contains("já está em origin/main", dialogos.Perguntas.Single());
        Assert.Equal([("alterar commit", "fix: nova")], git.Chamadas);
        Assert.False(viewModel.AlterarUltimoCommit);
        Assert.Equal("Último commit alterado: fix: nova. Para enviar, use Enviar (push), Alt+U.", notificador.UltimoStatus);
    }

    [Fact]
    public async Task RascunhoDaMensagemFicaGuardadoPorRepositorio()
    {
        git.Situacao = Situacao([], []);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        viewModel.MensagemDoCommit = "rascunho do primeiro";

        viewModel.Exibir(null);
        viewModel.Exibir(new AmbienteDoRepositorio(segundo.Id));
        Assert.Equal(string.Empty, viewModel.MensagemDoCommit);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));

        Assert.Equal("rascunho do primeiro", viewModel.MensagemDoCommit);
        await viewModel.CancelarEAguardarAsync();
    }

    [Fact]
    public async Task LeituraDeRepositorioAnteriorNaoSubstituiAsListasDoAtual()
    {
        var leituraLenta = new TaskCompletionSource<SituacaoDoGit>();
        git.LeituraPendente = leituraLenta.Task;
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));

        git.LeituraPendente = null;
        git.Situacao = Situacao([], [LeiaMeNovo]);
        viewModel.Exibir(new AmbienteDoRepositorio(segundo.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        leituraLenta.SetResult(Situacao([AppPreparado], [AppModificado]));
        await Task.Yield();

        Assert.Empty(viewModel.Preparadas);
        Assert.Equal("LEIA-ME.md", Assert.Single(viewModel.NaoPreparadas).Nome);
    }

    [Fact]
    public async Task CtrlZDesfazODescarteDoArquivo()
    {
        git.Situacao = Situacao([], [AppModificado]);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        dialogos.Respostas.Enqueue(true);
        await viewModel.DescartarCommand.ExecuteAsync(viewModel.NaoPreparadas[0]);
        Assert.EndsWith("Ctrl+Z desfaz.", notificador.UltimoStatus);

        await viewModel.DesfazerCommand.ExecuteAsync(null);

        Assert.Equal(("restaurar descarte", AppModificado.Caminho), git.Chamadas[^1]);
        Assert.Equal($"Descarte desfeito: {AppModificado.Nome} voltou como estava.", notificador.UltimoStatus);
        await viewModel.DesfazerCommand.ExecuteAsync(null);
        Assert.Equal("Não há descarte para desfazer neste repositório.", notificador.UltimoStatus);
    }

    [Fact]
    public async Task CtrlZRecusaQuandoOArquivoMudouDepoisDoDescarte()
    {
        git.Situacao = Situacao([], [AppModificado]);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        dialogos.Respostas.Enqueue(true);
        git.Impressoes.Enqueue("antes");
        git.Impressoes.Enqueue("antes");
        git.Impressoes.Enqueue("depois do descarte");
        git.Impressoes.Enqueue("editado de novo");
        await viewModel.DescartarCommand.ExecuteAsync(viewModel.NaoPreparadas[0]);

        await viewModel.DesfazerCommand.ExecuteAsync(null);

        Assert.DoesNotContain(git.Chamadas, chamada => chamada.Item1 == "restaurar descarte");
        Assert.Equal($"{AppModificado.Nome} mudou depois do descarte, e desfazer apagaria essa mudança. Nada foi alterado.", notificador.UltimoStatus);
    }

    [Fact]
    public async Task EnviarDePreparadasRespeitaADesativacaoDaVerificacao()
    {
        git.Situacao = Situacao([], []) with { Adiante = 1 };
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        viewModel.SemVerificacao = true;

        await viewModel.EnviarDePreparadasCommand.ExecuteAsync(null);

        Assert.Equal(("enviar", "main sem verificação"), git.Chamadas[^1]);
        Assert.False(viewModel.SemVerificacao);
    }

    [Fact]
    public async Task DescartarNaoRastreadoConfirmaEnvioParaALixeira()
    {
        git.Situacao = Situacao([], [LeiaMeNovo]);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        dialogos.Respostas.Enqueue(false);

        await viewModel.DescartarCommand.ExecuteAsync(viewModel.NaoPreparadas[0]);

        Assert.Contains("para a Lixeira", dialogos.Perguntas.Single());
        Assert.Empty(git.Chamadas);
        Assert.Equal("Descarte cancelado.", notificador.UltimoStatus);
    }

    [Fact]
    public async Task EnviarPublicaBranchSemRemotaEReceberExigeBranchRemota()
    {
        git.Situacao = Situacao([], []) with { Upstream = null, Adiante = 0 };
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);

        await viewModel.ReceberCommand.ExecuteAsync(null);
        Assert.Equal("A branch main não tem branch remota. Use Enviar para publicá-la.", notificador.UltimoStatus);

        await viewModel.EnviarCommand.ExecuteAsync(null);
        Assert.Equal([("enviar", "main publicar")], git.Chamadas);
        Assert.Equal("Branch main publicada em origin.", notificador.UltimoStatus);
    }

    [Fact]
    public async Task CommitNaoApagaTextoDigitadoEnquantoOGitTrabalhava()
    {
        git.Situacao = Situacao([AppPreparado], []);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        viewModel.MensagemDoCommit = "feat: primeiro";
        git.AoFazerCommit = () => viewModel.MensagemDoCommit = "feat: próximo";

        await viewModel.FazerCommitCommand.ExecuteAsync(null);

        Assert.Equal([("commit", "feat: primeiro")], git.Chamadas);
        Assert.Equal("feat: próximo", viewModel.MensagemDoCommit);
    }

    [Fact]
    public async Task AlterarCommitRecusaQuandoOUltimoCommitMudouDepoisDaConfirmacao()
    {
        git.Situacao = Situacao([], []) with { Adiante = 1 };
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        viewModel.MensagemDoCommit = "fix: nova";
        viewModel.AlterarUltimoCommit = true;
        git.Situacao = git.Situacao with { Commit = "fff0000" };

        await viewModel.FazerCommitCommand.ExecuteAsync(null);

        Assert.Empty(git.Chamadas);
        Assert.StartsWith("O último commit mudou desde a confirmação", notificador.UltimoStatus);
        Assert.Equal("fix: nova", viewModel.MensagemDoCommit);
    }

    [Fact]
    public async Task DescartarRecusaQuandoOArquivoMudouDeSituacao()
    {
        git.Situacao = Situacao([], [LeiaMeNovo]);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        dialogos.Respostas.Enqueue(true);
        git.Situacao = Situacao([LeiaMeNovo with { Tipo = TipoDeAlteracao.Adicionado, Area = AreaDaAlteracao.Preparada }], []);

        await viewModel.DescartarCommand.ExecuteAsync(viewModel.NaoPreparadas[0]);

        Assert.Empty(git.Chamadas);
        Assert.StartsWith("LEIA-ME.md mudou desde a confirmação", notificador.UltimoStatus);
    }

    [Fact]
    public async Task FechamentoFalhaQuandoOEnvioNaoPodeSerInterrompido()
    {
        git.Situacao = Situacao([], []) with { Adiante = 1 };
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        git.AoEnviar = async cancelamento =>
        {
            try
            {
                await Task.Delay(Timeout.Infinite, cancelamento);
            }
            catch (OperationCanceledException)
            {
                throw new FalhaDeOperacaoException("O processo do Git não terminou.");
            }
        };

        var envio = viewModel.EnviarCommand.ExecuteAsync(null);
        Assert.Equal("envio", viewModel.OperacaoCancelavelEmAndamento);

        var falha = await Assert.ThrowsAsync<FalhaDeOperacaoException>(viewModel.CancelarEAguardarAsync);
        await envio;

        Assert.Equal("O processo do Git não terminou.", falha.Message);
        Assert.Null(viewModel.OperacaoEmAndamento);
    }

    [Fact]
    public async Task AlterarCommitRecusaMensagemCarregadaDeOutroCommit()
    {
        git.Situacao = Situacao([], []) with { Adiante = 1 };
        git.UltimaMensagem = "fix: antiga";
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        viewModel.AlterarUltimoCommit = true;
        await git.LeituraDaMensagem;
        git.Situacao = git.Situacao with { Commit = "fff0000" };
        await viewModel.AtualizarAsync(anunciar: false);
        viewModel.MensagemDoCommit = "fix: antiga revisada";

        await viewModel.FazerCommitCommand.ExecuteAsync(null);

        Assert.Empty(git.Chamadas);
        Assert.StartsWith("A mensagem do campo veio de outro commit", notificador.UltimoStatus);
        Assert.Equal("fix: antiga revisada", viewModel.MensagemDoCommit);
    }

    [Fact]
    public async Task DescartarPermiteArquivoParcialmentePreparado()
    {
        git.Situacao = Situacao([AppPreparado], [AppModificado]);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        dialogos.Respostas.Enqueue(true);

        await viewModel.DescartarCommand.ExecuteAsync(viewModel.NaoPreparadas[0]);

        Assert.Equal([("descartar", "src/App.java")], git.Chamadas);
        Assert.Equal("Alterações de App.java descartadas. Ctrl+Z desfaz.", notificador.UltimoStatus);
    }

    [Fact]
    public async Task FechamentoContinuaFalhandoEnquantoOGitNaoTermina()
    {
        git.Situacao = Situacao([], []) with { Adiante = 1 };
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        var processoDoGit = EsteProcesso();
        git.AoEnviar = async cancelamento =>
        {
            try
            {
                await Task.Delay(Timeout.Infinite, cancelamento);
            }
            catch (OperationCanceledException)
            {
                throw new GitAindaEmExecucaoException("O processo do Git não terminou.", [processoDoGit]);
            }
        };

        var envio = viewModel.EnviarCommand.ExecuteAsync(null);
        await Assert.ThrowsAsync<GitAindaEmExecucaoException>(viewModel.CancelarEAguardarAsync);
        await envio;

        await Assert.ThrowsAsync<GitAindaEmExecucaoException>(viewModel.CancelarEAguardarAsync);
    }

    [Fact]
    public async Task RascunhoDeAmendGuardaOCommitDeOrigemAoReabrirORepositorio()
    {
        git.Situacao = Situacao([], []) with { Adiante = 1 };
        git.UltimaMensagem = "fix: antiga";
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        viewModel.AlterarUltimoCommit = true;
        await git.LeituraDaMensagem;
        viewModel.MensagemDoCommit = "fix: antiga revisada";
        viewModel.Exibir(null);
        git.Situacao = git.Situacao with { Commit = "fff0000" };
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        viewModel.AlterarUltimoCommit = true;

        await viewModel.FazerCommitCommand.ExecuteAsync(null);

        Assert.Empty(git.Chamadas);
        Assert.Equal("fix: antiga revisada", viewModel.MensagemDoCommit);
        Assert.StartsWith("A mensagem do campo veio de outro commit", notificador.UltimoStatus);
    }

    [Fact]
    public async Task FechamentoFalhaQuandoUmCommitDeixouOGitEmExecucao()
    {
        git.Situacao = Situacao([AppPreparado], []);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        viewModel.MensagemDoCommit = "feat: algo";
        git.FalhaDoCommitEmExecucao = new GitAindaEmExecucaoException("O processo do Git não terminou.", [EsteProcesso()]);

        await viewModel.FazerCommitCommand.ExecuteAsync(null);

        Assert.Equal("O processo do Git não terminou.", notificador.UltimoStatus);
        await Assert.ThrowsAsync<GitAindaEmExecucaoException>(viewModel.CancelarEAguardarAsync);
        await Assert.ThrowsAsync<GitAindaEmExecucaoException>(viewModel.CancelarEAguardarAsync);
    }

    [Fact]
    public async Task FechamentoAguardaADiferencaCanceladaInformarQueOGitContinua()
    {
        git.Situacao = Situacao([], [AppModificado]);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        git.AoObterDiferenca = async cancelamento =>
        {
            try
            {
                await Task.Delay(Timeout.Infinite, cancelamento);
            }
            catch (OperationCanceledException)
            {
                await Task.Delay(50);
                throw new GitAindaEmExecucaoException("O processo do Git não terminou.", [EsteProcesso()]);
            }

            return DiferencaLegivel.DeArquivoNovo("a");
        };

        var pedido = viewModel.VerDiferencasCommand.ExecuteAsync(viewModel.NaoPreparadas[0]);

        await Assert.ThrowsAsync<GitAindaEmExecucaoException>(viewModel.CancelarEAguardarAsync);
        await pedido;
    }

    [Fact]
    public async Task FalhaPosteriorNaoApagaOGitQueContinuaAtivo()
    {
        git.Situacao = Situacao([AppPreparado], []);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        viewModel.MensagemDoCommit = "feat: algo";
        git.FalhaDoCommitEmExecucao = new GitAindaEmExecucaoException("Commit preso.", [EsteProcesso()]);
        await viewModel.FazerCommitCommand.ExecuteAsync(null);
        git.FalhaDaLeitura = new GitAindaEmExecucaoException("Leitura presa.", [await ProcessoEncerradoAsync()]);

        await viewModel.AtualizarAsync(anunciar: false);

        var falha = await Assert.ThrowsAsync<GitAindaEmExecucaoException>(viewModel.CancelarEAguardarAsync);
        Assert.Equal([EsteProcesso()], falha.Processos);
    }

    [Fact]
    public async Task AvisoDeFechamentoCitaSomenteOsProcessosAindaAtivos()
    {
        git.Situacao = Situacao([AppPreparado], []);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        viewModel.MensagemDoCommit = "feat: algo";
        var encerrado = await ProcessoEncerradoAsync();
        git.FalhaDoCommitEmExecucao = new GitAindaEmExecucaoException($"PID {encerrado.Id} e {Environment.ProcessId}.", [encerrado, EsteProcesso()]);
        await viewModel.FazerCommitCommand.ExecuteAsync(null);

        var falha = await Assert.ThrowsAsync<GitAindaEmExecucaoException>(viewModel.CancelarEAguardarAsync);

        Assert.Equal([EsteProcesso()], falha.Processos);
        Assert.Equal($"O Git ainda está em execução (PID {Environment.ProcessId}). Encerre-o pelo Gerenciador de Tarefas e tente de novo.", falha.Message);
    }

    [Fact]
    public async Task FechamentoSegueDepoisQueOGitTermina()
    {
        git.Situacao = Situacao([], []) with { Adiante = 1 };
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        var processoDoGit = await ProcessoEncerradoAsync();
        git.AoEnviar = async cancelamento =>
        {
            try
            {
                await Task.Delay(Timeout.Infinite, cancelamento);
            }
            catch (OperationCanceledException)
            {
                throw new GitAindaEmExecucaoException("O processo do Git não terminou.", [processoDoGit]);
            }
        };

        var envio = viewModel.EnviarCommand.ExecuteAsync(null);
        await viewModel.CancelarEAguardarAsync();
        await envio;

        await viewModel.CancelarEAguardarAsync();
    }

    [Fact]
    public async Task DiferencaPendenteNaoAbreDepoisDeMudarASelecao()
    {
        git.Situacao = Situacao([], [AppModificado, LeiaMeNovo]);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        viewModel.NaoPreparadaSelecionada = viewModel.NaoPreparadas[0];
        var diferenca = new TaskCompletionSource<DiferencaLegivel>();
        git.DiferencaPendente = diferenca.Task;

        var pedido = viewModel.VerDiferencasCommand.ExecuteAsync(viewModel.NaoPreparadas[0]);
        viewModel.NaoPreparadaSelecionada = viewModel.NaoPreparadas[1];
        diferenca.SetResult(DiferencaLegivel.DeArquivoNovo("a"));
        await pedido;

        Assert.Equal(0, dialogos.DiferencasMostradas);
    }

    [Fact]
    public async Task DiferencaPendenteNaoAbreDepoisQueOFocoSaiDasListas()
    {
        git.Situacao = Situacao([], [AppModificado]);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        var diferenca = new TaskCompletionSource<DiferencaLegivel>();
        git.DiferencaPendente = diferenca.Task;

        var pedido = viewModel.VerDiferencasCommand.ExecuteAsync(viewModel.NaoPreparadas[0]);
        viewModel.InvalidarDiferencasPendentes();
        diferenca.SetResult(DiferencaLegivel.DeArquivoNovo("a"));
        await pedido;
        git.DiferencaPendente = null;
        await viewModel.VerDiferencasCommand.ExecuteAsync(viewModel.NaoPreparadas[0]);

        Assert.Equal(1, dialogos.DiferencasMostradas);
    }

    [Fact]
    public async Task ReceberInformaABranchAtivaAoGit()
    {
        git.Situacao = Situacao([], []) with { Atras = 1 };
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);

        await viewModel.ReceberCommand.ExecuteAsync(null);

        Assert.Equal([("receber", "main")], git.Chamadas);
    }

    private static ProcessoDoGit EsteProcesso()
    {
        using var atual = Process.GetCurrentProcess();
        return new ProcessoDoGit(atual.Id, atual.StartTime);
    }

    [Fact]
    public async Task FalhaNaLeituraAoDesfazerPreservaATentativa()
    {
        git.Situacao = Situacao([], [AppModificado]);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        dialogos.Respostas.Enqueue(true);
        await viewModel.DescartarCommand.ExecuteAsync(viewModel.NaoPreparadas[0]);
        git.AoLerImpressao = () => throw new FalhaDeOperacaoException("Arquivo em uso.");
        await viewModel.DesfazerCommand.ExecuteAsync(null);
        git.AoLerImpressao = null;

        await viewModel.DesfazerCommand.ExecuteAsync(null);

        Assert.Equal("Descarte desfeito: App.java voltou como estava.", notificador.UltimoStatus);
    }

    [Fact]
    public async Task EdicaoImediataDepoisDoDescarteNaoPodeSerDesfeita()
    {
        git.Situacao = Situacao([], [AppModificado]);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        dialogos.Respostas.Enqueue(true);
        git.ResultadoDoDescarteConfirmado = false;
        await viewModel.DescartarCommand.ExecuteAsync(viewModel.NaoPreparadas[0]);

        await viewModel.DesfazerCommand.ExecuteAsync(null);

        Assert.Equal("Não há descarte para desfazer neste repositório.", notificador.UltimoStatus);
    }

    [Fact]
    public async Task EnvioAnteriorNaoDesmarcaAVerificacaoDoRepositorioAtual()
    {
        git.Situacao = Situacao([], []) with { Adiante = 1 };
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        viewModel.SemVerificacao = true;
        var envio = new TaskCompletionSource();
        git.AoEnviar = _ => envio.Task;
        var tarefa = viewModel.EnviarDePreparadasCommand.ExecuteAsync(null);
        viewModel.Exibir(new AmbienteDoRepositorio(segundo.Id));
        viewModel.SemVerificacao = true;
        envio.SetResult();
        await tarefa;

        Assert.True(viewModel.SemVerificacao);
    }

    private static async Task<ProcessoDoGit> ProcessoEncerradoAsync()
    {
        using var encerrado = Process.Start(new ProcessStartInfo("cmd.exe", "/c exit") { CreateNoWindow = true, UseShellExecute = false })!;
        var identidade = new ProcessoDoGit(encerrado.Id, encerrado.StartTime);
        await encerrado.WaitForExitAsync();
        return identidade;
    }

    private static CommitDoHistorico Commit(string hash, int pais = 1) => new(hash, $"resumo de {hash}", "Ana", DateTimeOffset.UnixEpoch, pais, []);

    [Fact]
    public async Task ListasVaziasDizemQueAindaNaoHaArquivos()
    {
        git.Situacao = Situacao([], []);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));

        await viewModel.AtualizarAsync(anunciar: false);

        Assert.Equal($"Alterações: {GitViewModel.AvisoSemAlteracoes}", viewModel.NomeDasNaoPreparadas);
        Assert.Equal($"Preparadas: {GitViewModel.AvisoSemPreparadas}", viewModel.NomeDasPreparadas);
        Assert.True(viewModel.MostrarAvisoSemAlteracoes);
        Assert.True(viewModel.MostrarAvisoSemPreparadas);
    }

    [Fact]
    public async Task DescartarPreparadaVoltaAoUltimoCommitDepoisDeConfirmar()
    {
        git.Situacao = Situacao([AppPreparado], []);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        dialogos.Respostas.Enqueue(true);

        await viewModel.DescartarCommand.ExecuteAsync(viewModel.Preparadas[0]);

        Assert.Contains("inclusive o que está preparado", dialogos.Perguntas.Single());
        Assert.Equal([("descartar", "src/App.java")], git.Chamadas);
        Assert.Equal("Alterações de App.java descartadas. Ctrl+Z desfaz.", notificador.UltimoStatus);
    }

    [Fact]
    public async Task DescartarArquivoNovoPreparadoAvisaQueVaiParaALixeira()
    {
        var novo = new AlteracaoNoGit("src/Novo.java", TipoDeAlteracao.Adicionado, AreaDaAlteracao.Preparada);
        git.Situacao = Situacao([novo], []);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        dialogos.Respostas.Enqueue(true);

        await viewModel.DescartarCommand.ExecuteAsync(viewModel.Preparadas[0]);

        Assert.Contains("a versão preparada é descartada, e o arquivo da pasta, se existir, vai para a Lixeira", dialogos.Perguntas.Single());
        Assert.Equal("Novo.java enviado para a Lixeira. Ctrl+Z desfaz.", notificador.UltimoStatus);
    }

    [Fact]
    public async Task DesfazerRenomeacaoAnunciaQueAOrigemVoltou()
    {
        var renomeada = new AlteracaoNoGit("src/Legado.java", TipoDeAlteracao.Renomeado, AreaDaAlteracao.Preparada, "src/App.java");
        git.Situacao = Situacao([renomeada], []);
        git.DescarteEnviaParaALixeira = false;
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        dialogos.Respostas.Enqueue(true);

        await viewModel.DescartarCommand.ExecuteAsync(viewModel.Preparadas[0]);

        Assert.Equal("Renomeação desfeita: src/App.java voltou ao último commit. Ctrl+Z desfaz.", notificador.UltimoStatus);
    }

    [Fact]
    public async Task SegundoDescarteEsperaAConfirmacaoDoPrimeiro()
    {
        git.Situacao = Situacao([], [AppModificado, LeiaMeNovo]);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        var impressao = new TaskCompletionSource<string>();
        git.AoLerImpressao = () => impressao.Task;

        var primeiroDescarte = viewModel.DescartarCommand.ExecuteAsync(viewModel.NaoPreparadas[0]);
        await viewModel.DescartarCommand.ExecuteAsync(viewModel.NaoPreparadas[1]);

        Assert.Equal("Confirme ou cancele o descarte atual antes de começar outro.", notificador.UltimoStatus);
        git.AoLerImpressao = null;
        dialogos.Respostas.Enqueue(false);
        impressao.SetResult("mesma");
        await primeiroDescarte;
        Assert.Single(dialogos.Perguntas);
    }

    [Fact]
    public async Task DescartarArquivoNovoSemArquivoNaPastaNaoAnunciaLixeira()
    {
        var novo = new AlteracaoNoGit("src/Novo.java", TipoDeAlteracao.Adicionado, AreaDaAlteracao.Preparada);
        git.Situacao = Situacao([novo], []);
        git.DescarteEnviaParaALixeira = false;
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        dialogos.Respostas.Enqueue(true);

        await viewModel.DescartarCommand.ExecuteAsync(viewModel.Preparadas[0]);

        Assert.Equal("Novo.java saiu da preparação. Não havia arquivo na pasta para enviar à Lixeira. Ctrl+Z desfaz.", notificador.UltimoStatus);
    }

    [Fact]
    public async Task DescartarEscolhendoPerguntaOArquivoEConfirma()
    {
        git.Situacao = Situacao([AppPreparado], [LeiaMeNovo]);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        dialogos.Escolhas.Enqueue(0);
        dialogos.Respostas.Enqueue(true);

        await viewModel.DescartarEscolhendoCommand.ExecuteAsync(null);

        Assert.Equal([("descartar", "src/App.java")], git.Chamadas);
    }

    [Fact]
    public async Task CommitEEnviarSemVerificacaoValeParaOsDoisEDesmarca()
    {
        git.Situacao = Situacao([AppPreparado], []);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        viewModel.MensagemDoCommit = "feat: envia";
        viewModel.SemVerificacao = true;

        await viewModel.FazerCommitEEnviarCommand.ExecuteAsync(null);

        Assert.Equal([("sem verificação", "feat: envia"), ("commit", "feat: envia"), ("enviar", "main sem verificação")], git.Chamadas);
        Assert.False(viewModel.SemVerificacao);
        Assert.Equal("Commit feito: feat: envia. Commits enviados para origin/main.", notificador.UltimoStatus);
    }

    [Fact]
    public async Task CommitEEnviarPerguntaSobreArquivosForaDoCommit()
    {
        git.Situacao = Situacao([AppPreparado], [LeiaMeNovo]);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        viewModel.MensagemDoCommit = "feat: tudo";
        dialogos.Escolhas.Enqueue(1);

        await viewModel.FazerCommitEEnviarCommand.ExecuteAsync(null);

        Assert.Equal("1 arquivo em Alterações não está preparado e fica fora do commit e do envio.", dialogos.Perguntas.Single());
        Assert.Equal([("preparar", "todas"), ("commit", "feat: tudo"), ("enviar", "main")], git.Chamadas);
    }

    [Fact]
    public async Task EnviarComAlteracoesSemCommitPerguntaSeEnviaOuPrepara()
    {
        git.Situacao = Situacao([], [AppModificado]) with { Adiante = 1 };
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        SecaoDoGit? solicitada = null;
        viewModel.SecaoSolicitada += (_, secao) => solicitada = secao;
        viewModel.MostrarSecao(SecaoDoGit.Funcoes);
        dialogos.Escolhas.Enqueue(1);

        await viewModel.EnviarCommand.ExecuteAsync(null);

        Assert.Contains("Há 1 arquivo alterado sem commit", dialogos.Perguntas.Single());
        Assert.Empty(git.Chamadas);
        Assert.Equal(SecaoDoGit.Alteracoes, solicitada);
        Assert.Equal(SecaoDoGit.Alteracoes, viewModel.Secao);

        dialogos.Escolhas.Enqueue(0);
        await viewModel.EnviarCommand.ExecuteAsync(null);
        Assert.Equal([("enviar", "main")], git.Chamadas);
    }

    [Fact]
    public async Task EnviarSemCommitsAEnviarExplicaAsAlteracoesPendentes()
    {
        git.Situacao = Situacao([], [AppModificado]);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);

        await viewModel.EnviarCommand.ExecuteAsync(null);

        Assert.Equal("Não há commits a enviar. Há 1 arquivo alterado sem commit: prepare em Alterações, Ctrl+1, e faça o commit em Preparadas, Ctrl+2.", notificador.UltimoStatus);
        Assert.Empty(git.Chamadas);
    }

    [Fact]
    public async Task HistoricoMostraDetalhesEDiferencaDeCadaArquivo()
    {
        git.Historico.AddRange([Commit("abc1234"), Commit("def5678")]);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        viewModel.MostrarSecao(SecaoDoGit.Historico);
        await viewModel.AtualizarAsync(anunciar: false);

        Assert.Equal("Histórico, 2 commits", viewModel.NomeDoHistorico);
        Assert.Equal("abc1234", viewModel.CommitSelecionado?.Hash);
        Assert.StartsWith("mensagem de abc1234", viewModel.DetalhesDoCommit);
        Assert.Equal("Arquivos do commit abc1234, 1", viewModel.NomeDosArquivosDoCommit);

        viewModel.CommitSelecionado = viewModel.Historico[1];
        await viewModel.VerDiferencaNoCommitCommand.ExecuteAsync(viewModel.ArquivosDoCommit[0]);

        Assert.Equal([("diferença no commit", "def5678 def5678.java")], git.Chamadas);
        Assert.Equal(1, dialogos.DiferencasMostradas);
    }

    [Fact]
    public async Task CheckoutDoCommitCriaBranchOuDeixaOHeadDestacado()
    {
        git.Historico.AddRange([Commit("abc1234"), Commit("def5678")]);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        viewModel.MostrarSecao(SecaoDoGit.Historico);
        await viewModel.AtualizarAsync(anunciar: false);
        viewModel.CommitSelecionado = viewModel.Historico[1];
        dialogos.Escolhas.Enqueue(0);
        dialogos.TextosDigitados.Enqueue("investigacao");

        await viewModel.FazerCheckoutDoCommitCommand.ExecuteAsync(null);

        Assert.Equal("commit-def5678", dialogos.Textos.Single());
        Assert.StartsWith("Branch investigacao criada no commit def5678 e ativa.", notificador.UltimoStatus);

        dialogos.Escolhas.Enqueue(1);
        await viewModel.FazerCheckoutDoCommitCommand.ExecuteAsync(null);

        Assert.Equal([("criar branch", "investigacao em def5678"), ("ir ao commit", "def5678")], git.Chamadas);
    }

    [Fact]
    public async Task NovaBranchRecusaNomeQueJaExiste()
    {
        git.Branches.Add(new BranchDoGit("main", false, true, "origin/main"));
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        viewModel.MostrarSecao(SecaoDoGit.Funcoes);
        await viewModel.AtualizarAsync(anunciar: false);
        dialogos.TextosDigitados.Enqueue("main");

        await viewModel.CriarBranchCommand.ExecuteAsync(null);

        Assert.Equal("Criação de branch cancelada.", notificador.UltimoStatus);
        dialogos.TextosDigitados.Enqueue("feature/nova");
        await viewModel.CriarBranchCommand.ExecuteAsync(null);
        Assert.Equal([("criar branch", "feature/nova")], git.Chamadas);
    }

    [Fact]
    public async Task AlterarUltimoCommitPeloHistoricoVaiAMensagemDasPreparadas()
    {
        git.Historico.AddRange([Commit("abc1234"), Commit("def5678")]);
        git.UltimaMensagem = "fix: antiga";
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        viewModel.MostrarSecao(SecaoDoGit.Historico);
        await viewModel.AtualizarAsync(anunciar: false);
        var focoPedido = false;
        viewModel.FocoNaMensagemSolicitado += (_, _) => focoPedido = true;

        viewModel.CommitSelecionado = viewModel.Historico[1];
        viewModel.AlterarUltimoCommitPeloHistoricoCommand.Execute(null);
        Assert.Equal("Só o último commit pode ser alterado. Selecione abc1234, o primeiro da lista.", notificador.UltimoStatus);
        Assert.False(focoPedido);

        viewModel.CommitSelecionado = viewModel.Historico[0];
        viewModel.AlterarUltimoCommitPeloHistoricoCommand.Execute(null);
        await git.LeituraDaMensagem;

        Assert.True(focoPedido);
        Assert.Equal(SecaoDoGit.Preparadas, viewModel.Secao);
        Assert.True(viewModel.AlterarUltimoCommit);
        Assert.Equal("fix: antiga", viewModel.MensagemDoCommit);
    }

    [Fact]
    public async Task RevertRecusaMergeEConfirmaOsDemais()
    {
        git.Historico.AddRange([Commit("abc1234", pais: 2), Commit("def5678")]);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        viewModel.MostrarSecao(SecaoDoGit.Historico);
        await viewModel.AtualizarAsync(anunciar: false);

        await viewModel.ReverterCommitCommand.ExecuteAsync(null);
        Assert.StartsWith("Reverter um commit de merge não é feito pelo FADDA", notificador.UltimoStatus);

        viewModel.CommitSelecionado = viewModel.Historico[1];
        dialogos.Respostas.Enqueue(true);
        await viewModel.ReverterCommitCommand.ExecuteAsync(null);

        Assert.Equal([("revert", "def5678")], git.Chamadas);
        Assert.Equal("Commit def5678 revertido com um commit novo.", notificador.UltimoStatus);
    }

    [Fact]
    public async Task MergeEmConflitoOrientaComoResolverETrocaParaBranchRemota()
    {
        var atual = new BranchDoGit("main", false, true, "origin/main");
        var remota = new BranchDoGit("origin/feature", true, false, null);
        git.Branches.AddRange([atual, remota]);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);

        await viewModel.MesclarCommand.ExecuteAsync(atual);
        Assert.Equal("main é a branch atual. Escolha outra branch para o merge.", notificador.UltimoStatus);

        git.MergeEmConflito = true;
        dialogos.Respostas.Enqueue(true);
        await viewModel.MesclarCommand.ExecuteAsync(remota);
        Assert.StartsWith("O merge de origin/feature parou em conflito.", notificador.UltimoStatus);

        await viewModel.TrocarDeBranchCommand.ExecuteAsync(remota);
        Assert.StartsWith("Branch feature criada a partir de origin/feature e ativa.", notificador.UltimoStatus);
        Assert.Equal([("merge", "origin/feature"), ("trocar", "origin/feature")], git.Chamadas);
    }

    [Fact]
    public async Task DescartarRecusaQuandoOConteudoMudouDuranteAConfirmacao()
    {
        git.Situacao = Situacao([], [AppModificado]);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        git.Impressoes.Enqueue("antes");
        git.Impressoes.Enqueue("depois de salvar");
        dialogos.Respostas.Enqueue(true);

        await viewModel.DescartarCommand.ExecuteAsync(viewModel.NaoPreparadas[0]);

        Assert.Empty(git.Chamadas);
        Assert.StartsWith("App.java mudou desde a confirmação", notificador.UltimoStatus);
    }

    [Fact]
    public async Task HistoricoNaoMostraArquivosDoCommitAnteriorEnquantoCarrega()
    {
        git.Historico.AddRange([Commit("abc1234"), Commit("def5678")]);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        viewModel.MostrarSecao(SecaoDoGit.Historico);
        await viewModel.AtualizarAsync(anunciar: false);
        var antigo = viewModel.ArquivosDoCommit.Single();
        var leitura = new TaskCompletionSource<DetalhesDoCommit>();
        git.AoLerCommit = _ => leitura.Task;

        viewModel.CommitSelecionado = viewModel.Historico[1];

        Assert.Empty(viewModel.ArquivosDoCommit);
        Assert.Equal("Carregando os detalhes do commit.", viewModel.DetalhesDoCommit);
        await viewModel.VerDiferencaNoCommitCommand.ExecuteAsync(antigo);
        Assert.Equal("Selecione um arquivo do commit.", notificador.UltimoStatus);
        Assert.Empty(git.Chamadas);

        leitura.SetResult(new DetalhesDoCommit("def5678", "m", "Ana", DateTimeOffset.UnixEpoch, [AppPreparado]));
        await Task.Yield();
        Assert.Equal("App.java", viewModel.ArquivosDoCommit.Single().Nome);
    }

    [Fact]
    public async Task MergeRecusaQuandoABranchAtualMudouDepoisDaConfirmacao()
    {
        var feature = new BranchDoGit("feature", false, false, null);
        git.Branches.AddRange([new BranchDoGit("main", false, true, "origin/main"), feature]);
        git.Situacao = Situacao([], []);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);
        dialogos.Respostas.Enqueue(true);
        git.Situacao = Situacao([], []) with { Branch = "outra" };

        await viewModel.MesclarCommand.ExecuteAsync(feature);

        Assert.Empty(git.Chamadas);
        Assert.StartsWith("A branch atual deixou de ser main desde a confirmação", notificador.UltimoStatus);
    }

    [Fact]
    public async Task EnviarSemCommitsComTudoPreparadoApontaParaPreparadas()
    {
        git.Situacao = Situacao([AppPreparado], []);
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.AtualizarAsync(anunciar: false);

        await viewModel.EnviarCommand.ExecuteAsync(null);

        Assert.Equal("Não há commits a enviar. O arquivo alterado já está preparado: faça o commit em Preparadas, Ctrl+2.", notificador.UltimoStatus);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ResetSoftPedeDestinoEConfirmacaoPreservandoRascunho(bool confirmar)
    {
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        viewModel.MensagemDoCommit = "rascunho";
        dialogos.TextosDigitados.Enqueue("HEAD~2");
        dialogos.Respostas.Enqueue(confirmar);
        await viewModel.ResetSoftCommand.ExecuteAsync(null);
        Assert.Equal("HEAD~1", dialogos.Textos.Single());
        Assert.Contains(("planejar reset", "HEAD~2"), git.Chamadas);
        Assert.Equal(confirmar, git.Chamadas.Contains(("reset soft", "def5678")));
        Assert.Equal("rascunho", viewModel.MensagemDoCommit);
        Assert.Equal(confirmar ? SecaoDoGit.Preparadas : SecaoDoGit.Alteracoes, viewModel.Secao);
    }

    [Fact]
    public async Task ResetSoftNaoConfirmaDepoisDePerderFoco()
    {
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        dialogos.TextosDigitados.Enqueue("HEAD~1");
        viewModel.IniciarPedidoDeResetSoft = () => () => false;
        await viewModel.ResetSoftCommand.ExecuteAsync(null);
        Assert.Empty(dialogos.Perguntas);
        Assert.DoesNotContain(git.Chamadas, chamada => chamada.Acao == "reset soft");
    }

    [Fact]
    public async Task ResetSoftSerializaPedidoENaoUsaOutroRepositorio()
    {
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        var pendente = new TaskCompletionSource<PlanoDeResetSoft>();
        git.AoPrepararReset = () => pendente.Task;
        dialogos.TextosDigitados.Enqueue("HEAD~1");
        var tarefa = viewModel.ResetSoftCommand.ExecuteAsync(null);
        await viewModel.ResetSoftCommand.ExecuteAsync(null);
        Assert.Single(dialogos.Textos);
        viewModel.Exibir(new AmbienteDoRepositorio(segundo.Id));
        pendente.SetResult(new PlanoDeResetSoft("abc1234", "refs/heads/main", "def5678", "anterior"));
        await tarefa;
        Assert.Empty(dialogos.Perguntas);
        Assert.DoesNotContain(git.Chamadas, chamada => chamada.Acao == "reset soft");
    }

    [Fact]
    public async Task ResetSoftDoHistoricoUsaCommitSelecionado()
    {
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        viewModel.CommitSelecionado = new CommitDoHistorico("def5678", "anterior", "Ana", DateTimeOffset.UnixEpoch, 1, []);
        dialogos.Respostas.Enqueue(true);
        await viewModel.ResetSoftAteOCommitCommand.ExecuteAsync(null);
        Assert.Empty(dialogos.Textos);
        Assert.Contains(("planejar reset", "def5678"), git.Chamadas);
        Assert.Contains(("reset soft", "def5678"), git.Chamadas);
    }

    [Fact]
    public async Task ResetSoftDoHistoricoSemSelecaoNaoOpera()
    {
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        await viewModel.ResetSoftAteOCommitCommand.ExecuteAsync(null);
        Assert.Empty(git.Chamadas);
        Assert.Equal("Selecione um commit no histórico.", notificador.UltimoStatus);
    }

    [Fact]
    public async Task StashCriacaoUsaMensagemEOpcaoEscolhida()
    {
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        dialogos.TextosDigitados.Enqueue("minha tarefa");
        dialogos.Escolhas.Enqueue(1);
        await viewModel.CriarStashCommand.ExecuteAsync(null);
        Assert.Contains(("stash", "minha tarefa:True"), git.Chamadas);
    }

    [Fact]
    public async Task StashCriacaoCanceladaNaoOpera()
    {
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        dialogos.TextosDigitados.Enqueue(null);
        await viewModel.CriarStashCommand.ExecuteAsync(null);
        Assert.Empty(git.Chamadas);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StashExclusaoPedeConfirmacaoDoSelecionado(bool confirmar)
    {
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        viewModel.StashSelecionado = new StashDoGit("stash@{1}", "hash", "trabalho");
        dialogos.Respostas.Enqueue(confirmar);
        await viewModel.ExcluirStashCommand.ExecuteAsync(null);
        Assert.Equal(confirmar, git.Chamadas.Contains(("drop", "hash")));
        Assert.Single(dialogos.Perguntas);
    }

    [Fact]
    public async Task StashListaELimpaSelecaoAoTrocarRepositorio()
    {
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        git.Stashes.Add(new StashDoGit("stash@{0}", "hash", "mensagem"));
        viewModel.MostrarSecao(SecaoDoGit.Funcoes);
        await viewModel.AtualizarAsync(false);
        Assert.Single(viewModel.Stashes);
        git.Stashes.Clear();
        viewModel.Exibir(new AmbienteDoRepositorio(segundo.Id));
        Assert.Empty(viewModel.Stashes);
        Assert.Null(viewModel.StashSelecionado);
    }

    [Fact]
    public async Task StashAtualizacaoLimpaSelecaoAmbiguaDeDuplicados()
    {
        viewModel.Exibir(new AmbienteDoRepositorio(primeiro.Id));
        git.Stashes.AddRange([new("stash@{0}", "a", "duplicado"), new("stash@{1}", "b", "outro"), new("stash@{2}", "a", "duplicado")]);
        viewModel.MostrarSecao(SecaoDoGit.Funcoes);
        await viewModel.AtualizarAsync(false);
        viewModel.StashSelecionado = viewModel.Stashes[2];
        git.Stashes.Insert(0, new("stash@{0}", "c", "novo"));
        await viewModel.AtualizarAsync(false);
        Assert.Null(viewModel.StashSelecionado);
        git.Stashes.Insert(0, new("stash@{0}", "d", "mais um"));
        await viewModel.AtualizarAsync(false);
        Assert.Null(viewModel.StashSelecionado);
        await viewModel.ExcluirStashCommand.ExecuteAsync(null);
        Assert.Empty(dialogos.Perguntas);
        Assert.DoesNotContain(git.Chamadas, chamada => chamada.Acao == "drop");
    }

    private static SituacaoDoGit Situacao(IReadOnlyList<AlteracaoNoGit> preparadas, IReadOnlyList<AlteracaoNoGit> naoPreparadas) =>
        new("main", "abc1234", "origin/main", 0, 0, preparadas, naoPreparadas);

    private sealed class ControleDeVersaoSimulado : IControleDeVersao
    {
        public SituacaoDoGit Situacao { get; set; } = new("main", "abc1234", null, 0, 0, [], []);

        public Func<Task<PlanoDeResetSoft>>? AoPrepararReset { get; set; }

        public Task<PlanoDeResetSoft> PrepararResetSoftAsync(string raiz, string referencia, CancellationToken cancelamento = default)
        {
            Chamadas.Add(("planejar reset", referencia));
            return AoPrepararReset?.Invoke() ?? Task.FromResult(new PlanoDeResetSoft("abc1234", "refs/heads/main", "def5678", "anterior"));
        }

        public Task ExecutarResetSoftAsync(string raiz, PlanoDeResetSoft plano, Func<bool>? podeExecutar = null, CancellationToken cancelamento = default)
        {
            Chamadas.Add(("reset soft", plano.CommitDestino));
            return Task.CompletedTask;
        }

        public List<StashDoGit> Stashes { get; } = [];
        public Task<IReadOnlyList<StashDoGit>> ListarStashesAsync(string raiz, CancellationToken cancelamento = default) => Task.FromResult<IReadOnlyList<StashDoGit>>(Stashes.ToList());
        public Task<bool> CriarStashAsync(string raiz, string mensagem, bool incluirNaoRastreados, Func<bool> podeExecutar, CancellationToken cancelamento = default)
        {
            Chamadas.Add(("stash", mensagem + ":" + incluirNaoRastreados));
            return Task.FromResult(true);
        }
        public Task ExcluirStashAsync(string raiz, StashDoGit stash, Func<bool> podeExecutar, CancellationToken cancelamento = default)
        {
            Chamadas.Add(("drop", stash.Hash));
            return Task.CompletedTask;
        }
        public Task DesfazerExclusaoDoStashAsync(string raiz, Func<bool> podeExecutar, CancellationToken cancelamento = default)
        {
            Chamadas.Add(("desfazer drop", raiz));
            return Task.CompletedTask;
        }

        public Task<SituacaoDoGit>? LeituraPendente { get; set; }

        public string? UltimaMensagem { get; set; }

        public string? FalhaDoCommit { get; set; }

        public GitAindaEmExecucaoException? FalhaDoCommitEmExecucao { get; set; }

        public Task LeituraDaMensagem { get; private set; } = Task.CompletedTask;

        public Action? AoFazerCommit { get; set; }

        public Func<CancellationToken, Task>? AoEnviar { get; set; }

        public List<(string Acao, string Detalhe)> Chamadas { get; } = [];

        public FalhaDeOperacaoException? FalhaDaLeitura { get; set; }

        public Func<CancellationToken, Task<DiferencaLegivel>>? AoObterDiferenca { get; set; }

        public Dictionary<string, SituacaoDoGit> SituacoesPorRaiz { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Task<SituacaoDoGit> ObterSituacaoAsync(string raiz, CancellationToken cancelamento = default) =>
            FalhaDaLeitura is { } falha
                ? Task.FromException<SituacaoDoGit>(falha)
                : LeituraPendente ?? Task.FromResult(SituacoesPorRaiz.GetValueOrDefault(raiz) ?? Situacao);

        public Task PrepararAsync(string raiz, IReadOnlyList<AlteracaoNoGit>? alteracoes, CancellationToken cancelamento = default) =>
            Registrar("preparar", alteracoes is null ? "todas" : string.Join(",", alteracoes.Select(alteracao => alteracao.Caminho)));

        public Task RemoverDaPreparacaoAsync(string raiz, IReadOnlyList<AlteracaoNoGit>? alteracoes, bool semCommits, CancellationToken cancelamento = default) =>
            Registrar("remover", alteracoes is null ? "todas" : string.Join(",", alteracoes.Select(alteracao => alteracao.Caminho)));

        public bool DescarteEnviaParaALixeira { get; set; } = true;

        public async Task<bool> DescartarAsync(string raiz, AlteracaoNoGit alteracao, CancellationToken cancelamento = default)
        {
            await Registrar("descartar", alteracao.Caminho);
            return DescarteEnviaParaALixeira && alteracao.Tipo is not (TipoDeAlteracao.Modificado or TipoDeAlteracao.Excluido);
        }

        public bool ResultadoDoDescarteConfirmado { get; set; } = true;

        public void LiberarCopia(CopiaDoDescarte copia) { }

        public Task<bool> ConfirmarResultadoDoDescarteAsync(string raiz, AlteracaoNoGit alteracao, CopiaDoDescarte copia, CancellationToken cancelamento = default) => Task.FromResult(ResultadoDoDescarteConfirmado);

        public Task<CopiaDoDescarte> CopiarAntesDoDescarteAsync(string raiz, AlteracaoNoGit alteracao, CancellationToken cancelamento = default) =>
            Task.FromResult(new CopiaDoDescarte([new CopiaDeArquivo(alteracao.Caminho, [1], null, false)]));

        public Task RestaurarDescarteAsync(string raiz, CopiaDoDescarte copia, CancellationToken cancelamento = default) =>
            Registrar("restaurar descarte", string.Join(",", copia.Arquivos.Select(arquivo => arquivo.Caminho)));

        public Queue<string> Impressoes { get; } = new();

        public Func<Task<string>>? AoLerImpressao { get; set; }

        public Task<string> LerImpressaoAsync(string raiz, AlteracaoNoGit alteracao, CancellationToken cancelamento = default) =>
            AoLerImpressao?.Invoke() ?? Task.FromResult(Impressoes.TryDequeue(out var impressao) ? impressao : "mesma");

        public Func<string, Task<DetalhesDoCommit>>? AoLerCommit { get; set; }

        public Task<DiferencaLegivel>? DiferencaPendente { get; set; }

        public Task<DiferencaLegivel> ObterDiferencaAsync(string raiz, AlteracaoNoGit alteracao, CancellationToken cancelamento = default) =>
            AoObterDiferenca?.Invoke(cancelamento) ?? DiferencaPendente ?? Task.FromResult(DiferencaLegivel.DeArquivoNovo("a"));

        public Task<UltimoCommit?> LerUltimoCommitAsync(string raiz, CancellationToken cancelamento = default)
        {
            var leitura = Task.FromResult(UltimaMensagem is null ? null : new UltimoCommit(Situacao.Commit!, UltimaMensagem));
            LeituraDaMensagem = leitura;
            return leitura;
        }

        public Task FazerCommitAsync(string raiz, string mensagem, bool alterarUltimo, bool semVerificacao, CancellationToken cancelamento = default)
        {
            if (semVerificacao)
            {
                Chamadas.Add(("sem verificação", mensagem));
            }

            if (FalhaDoCommit is { } falha)
            {
                throw new FalhaDeOperacaoException(falha);
            }

            if (FalhaDoCommitEmExecucao is { } emExecucao)
            {
                throw emExecucao;
            }

            AoFazerCommit?.Invoke();
            return Registrar(alterarUltimo ? "alterar commit" : "commit", mensagem);
        }

        public Task EnviarAsync(string raiz, string branch, bool publicar, bool semVerificacao, CancellationToken cancelamento = default) =>
            AoEnviar?.Invoke(cancelamento) ?? Registrar("enviar", $"{branch}{(publicar ? " publicar" : string.Empty)}{(semVerificacao ? " sem verificação" : string.Empty)}");

        public List<CommitDoHistorico> Historico { get; } = [];

        public List<BranchDoGit> Branches { get; } = [];

        public bool MergeEmConflito { get; set; }

        public Task<IReadOnlyList<CommitDoHistorico>> LerHistoricoAsync(string raiz, int limite, CancellationToken cancelamento = default) =>
            Task.FromResult<IReadOnlyList<CommitDoHistorico>>([.. Historico.Take(limite)]);

        public Task<DetalhesDoCommit> LerCommitAsync(string raiz, string hash, CancellationToken cancelamento = default) =>
            AoLerCommit?.Invoke(hash) ?? Task.FromResult(new DetalhesDoCommit(hash, $"mensagem de {hash}", "Ana", DateTimeOffset.UnixEpoch, [new AlteracaoNoGit($"{hash}.java", TipoDeAlteracao.Modificado, AreaDaAlteracao.Preparada)]));

        public Task<DiferencaLegivel> ObterDiferencaNoCommitAsync(string raiz, string hash, AlteracaoNoGit arquivo, CancellationToken cancelamento = default)
        {
            Chamadas.Add(("diferença no commit", $"{hash} {arquivo.Caminho}"));
            return Task.FromResult(DiferencaLegivel.DeArquivoNovo("a"));
        }

        public Task<IReadOnlyList<BranchDoGit>> ListarBranchesAsync(string raiz, CancellationToken cancelamento = default) =>
            Task.FromResult<IReadOnlyList<BranchDoGit>>([.. Branches]);

        public Task<string?> ValidarNomeDeBranchAsync(string raiz, string nome, CancellationToken cancelamento = default) => Task.FromResult<string?>(null);

        public Task TrocarDeBranchAsync(string raiz, BranchDoGit branch, CancellationToken cancelamento = default) => Registrar("trocar", branch.Nome);

        public Task CriarBranchAsync(string raiz, string nome, string? pontoDePartida, CancellationToken cancelamento = default) =>
            Registrar("criar branch", pontoDePartida is null ? nome : $"{nome} em {pontoDePartida}");

        public Task IrAoCommitAsync(string raiz, string hash, CancellationToken cancelamento = default) => Registrar("ir ao commit", hash);

        public async Task<bool> MesclarAsync(string raiz, string branch, CancellationToken cancelamento = default)
        {
            await Registrar("merge", branch);
            return !MergeEmConflito;
        }

        public async Task<bool> ReverterCommitAsync(string raiz, string hash, CancellationToken cancelamento = default)
        {
            await Registrar("revert", hash);
            return true;
        }

        public async Task<OperacaoInterrompida> AbortarAsync(string raiz, CancellationToken cancelamento = default)
        {
            await Registrar("abortar", string.Empty);
            return OperacaoInterrompida.Merge;
        }

        public Task ReceberAsync(string raiz, string branch, CancellationToken cancelamento = default) => Registrar("receber", branch);

        public Task BuscarAsync(string raiz, CancellationToken cancelamento = default) => Registrar("buscar", string.Empty);

        private Task Registrar(string acao, string detalhe)
        {
            Chamadas.Add((acao, detalhe));
            return Task.CompletedTask;
        }
    }

    private sealed class DialogosSimulados : IDialogos
    {
        public Queue<bool> Respostas { get; } = new();

        public List<string> Perguntas { get; } = [];

        public bool Confirmar(string titulo, string mensagem)
        {
            Perguntas.Add(mensagem);
            return Respostas.Dequeue();
        }

        public int DiferencasMostradas { get; private set; }

        public void MostrarDiferencas(string titulo, DiferencaLegivel diferenca) => DiferencasMostradas++;

        public string? EscolherArquivo(string nomeDoRepositorio, IReadOnlyList<string> arquivos) => throw new NotSupportedException();

        public Queue<int?> Escolhas { get; } = new();

        public List<string> Textos { get; } = [];

        public Queue<string?> TextosDigitados { get; } = new();

        public int? Escolher(string titulo, string mensagem, IReadOnlyList<string> opcoes)
        {
            Perguntas.Add(mensagem);
            return Escolhas.Dequeue();
        }

        public string? PedirTexto(string titulo, string explicacao, string rotulo, string inicial, Func<string, string?> validar)
        {
            Textos.Add(inicial);
            var texto = TextosDigitados.Dequeue();
            return texto is null || validar(texto) is not null ? null : texto;
        }

        public string? ClonarRepositorio() => throw new NotSupportedException();

        public string? EscolherPasta(string titulo) => throw new NotSupportedException();

        public string? EscolherScript(string titulo) => throw new NotSupportedException();

        public EscolhaDoCadastro? ConfirmarCadastro(PropostaDeCadastro proposta, Func<string, string?, Resultado<string>> calcularDestino) => throw new NotSupportedException();

        public EscolhaDeContextPath? ConfigurarContextPath(string nomeDoRepositorio, string? caminhoAtual, Func<string?, Resultado<string>> avaliar) => throw new NotSupportedException();

        public ClasseDeTeste? EscolherClasseDeTeste(string nomeDoRepositorio, IReadOnlyList<ClasseDeTeste> classes) => throw new NotSupportedException();

        public int? EscolherLinha(int totalDeLinhas, int linhaAtual) => throw new NotSupportedException();

        public IReadOnlyList<VariavelDeAmbiente>? EditarVariaveisDeAmbiente(string nomeDoRepositorio, IReadOnlyList<VariavelDeAmbiente> atuais) => throw new NotSupportedException();

        public void MostrarLog(Execucao execucao) => throw new NotSupportedException();
    }

    private sealed class AnunciadorSimulado : IAnunciador
    {
        public void Anunciar(string mensagem)
        {
        }
    }

    private sealed class StoreEmMemoria(IReadOnlyList<Repositorio> iniciais) : IRepositorioStore
    {
        public Task<CadastroCarregado> CarregarAsync(CancellationToken cancelamento = default) => Task.FromResult(new CadastroCarregado(iniciais, false));

        public Task SalvarAsync(IReadOnlyList<Repositorio> repositorios, CancellationToken cancelamento = default) => Task.CompletedTask;
    }

    private sealed class InformacoesSimuladas : IGitRepositoryInfo
    {
        public Task<InformacoesDoGit?> ObterAsync(string pasta, CancellationToken cancelamento = default) => Task.FromResult<InformacoesDoGit?>(null);

        public Task<IReadOnlyList<string>> ListarArquivosAsync(string raiz, CancellationToken cancelamento = default) => Task.FromResult<IReadOnlyList<string>>([]);
    }
}
