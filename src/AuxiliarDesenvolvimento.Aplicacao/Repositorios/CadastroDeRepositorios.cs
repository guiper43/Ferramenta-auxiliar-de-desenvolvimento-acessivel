namespace AuxiliarDesenvolvimento.Aplicacao.Repositorios;

public sealed record PropostaDeCadastro(string Raiz, string? NomeDetectado, int TamanhoDoHash, VerificacaoDaOrigem Origem);

public sealed class CadastroDeRepositorios(
    IRepositorioStore repositorioStore,
    IConfiguracoesStore configuracoesStore,
    IGitRepositoryInfo git,
    PublicacaoDoContextPath publicacao)
{
    private List<Repositorio> repositorios = [];
    private ConfiguracoesDaAplicacao configuracoes = ConfiguracoesDaAplicacao.Vazia;

    public IReadOnlyList<Repositorio> Repositorios => repositorios;

    public string? CaminhoDoScriptDeSincronizacao => configuracoes.CaminhoDoScriptDeSincronizacao;

    public Repositorio? Buscar(Guid id) => repositorios.FirstOrDefault(repositorio => repositorio.Id == id);

    public async Task<Resultado> AlterarComandoDeBuildAsync(Guid id, string? comando, CancellationToken cancelamento = default)
    {
        if (Buscar(id) is not { } atual)
        {
            return Resultado.Falha("O repositório não está mais cadastrado.");
        }

        var comandoAjustado = string.IsNullOrWhiteSpace(comando) ? null : comando.Trim();
        var alterado = atual with { ComandoDeBuild = comandoAjustado };
        await SalvarAsync([.. repositorios.Select(repositorio => repositorio.Id == id ? alterado : repositorio)], cancelamento);
        return Resultado.Ok(comandoAjustado is null
            ? $"Comando de build de {atual.NomeOriginal} removido."
            : $"Comando de build de {atual.NomeOriginal} definido como {comandoAjustado}.");
    }

    public async Task<Resultado> AlterarScriptDeSincronizacaoAsync(string caminho, CancellationToken cancelamento = default)
    {
        var completo = Path.GetFullPath(caminho);
        if (!File.Exists(completo) || !string.Equals(Path.GetExtension(completo), ".ps1", StringComparison.OrdinalIgnoreCase))
        {
            return Resultado.Falha("Escolha um arquivo .ps1 existente como script de sincronização.");
        }

        var novasConfiguracoes = configuracoes with { CaminhoDoScriptDeSincronizacao = completo };
        await configuracoesStore.SalvarAsync(novasConfiguracoes, cancelamento);
        configuracoes = novasConfiguracoes;
        return Resultado.Ok($"Script de sincronização definido como {completo}.");
    }

    public async Task<bool> CarregarAsync(CancellationToken cancelamento = default)
    {
        configuracoes = await configuracoesStore.CarregarAsync(cancelamento);
        var carregado = await repositorioStore.CarregarAsync(cancelamento);
        repositorios = [.. carregado.Repositorios];
        return carregado.RecuperadoDaCopia;
    }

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
        if (!NomeOriginal.EhValido(nomeOriginal))
        {
            return Resultado<string>.Falha("Digite um nome original que possa ser usado como nome de pasta.");
        }

        if (publicacao.DestinoDe(nomeOriginal) is not { Sucesso: true, Valor: { } destino })
        {
            return Resultado<string>.Falha(PublicacaoDoContextPath.OneDriveNaoEncontrado);
        }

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

    public async Task<Resultado<Repositorio>> AdicionarAsync(
        PropostaDeCadastro proposta,
        string nomeOriginal,
        CancellationToken cancelamento = default)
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
    }

    public async Task<Resultado> RemoverAsync(Guid id, CancellationToken cancelamento = default)
    {
        if (Buscar(id) is not { } repositorio)
        {
            return Resultado.Falha("O repositório não está mais cadastrado.");
        }

        await SalvarAsync([.. repositorios.Where(candidato => candidato.Id != id)], cancelamento);
        return Resultado.Ok($"Cadastro de {repositorio.NomeOriginal} removido. Nenhum arquivo foi apagado.");
    }

    public async Task<Resultado<Repositorio>> LocalizarAsync(Guid id, string pasta, CancellationToken cancelamento = default)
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
    }

    private Repositorio? BuscarPorCaminho(string caminho) =>
        repositorios.FirstOrDefault(repositorio => Caminhos.SaoIguais(repositorio.CaminhoLocal, caminho));

    private async Task SalvarAsync(List<Repositorio> novosRepositorios, CancellationToken cancelamento)
    {
        await repositorioStore.SalvarAsync(novosRepositorios, cancelamento);
        repositorios = novosRepositorios;
    }

    private static string Juntar(string mensagem, string? complemento) =>
        complemento is null ? mensagem : $"{mensagem} {complemento}";
}
