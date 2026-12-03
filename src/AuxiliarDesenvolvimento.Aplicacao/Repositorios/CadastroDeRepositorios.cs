using AuxiliarDesenvolvimento.Aplicacao.Builds;

namespace AuxiliarDesenvolvimento.Aplicacao.Repositorios;

public sealed record PropostaDeCadastro(string Raiz, string? NomeDetectado, int TamanhoDoHash, VerificacaoDaOrigem Origem);

public sealed class CadastroDeRepositorios(
    IRepositorioStore repositorioStore,
    IGitRepositoryInfo git,
    PublicacaoDoContextPath publicacao)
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

    public Task<bool> CarregarAsync(CancellationToken cancelamento = default) =>
        ComAcessoExclusivoAsync(async () =>
        {
            var carregado = await repositorioStore.CarregarAsync(cancelamento);
            repositorios = [.. carregado.Repositorios];
            return carregado.RecuperadoDaCopia;
        }, cancelamento);

    public async Task<Resultado<PropostaDeCadastro>> AnalisarPastaAsync(string pasta, CancellationToken cancelamento = default)
    {
        if (publicacao.PastaDoOneDrive is null)
        {
            return Resultado<PropostaDeCadastro>.Falha(PublicacaoDoContextPath.OneDriveNaoEncontrado);
        }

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

    public Resultado<string> CalcularDestino(PropostaDeCadastro proposta, string nomeOriginal)
    {
        var calculado = publicacao.DestinoDe(nomeOriginal, proposta.Raiz);
        if (!calculado.Sucesso)
        {
            return calculado;
        }

        var destino = calculado.Valor!;

        if (LimitesDeCaminho.ValidarDestino(destino, proposta.TamanhoDoHash) is { } erro)
        {
            return Resultado<string>.Falha(erro, destino);
        }

        if (repositorios.FirstOrDefault(repositorio => string.Equals(repositorio.NomeOriginal, nomeOriginal, StringComparison.OrdinalIgnoreCase)) is { } conflito)
        {
            return Resultado<string>.Falha($"O repositório {conflito.NomeOriginal} já usa o destino {destino}.", destino);
        }

        return Resultado<string>.Ok(destino, destino);
    }

    public Task<Resultado<Repositorio>> AdicionarAsync(
        PropostaDeCadastro proposta,
        string nomeOriginal,
        CancellationToken cancelamento = default) =>
        ComAcessoExclusivoAsync(async () =>
        {
            if (BuscarPorCaminho(proposta.Raiz) is { } existente)
            {
                return Resultado<Repositorio>.Falha($"Este repositório já está cadastrado como {existente.NomeOriginal}.");
            }

            var destino = CalcularDestino(proposta, nomeOriginal);
            if (!destino.Sucesso)
            {
                return Resultado<Repositorio>.Falha(destino.Mensagem);
            }

            var repositorio = new Repositorio(Guid.NewGuid(), nomeOriginal, proposta.Raiz, null, ConfiguracaoDeDebug.Padrao);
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
