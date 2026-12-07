using AuxiliarDesenvolvimento.Aplicacao.Aplicacoes;
using AuxiliarDesenvolvimento.Aplicacao.Builds;
using AuxiliarDesenvolvimento.Aplicacao.Execucoes;

namespace AuxiliarDesenvolvimento.Aplicacao.Repositorios;

public sealed record PropostaDeCadastro(string Raiz, string? NomeDetectado, int TamanhoDoHash, VerificacaoDaOrigem Origem);

public sealed record PreparacaoDoContextPath(Repositorio Repositorio, int TamanhoDoHash);

public sealed class CadastroDeRepositorios(
    IRepositorioStore repositorioStore,
    IGitRepositoryInfo git,
    PublicacaoDoContextPath publicacao,
    ICaminhosFisicos caminhosFisicos)
{
    private readonly SemaphoreSlim acesso = new(1, 1);
    private List<Repositorio> repositorios = [];

    public IReadOnlyList<Repositorio> Repositorios => repositorios;

    public Repositorio? Buscar(Guid id) => repositorios.FirstOrDefault(repositorio => repositorio.Id == id);

    public Task<Resultado> AlterarFerramentaDeBuildAsync(Guid id, FerramentaDeBuild ferramenta, CancellationToken cancelamento = default) =>
        ComAcessoExclusivoAsync(async () =>
        {
            if (Buscar(id) is not { } atual)
            {
                return Resultado.Falha("O repositório não está mais cadastrado.");
            }

            var alterado = atual with { FerramentaDeBuild = ferramenta };
            await SalvarAsync([.. repositorios.Select(repositorio => repositorio.Id == id ? alterado : repositorio)], cancelamento);
            return Resultado.Ok($"{atual.NomeOriginal} vai usar {ferramenta}, com o {ComandosDeBuild.Wrapper(ferramenta)}.");
        }, cancelamento);

    public Task<Resultado> AlterarPastaDeLogsAsync(Guid id, string pasta, CancellationToken cancelamento = default) =>
        ComAcessoExclusivoAsync(async () =>
        {
            if (Buscar(id) is not { } atual)
            {
                return Resultado.Falha("O repositório não está mais cadastrado.");
            }

            if (!Path.IsPathFullyQualified(pasta))
            {
                return Resultado.Falha("Escolha uma pasta de logs com o caminho completo.");
            }

            if (await Task.Run(() => LogDeBuild.RecusaDaPastaDeLogs(atual.CaminhoLocal, pasta, caminhosFisicos), cancelamento) is { } recusa)
            {
                return Resultado.Falha($"Escolha outra pasta de logs, fora de {atual.NomeOriginal}: {recusa} O último log já fica no repositório, em {LogDeBuild.UltimoNoRepositorio}.");
            }

            var outros = repositorios.Where(repositorio => repositorio.Id != id).ToList();
            if (await Task.Run(() => outros.FirstOrDefault(outro => LogDeBuild.FicaDentroDoRepositorio(outro.CaminhoLocal, pasta, caminhosFisicos) == true), cancelamento) is { } dono)
            {
                return Resultado.Falha($"Escolha outra pasta de logs, fora de {dono.NomeOriginal}: os arquivos do histórico entrariam no Git e na sincronização desse repositório.");
            }

            var alterado = atual with { PastaDeLogs = Path.GetFullPath(pasta) };
            await SalvarAsync([.. repositorios.Select(repositorio => repositorio.Id == id ? alterado : repositorio)], cancelamento);
            return Resultado.Ok($"O histórico dos logs de build de {atual.NomeOriginal} vai ficar em {alterado.PastaDeLogs}.");
        }, cancelamento);

    public Task<Resultado> AlterarPortaDeDebugAsync(Guid id, int porta, CancellationToken cancelamento = default) =>
        ComAcessoExclusivoAsync(async () =>
        {
            if (porta is < 1 or > 65535)
            {
                return Resultado.Falha("A porta de debug precisa estar entre 1 e 65535.");
            }

            if (Buscar(id) is not { } atual)
            {
                return Resultado.Falha("O repositório não está mais cadastrado.");
            }

            if (atual.ConfiguracaoDeDebug.Porta == porta)
            {
                return Resultado.Ok($"{atual.NomeOriginal} já usa a porta {porta}.");
            }

            var alterado = atual with { ConfiguracaoDeDebug = new ConfiguracaoDeDebug(porta) };
            await SalvarAsync([.. repositorios.Select(repositorio => repositorio.Id == id ? alterado : repositorio)], cancelamento);
            return Resultado.Ok($"{atual.NomeOriginal} vai usar a porta de debug {porta}.");
        }, cancelamento);

    public Task<Resultado> AlterarPerfilDoSpringAsync(Guid id, string? perfil, CancellationToken cancelamento = default) =>
        ComAcessoExclusivoAsync(async () =>
        {
            if (perfil is not null && !DetectorDePerfis.NomeValido(perfil))
            {
                return Resultado.Falha($"O perfil {perfil} tem caracteres não aceitos.");
            }

            if (Buscar(id) is not { } atual)
            {
                return Resultado.Falha("O repositório não está mais cadastrado.");
            }

            var descricao = ComandosDaAplicacao.DescreverPerfil(perfil);
            if (atual.PerfilDoSpring == perfil)
            {
                return Resultado.Ok($"{atual.NomeOriginal} já usa {descricao}.");
            }

            var alterado = atual with { PerfilDoSpring = perfil };
            await SalvarAsync([.. repositorios.Select(repositorio => repositorio.Id == id ? alterado : repositorio)], cancelamento);
            return Resultado.Ok($"{atual.NomeOriginal} vai executar com {descricao}.");
        }, cancelamento);

    public Task<bool> CarregarAsync(CancellationToken cancelamento = default) =>
        ComAcessoExclusivoAsync(async () =>
        {
            var carregado = await repositorioStore.CarregarAsync(cancelamento);
            repositorios = [.. carregado.Repositorios];
            return carregado.RecuperadoDaCopia;
        }, cancelamento);

    public async Task<Resultado<PropostaDeCadastro>> AnalisarPastaAsync(string pasta, CancellationToken cancelamento = default)
    {
        var informacoes = await git.ObterAsync(pasta, cancelamento);
        if (informacoes is null)
        {
            return Resultado<PropostaDeCadastro>.Falha($"A pasta {pasta} não pertence a um repositório Git.");
        }

        if (BuscarPorCaminho(informacoes.Raiz) is { } existente)
        {
            return Resultado<PropostaDeCadastro>.Falha($"Este repositório já está cadastrado como {existente.NomeOriginal}.");
        }

        var origem = LimitesDeCaminho.VerificarOrigem(informacoes.Raiz, await git.ListarArquivosAsync(informacoes.Raiz, cancelamento));
        var nomeDetectado = NomeOriginal.ExtrairDoRemoto(informacoes.UrlDoOrigin);
        var mensagem = nomeDetectado is null
            ? "Não foi possível obter o nome original pelo remoto origin. Confirme o nome."
            : $"Nome original detectado: {nomeDetectado}.";
        return Resultado<PropostaDeCadastro>.Ok(
            new PropostaDeCadastro(informacoes.Raiz, nomeDetectado, informacoes.TamanhoDoHash, origem),
            mensagem);
    }

    public Resultado<string> CalcularDestino(PropostaDeCadastro proposta, string nomeOriginal, string? caminhoExistente = null) =>
        AvaliarDestino(nomeOriginal, proposta.Raiz, proposta.TamanhoDoHash, caminhoExistente, null);

    public Resultado<string> CalcularDestino(PreparacaoDoContextPath preparacao, string? caminhoExistente) =>
        AvaliarDestino(
            preparacao.Repositorio.NomeOriginal,
            preparacao.Repositorio.CaminhoLocal,
            preparacao.TamanhoDoHash,
            caminhoExistente,
            preparacao.Repositorio.Id);

    public async Task<Resultado<PreparacaoDoContextPath>> PrepararContextPathAsync(Guid id, CancellationToken cancelamento = default)
    {
        if (Buscar(id) is not { } repositorio)
        {
            return Resultado<PreparacaoDoContextPath>.Falha("O repositório não está mais cadastrado.");
        }

        var informacoes = await git.ObterAsync(repositorio.CaminhoLocal, cancelamento);
        if (informacoes is null || !Caminhos.SaoIguais(informacoes.Raiz, repositorio.CaminhoLocal))
        {
            return Resultado<PreparacaoDoContextPath>.Falha(
                $"A pasta {repositorio.CaminhoLocal} de {repositorio.NomeOriginal} não foi encontrada como raiz de um repositório Git. Use Localizar repositório antes de configurar o ContextPath.");
        }

        return Resultado<PreparacaoDoContextPath>.Ok(new PreparacaoDoContextPath(repositorio, informacoes.TamanhoDoHash), string.Empty);
    }

    public Task<Resultado> ConfigurarContextPathAsync(
        PreparacaoDoContextPath preparacao,
        string? caminhoExistente,
        CancellationToken cancelamento = default) =>
        ComAcessoExclusivoAsync(async () =>
        {
            if (Buscar(preparacao.Repositorio.Id) is not { } atual)
            {
                return Resultado.Falha("O repositório não está mais cadastrado.");
            }

            var destino = await Task.Run(
                () => AvaliarDestino(atual.NomeOriginal, atual.CaminhoLocal, preparacao.TamanhoDoHash, caminhoExistente, atual.Id),
                cancelamento);
            if (!destino.Sucesso)
            {
                return Resultado.Falha(destino.Mensagem);
            }

            var alterado = atual with { CaminhoDoContextPath = caminhoExistente is null ? null : destino.Valor };
            await SalvarAsync([.. repositorios.Select(repositorio => repositorio.Id == atual.Id ? alterado : repositorio)], cancelamento);
            return Resultado.Ok(caminhoExistente is null
                ? $"{atual.NomeOriginal} vai publicar o ContextPath no destino automático {destino.Valor}."
                : $"{atual.NomeOriginal} vai publicar no ContextPath existente {destino.Valor}.");
        }, cancelamento);

    public Task<Resultado<Repositorio>> AdicionarAsync(
        PropostaDeCadastro proposta,
        string nomeOriginal,
        string? caminhoExistente = null,
        CancellationToken cancelamento = default) =>
        ComAcessoExclusivoAsync(async () =>
        {
            if (BuscarPorCaminho(proposta.Raiz) is { } existente)
            {
                return Resultado<Repositorio>.Falha($"Este repositório já está cadastrado como {existente.NomeOriginal}.");
            }

            var destino = await Task.Run(() => CalcularDestino(proposta, nomeOriginal, caminhoExistente), cancelamento);
            if (!destino.Sucesso)
            {
                return Resultado<Repositorio>.Falha(destino.Mensagem);
            }

            var repositorio = new Repositorio(
                Guid.NewGuid(),
                nomeOriginal,
                proposta.Raiz,
                null,
                ConfiguracaoDeDebug.Padrao,
                caminhoExistente is null ? null : destino.Valor);
            await SalvarAsync([.. repositorios, repositorio], cancelamento);
            return Resultado<Repositorio>.Ok(
                repositorio,
                Juntar($"Repositório {nomeOriginal} cadastrado.", proposta.Origem.DescreverAviso()));
        }, cancelamento);

    public Task<Resultado> RemoverAsync(Guid id, CancellationToken cancelamento = default) =>
        ComAcessoExclusivoAsync(async () =>
        {
            if (Buscar(id) is not { } repositorio)
            {
                return Resultado.Falha("O repositório não está mais cadastrado.");
            }

            await SalvarAsync([.. repositorios.Where(candidato => candidato.Id != id)], cancelamento);
            return Resultado.Ok($"Cadastro de {repositorio.NomeOriginal} removido. Nenhum arquivo foi apagado.");
        }, cancelamento);

    public Task<Resultado<Repositorio>> LocalizarAsync(Guid id, string pasta, CancellationToken cancelamento = default) =>
        ComAcessoExclusivoAsync(async () =>
        {
            if (Buscar(id) is not { } atual)
            {
                return Resultado<Repositorio>.Falha("O repositório não está mais cadastrado.");
            }

            var informacoes = await git.ObterAsync(pasta, cancelamento);
            if (informacoes is null)
            {
                return Resultado<Repositorio>.Falha($"A pasta {pasta} não pertence a um repositório Git.");
            }

            if (BuscarPorCaminho(informacoes.Raiz) is { } outro && outro.Id != id)
            {
                return Resultado<Repositorio>.Falha($"Esta pasta já está cadastrada como {outro.NomeOriginal}.");
            }

            var nomeDoRemoto = NomeOriginal.ExtrairDoRemoto(informacoes.UrlDoOrigin);
            if (nomeDoRemoto is not null && !string.Equals(nomeDoRemoto, atual.NomeOriginal, StringComparison.OrdinalIgnoreCase))
            {
                return Resultado<Repositorio>.Falha($"A pasta escolhida é do repositório {nomeDoRemoto}, e não de {atual.NomeOriginal}.");
            }

            var origem = LimitesDeCaminho.VerificarOrigem(informacoes.Raiz, await git.ListarArquivosAsync(informacoes.Raiz, cancelamento));
            var localizado = atual with { CaminhoLocal = informacoes.Raiz };
            await SalvarAsync([.. repositorios.Select(repositorio => repositorio.Id == id ? localizado : repositorio)], cancelamento);
            return Resultado<Repositorio>.Ok(
                localizado,
                Juntar($"Repositório {atual.NomeOriginal} localizado em {informacoes.Raiz}.", origem.DescreverAviso()));
        }, cancelamento);

    private Resultado<string> AvaliarDestino(string nomeOriginal, string raiz, int tamanhoDoHash, string? caminhoExistente, Guid? idAtual)
    {
        var calculado = publicacao.DestinoDe(nomeOriginal, raiz, caminhoExistente);
        if (!calculado.Sucesso)
        {
            return calculado;
        }

        var destino = calculado.Valor!;
        if (LimitesDeCaminho.ValidarDestino(destino, tamanhoDoHash, caminhoExistente is not null) is { } erro)
        {
            return Resultado<string>.Falha(erro, destino);
        }

        if (publicacao.ConflitoComOutrosCadastros(destino, idAtual, repositorios) is { } conflito)
        {
            return Resultado<string>.Falha(conflito, destino);
        }

        if (AssociacaoDoContextPath.Verificar(destino, raiz) is { } associacao)
        {
            return Resultado<string>.Falha(associacao, destino);
        }

        return Resultado<string>.Ok(destino, destino);
    }

    private Repositorio? BuscarPorCaminho(string caminho) =>
        repositorios.FirstOrDefault(repositorio => Caminhos.SaoIguais(repositorio.CaminhoLocal, caminho));

    private async Task SalvarAsync(List<Repositorio> novosRepositorios, CancellationToken cancelamento)
    {
        await repositorioStore.SalvarAsync(novosRepositorios, cancelamento);
        repositorios = novosRepositorios;
    }

    private async Task<T> ComAcessoExclusivoAsync<T>(Func<Task<T>> operacao, CancellationToken cancelamento)
    {
        await acesso.WaitAsync(cancelamento);
        try
        {
            return await operacao();
        }
        finally
        {
            acesso.Release();
        }
    }

    private static string Juntar(string mensagem, string? complemento) =>
        complemento is null ? mensagem : $"{mensagem} {complemento}";
}
