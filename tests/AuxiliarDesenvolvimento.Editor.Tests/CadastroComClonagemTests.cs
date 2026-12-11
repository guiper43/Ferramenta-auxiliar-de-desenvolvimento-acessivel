using System.IO;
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

public sealed class CadastroComClonagemTests
{
    [Theory]
    [InlineData(0, false, false)]
    [InlineData(1, false, false)]
    [InlineData(1, true, false)]
    [InlineData(1, false, true)]
    [InlineData(null, false, false)]
    public async Task ReutilizaCadastroApenasQuandoAPastaFoiObtida(int? origem, bool cancelarClonagem, bool cancelarCadastro)
    {
        var pasta = Path.Combine(Path.GetTempPath(), "fadda-cadastro-clone-" + Guid.NewGuid().ToString("N"));
        var raiz = Path.Combine(pasta, "projeto");
        Directory.CreateDirectory(raiz);
        var arquivo = Path.Combine(raiz, "preservar.txt");
        await File.WriteAllTextAsync(arquivo, "preservar");
        try
        {
            var dialogos = new DialogosSimulados(origem, raiz, cancelarClonagem, cancelarCadastro);
            var store = new StoreEmMemoria();
            var publicacao = new PublicacaoDoContextPath(Path.Combine(pasta, "onedrive"));
            var cadastro = new CadastroDeRepositorios(store, new GitSimulado(), publicacao);
            var vm = new MainWindowViewModel(cadastro, null!, publicacao, dialogos, new Notificador(new AnunciadorSilencioso()), null!, null!, null!, null!, null!);
            var focos = 0;
            vm.FocoNaListaSolicitado += (_, _) => focos++;

            await vm.AdicionarCommand.ExecuteAsync(null);

            Assert.Equal(origem == 1 ? 1 : 0, dialogos.Clonagens);
            Assert.Equal(origem == 0 ? 1 : 0, dialogos.EscolhasDePasta);
            var salvou = origem is not null && !cancelarClonagem && !cancelarCadastro;
            Assert.Equal(salvou ? 1 : 0, store.Salvos.Count);
            Assert.Equal(salvou ? 1 : 0, focos);
            if (salvou)
            {
                Assert.Equal(raiz, Assert.Single(vm.Repositorios).CaminhoLocal);
                Assert.Equal("projeto", vm.RepositorioSelecionado!.Nome);
            }
            Assert.Equal("preservar", await File.ReadAllTextAsync(arquivo));
        }
        finally { Directory.Delete(pasta, recursive: true); }
    }

    private sealed class StoreEmMemoria : IRepositorioStore
    {
        public IReadOnlyList<Repositorio> Salvos { get; private set; } = [];
        public Task<CadastroCarregado> CarregarAsync(CancellationToken cancelamento = default) => Task.FromResult(new CadastroCarregado(Salvos, false));
        public Task SalvarAsync(IReadOnlyList<Repositorio> repositorios, CancellationToken cancelamento = default)
        {
            Salvos = repositorios;
            return Task.CompletedTask;
        }
    }

    private sealed class GitSimulado : IGitRepositoryInfo
    {
        public Task<InformacoesDoGit?> ObterAsync(string pasta, CancellationToken cancelamento = default) => Task.FromResult<InformacoesDoGit?>(new(pasta, "https://servidor/projeto.git", 40));
        public Task<IReadOnlyList<string>> ListarArquivosAsync(string raiz, CancellationToken cancelamento = default) => Task.FromResult<IReadOnlyList<string>>([]);
    }

    private sealed class AnunciadorSilencioso : IAnunciador
    {
        public void Anunciar(string mensagem) { }
    }

    private sealed class DialogosSimulados(int? origem, string pasta, bool cancelarClonagem, bool cancelarCadastro) : IDialogos
    {
        public int Clonagens { get; private set; }
        public int EscolhasDePasta { get; private set; }
        public string? ClonarRepositorio()
        {
            Clonagens++;
            return cancelarClonagem ? null : pasta;
        }
        public string? EscolherPasta(string titulo)
        {
            EscolhasDePasta++;
            return pasta;
        }
        public int? Escolher(string titulo, string mensagem, IReadOnlyList<string> opcoes)
        {
            Assert.Equal(2, opcoes.Count);
            return origem;
        }
        public EscolhaDoCadastro? ConfirmarCadastro(PropostaDeCadastro proposta, Func<string, string?, Resultado<string>> calcularDestino) => cancelarCadastro ? null : new(proposta.NomeDetectado!, null);
        public string? EscolherScript(string titulo) => throw new NotSupportedException();
        public EscolhaDeContextPath? ConfigurarContextPath(string nomeDoRepositorio, string? caminhoAtual, Func<string?, Resultado<string>> avaliar) => throw new NotSupportedException();
        public ClasseDeTeste? EscolherClasseDeTeste(string nomeDoRepositorio, IReadOnlyList<ClasseDeTeste> classes) => throw new NotSupportedException();
        public string? EscolherArquivo(string nomeDoRepositorio, IReadOnlyList<string> arquivos) => throw new NotSupportedException();
        public int? EscolherLinha(int totalDeLinhas, int linhaAtual) => throw new NotSupportedException();
        public IReadOnlyList<VariavelDeAmbiente>? EditarVariaveisDeAmbiente(string nomeDoRepositorio, IReadOnlyList<VariavelDeAmbiente> atuais) => throw new NotSupportedException();
        public bool Confirmar(string titulo, string mensagem) => throw new NotSupportedException();
        public string? PedirTexto(string titulo, string explicacao, string rotulo, string inicial, Func<string, string?> validar) => throw new NotSupportedException();
        public void MostrarLog(Execucao execucao) => throw new NotSupportedException();
        public void MostrarDiferencas(string titulo, DiferencaLegivel diferenca) => throw new NotSupportedException();
    }
}
