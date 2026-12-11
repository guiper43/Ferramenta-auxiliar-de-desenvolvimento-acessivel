using System.IO;
using System.Windows;
using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.Codigo;
using AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;
using AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;
using AuxiliarDesenvolvimento.Aplicacao.Depuracao;
using AuxiliarDesenvolvimento.Aplicacao.Execucoes;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.App.Editor;
using AuxiliarDesenvolvimento.App.Servicos;
using AuxiliarDesenvolvimento.App.ViewModels;
using AuxiliarDesenvolvimento.Infraestrutura.Ambiente;
using AuxiliarDesenvolvimento.Infraestrutura.Arquivos;
using AuxiliarDesenvolvimento.Infraestrutura.Depuracao;
using AuxiliarDesenvolvimento.Infraestrutura.Git;
using AuxiliarDesenvolvimento.Infraestrutura.Persistencia;
using AuxiliarDesenvolvimento.Infraestrutura.Processos;
using Microsoft.Extensions.DependencyInjection;

namespace AuxiliarDesenvolvimento.App;

public partial class App : Application
{
    private ServiceProvider? servicos;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        servicos = RegistrarServicos(AppContext.BaseDirectory).BuildServiceProvider();
        var janela = servicos.GetRequiredService<MainWindow>();
        MainWindow = janela;
        janela.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        servicos?.Dispose();
        base.OnExit(e);
    }

    private static ServiceCollection RegistrarServicos(string pastaDoAplicativo)
    {
        var pastaDeDados = Path.Combine(pastaDoAplicativo, "dados");
        var colecao = new ServiceCollection();
        colecao.AddSingleton(new CaminhosPortateis(pastaDoAplicativo));
        colecao.AddSingleton<IProtecaoDeSegredos, ProtecaoDeSegredosDpapi>();
        colecao.AddSingleton<IRepositorioStore>(provedor => new RepositorioStoreJson(
            pastaDeDados, provedor.GetRequiredService<CaminhosPortateis>(), provedor.GetRequiredService<IProtecaoDeSegredos>()));
        colecao.AddSingleton<GitCli>();
        colecao.AddSingleton<IClonadorDeRepositorio>(provedor => provedor.GetRequiredService<GitCli>());
        colecao.AddSingleton<IGitRepositoryInfo>(provedor => provedor.GetRequiredService<GitCli>());
        colecao.AddSingleton<IControleDeVersao>(provedor => provedor.GetRequiredService<GitCli>());
        colecao.AddSingleton<ICaminhosFisicos, CaminhosFisicosDoWindows>();
        colecao.AddSingleton(new PublicacaoDoContextPath(PastaDoOneDrive.Localizar()));
        colecao.AddSingleton<IScriptDeSincronizacao>(new ScriptDeSincronizacaoNaPasta(pastaDoAplicativo));
        colecao.AddSingleton<CadastroDeRepositorios>();
        colecao.AddSingleton<ExecutorDeProcessos>();
        colecao.AddSingleton<IBuildRunner, BuildRunnerCmd>();
        colecao.AddSingleton<IContextPathSynchronizer, ContextPathSynchronizerPowerShell>();
        colecao.AddSingleton<CentralDeExecucoes>();
        colecao.AddSingleton<AnunciadorUia>();
        colecao.AddSingleton<IAnunciador>(provedor => provedor.GetRequiredService<AnunciadorUia>());
        colecao.AddSingleton<Notificador>();
        colecao.AddSingleton<IDialogos, DialogosWpf>();
        colecao.AddSingleton<ILeitorDeCodigo, LeitorDeCodigoNoDisco>();
        colecao.AddSingleton<ArquivosDeCodigo>();
        colecao.AddSingleton<PontosDeParada>();
        colecao.AddSingleton<IFabricaDeDepurador>(new FabricaDeDepuradorJava(pastaDoAplicativo));
        colecao.AddSingleton<SessaoDeDepuracao>();
        colecao.AddSingleton<ExecucoesViewModel>();
        colecao.AddSingleton<IArquivoDeTexto, ArquivoDeTextoNoDisco>();
        colecao.AddSingleton<EdicaoDeArquivos>();
        colecao.AddSingleton(provedor => new EditorDeArquivoViewModel(
            provedor.GetRequiredService<EdicaoDeArquivos>(),
            provedor.GetRequiredService<ArquivosDeCodigo>(),
            provedor.GetRequiredService<PontosDeParada>(),
            idDoRepositorio => provedor.GetRequiredService<SessaoDeDepuracao>() is { Estado: not EstadoDaSessao.Desconectada } sessao && sessao.Repositorio?.Id == idDoRepositorio,
            provedor.GetRequiredService<IDialogos>(),
            provedor.GetRequiredService<Notificador>()));
        colecao.AddSingleton<CodigoViewModel>();
        colecao.AddSingleton<DepuracaoViewModel>();
        colecao.AddSingleton<AplicacaoViewModel>();
        colecao.AddSingleton<GitViewModel>();
        colecao.AddSingleton<MainWindowViewModel>();
        colecao.AddSingleton<MainWindow>();
        return colecao;
    }
}
