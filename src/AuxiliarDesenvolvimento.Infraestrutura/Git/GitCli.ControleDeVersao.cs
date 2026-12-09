using AuxiliarDesenvolvimento.Aplicacao;
using AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;
using AuxiliarDesenvolvimento.Infraestrutura.Arquivos;

namespace AuxiliarDesenvolvimento.Infraestrutura.Git;

public sealed partial class GitCli : IControleDeVersao
{
    private const long TamanhoMaximoDoArquivoNovo = 2 * 1024 * 1024;
    private static readonly TimeSpan PrazoDoRemoto = TimeSpan.FromMinutes(5);
    private static readonly string[] DiffSemFerramentasExternas = ["diff", "--no-color", "--no-ext-diff", "-M"];

    public async Task<SituacaoDoGit> ObterSituacaoAsync(string raiz, CancellationToken cancelamento = default)
    {
        var status = await ExecutarAsync(raiz, cancelamento, "--no-optional-locks", "status", "--porcelain=v2", "--branch", "-z", "--untracked-files=all");
        GarantirSucesso(status, "ler as alterações");
        return InterpretadorDeStatus.Interpretar(status.Saida);
    }

    public async Task PrepararAsync(string raiz, IReadOnlyList<AlteracaoNoGit>? alteracoes, CancellationToken cancelamento = default)
    {
        string[] argumentos = alteracoes is null
            ? ["add", "-A", "--", ".", .. (await RepositoriosInternosAsync(raiz, cancelamento)).Select(interno => $":(exclude,literal){interno}")]
            : ["--literal-pathspecs", "add", "-A", "--", .. Caminhos(alteracoes, incluirAnteriores: false)];
        var resultado = await ExecutarAsync(raiz, cancelamento, argumentos);
        GarantirSucesso(resultado, "preparar as alterações");
    }

    private async Task<IReadOnlyList<string>> RepositoriosInternosAsync(string raiz, CancellationToken cancelamento)
    {
        var status = await ExecutarAsync(raiz, cancelamento, "--no-optional-locks", "status", "--porcelain=v2", "-z", "--untracked-files=all");
        GarantirSucesso(status, "ler as alterações");
        return [.. status.Saida.Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Where(registro => registro.StartsWith("? ", StringComparison.Ordinal) && registro.EndsWith('/'))
            .Select(registro => registro[2..^1])];
    }

    public async Task RemoverDaPreparacaoAsync(string raiz, IReadOnlyList<AlteracaoNoGit>? alteracoes, bool semCommits, CancellationToken cancelamento = default)
    {
        string[] comando = semCommits ? ["rm", "--cached", "-r", "-q", "--"] : ["restore", "--staged", "--"];
        var resultado = await ExecutarAsync(raiz, cancelamento, ["--literal-pathspecs", .. comando, .. Caminhos(alteracoes, incluirAnteriores: true)]);
        GarantirSucesso(resultado, "remover as alterações da preparação");
    }

    public async Task<DiferencaLegivel> ObterDiferencaAsync(string raiz, AlteracaoNoGit alteracao, CancellationToken cancelamento = default)
    {
        if (alteracao.Tipo is TipoDeAlteracao.NaoRastreado or TipoDeAlteracao.EmConflito)
        {
            var conteudo = await LerArquivoAsync(CaminhoNaPasta(raiz, alteracao.Caminho), cancelamento);
            if (conteudo is null)
            {
                return new DiferencaLegivel(ArquivoGrande, ArquivoGrande, []);
            }

            return alteracao.Tipo == TipoDeAlteracao.NaoRastreado ? DiferencaLegivel.DeArquivoNovo(conteudo) : DiferencaLegivel.DeArquivoEmConflito(conteudo);
        }

        string[] area = alteracao.Area == AreaDaAlteracao.Preparada ? ["--cached"] : [];
        string[] caminhos = alteracao.CaminhoAnterior is { } anterior ? [anterior, alteracao.Caminho] : [alteracao.Caminho];
        var diff = await ExecutarAsync(raiz, cancelamento, ["--literal-pathspecs", .. DiffSemFerramentasExternas, .. area, "--", .. caminhos]);
        GarantirSucesso(diff, $"ler as diferenças de {alteracao.Caminho}");
        return DiferencaLegivel.DeDiffUnificado(diff.Saida);
    }

    public async Task<UltimoCommit?> LerUltimoCommitAsync(string raiz, CancellationToken cancelamento = default)
    {
        var log = await ExecutarAsync(raiz, cancelamento, "log", "-1", "--format=%H%n%B");
        if (log.Codigo != 0)
        {
            return null;
        }

        var separador = log.Saida.IndexOf('\n');
        return separador < 0
            ? new UltimoCommit(log.Saida.Trim(), string.Empty)
            : new UltimoCommit(log.Saida[..separador].Trim(), log.Saida[(separador + 1)..].TrimEnd());
    }

    public async Task FazerCommitAsync(string raiz, string mensagem, bool alterarUltimo, bool semVerificacao, CancellationToken cancelamento = default)
    {
        string[] alteracao = alterarUltimo ? ["--amend"] : [];
        string[] verificacao = semVerificacao ? ["--no-verify"] : [];
        var resultado = await ExecutarAsync(raiz, mensagem, prazoDeResposta, cancelamento, ["commit", "--cleanup=whitespace", .. alteracao, .. verificacao, "-F", "-"]);
        GarantirSucesso(resultado, "fazer o commit");
    }

    public async Task EnviarAsync(string raiz, string branch, bool publicar, bool semVerificacao, CancellationToken cancelamento = default)
    {
        var referenciaLocal = $"refs/heads/{branch}";
        string[] verificacao = semVerificacao ? ["--no-verify"] : [];
        string[] comando;
        if (publicar)
        {
            comando = ["push", "--no-follow-tags", .. verificacao, "-u", "origin", $"{referenciaLocal}:{referenciaLocal}"];
        }
        else
        {
            var remoto = await LerConfiguracaoAsync(raiz, $"branch.{branch}.remote", cancelamento);
            var destino = await LerConfiguracaoAsync(raiz, $"branch.{branch}.merge", cancelamento);
            if (remoto is null || destino is null || remoto == ".")
            {
                throw new FalhaDeOperacaoException($"Não foi possível enviar os commits. A branch {branch} não tem uma branch remota configurada.");
            }

            comando = ["push", "--no-follow-tags", .. verificacao, remoto, $"{referenciaLocal}:{destino}"];
        }

        var resultado = await ExecutarAsync(raiz, null, PrazoDoRemoto, cancelamento, comando);
        GarantirSucesso(resultado, "enviar os commits");
    }

    public async Task ReceberAsync(string raiz, string branch, CancellationToken cancelamento = default)
    {
        var upstream = await ExecutarAsync(raiz, cancelamento, "rev-parse", "--symbolic-full-name", $"{branch}@{{upstream}}");
        GarantirSucesso(upstream, "receber os commits");
        var referenciaRemota = upstream.Saida.Trim();
        var busca = await ExecutarAsync(raiz, null, PrazoDoRemoto, cancelamento, "fetch");
        GarantirSucesso(busca, "receber os commits");
        cancelamento.ThrowIfCancellationRequested();
        var atual = await ExecutarAsync(raiz, cancelamento, "symbolic-ref", "--quiet", "--short", "HEAD");
        if (atual.Codigo != 0 || atual.Saida.Trim() != branch)
        {
            throw new FalhaDeOperacaoException($"Não foi possível receber os commits. A branch ativa deixou de ser {branch} durante a busca.");
        }

        var avanco = await ExecutarAsync(raiz, null, prazoDeResposta, CancellationToken.None, "merge", "--ff-only", "--no-edit", referenciaRemota);
        GarantirSucesso(avanco, "receber os commits");
    }

    private async Task<string?> LerConfiguracaoAsync(string raiz, string chave, CancellationToken cancelamento)
    {
        var configuracao = await ExecutarAsync(raiz, cancelamento, "config", "--get", chave);
        return configuracao.Codigo == 0 && configuracao.Saida.Trim() is { Length: > 0 } valor ? valor : null;
    }

    public async Task BuscarAsync(string raiz, CancellationToken cancelamento = default)
    {
        var resultado = await ExecutarAsync(raiz, null, PrazoDoRemoto, cancelamento, "fetch");
        GarantirSucesso(resultado, "buscar os commits do remoto");
    }

    private const string ArquivoGrande = "O arquivo tem mais de 2 MB e não é exibido.";

    private static async Task<string?> LerArquivoAsync(string caminho, CancellationToken cancelamento)
    {
        try
        {
            var informacoes = new FileInfo(caminho);
            if (informacoes.Length > TamanhoMaximoDoArquivoNovo)
            {
                return null;
            }

            return await File.ReadAllTextAsync(caminho, cancelamento);
        }
        catch (Exception falha) when (falha is IOException or UnauthorizedAccessException)
        {
            throw new FalhaDeOperacaoException($"Não foi possível ler {caminho}. {falha.Message}", falha);
        }
    }

    private static string CaminhoNaPasta(string raiz, string caminhoRelativo)
    {
        var pasta = Path.GetFullPath(raiz);
        var caminho = Path.GetFullPath(Path.Combine(pasta, caminhoRelativo));
        var relativo = Path.GetRelativePath(pasta, caminho);
        if (relativo == "." || relativo.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relativo))
        {
            throw new FalhaDeOperacaoException($"{caminhoRelativo} está fora do repositório.");
        }

        return caminho;
    }

    private static string[] Caminhos(IReadOnlyList<AlteracaoNoGit>? alteracoes, bool incluirAnteriores)
    {
        if (alteracoes is null)
        {
            return ["."];
        }

        return alteracoes
            .SelectMany(alteracao => incluirAnteriores && alteracao.CaminhoAnterior is { } anterior ? [anterior, alteracao.Caminho] : new[] { alteracao.Caminho })
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    private static void GarantirSucesso((int Codigo, string Saida, string Erro) resultado, string acao)
    {
        if (resultado.Codigo != 0)
        {
            throw new FalhaDeOperacaoException($"Não foi possível {acao}. {MensagemDoGit.Resumir(resultado.Erro, resultado.Saida)}");
        }
    }
}
