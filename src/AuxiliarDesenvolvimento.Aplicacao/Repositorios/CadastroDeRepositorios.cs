using AuxiliarDesenvolvimento.Aplicacao.Aplicacoes;
using AuxiliarDesenvolvimento.Aplicacao.Builds;
using AuxiliarDesenvolvimento.Aplicacao.Execucoes;

namespace AuxiliarDesenvolvimento.Aplicacao.Repositorios;

public sealed record PropostaDeCadastro(string Raiz, string? NomeDetectado, int TamanhoDoHash, VerificacaoDaOrigem Origem, IReadOnlyList<PropostaDeCadastro>? Membros = null);

public sealed record PreparacaoDoContextPath(Repositorio Repositorio, int TamanhoDoHash);

public sealed class CadastroDeRepositorios(
    IRepositorioStore repositorioStore,
    IGitRepositoryInfo git,
    PublicacaoDoContextPath publicacao)
{
    private readonly SemaphoreSlim acesso = new(1, 1);
    private List<Repositorio> repositorios = [];

    public IReadOnlyList<Repositorio> Repositorios => repositorios;

    public IEnumerable<Repositorio> Principais => repositorios.Where(repositorio => repositorio.IdDoPacote is null);

    public Repositorio? Buscar(Guid id) => repositorios.FirstOrDefault(repositorio => repositorio.Id == id);

    public EspacoDeTrabalho? EspacoDe(Guid id) => Buscar(id) is { } aberto ? EspacoDeTrabalho.De(aberto, Buscar) : null;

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

    public Task<Resultado> DefinirVariaveisDeAmbienteAsync(Guid id, IReadOnlyList<VariavelDeAmbiente> variaveis, CancellationToken cancelamento = default) =>
        ComAcessoExclusivoAsync(async () =>
        {
            if (VariavelDeAmbiente.Validar(variaveis) is { } erro)
            {
                return Resultado.Falha(erro);
            }

            if (Buscar(id) is not { } atual)
            {
                return Resultado.Falha("O repositório não está mais cadastrado.");
            }

            var alterado = atual with { VariaveisDeAmbiente = variaveis.Count == 0 ? null : [.. variaveis] };
            await SalvarAsync([.. repositorios.Select(repositorio => repositorio.Id == id ? alterado : repositorio)], cancelamento);
            return Resultado.Ok(variaveis.Count == 0
                ? $"{atual.NomeOriginal} não tem mais variáveis de ambiente."
                : $"{atual.NomeOriginal} vai executar com {VariavelDeAmbiente.Descrever(variaveis.Count)}.");
        }, cancelamento);

    public Task<bool> CarregarAsync(CancellationToken cancelamento = default) =>
        ComAcessoExclusivoAsync(async () =>
        {
            var carregado = await repositorioStore.CarregarAsync(cancelamento);
            repositorios = NormalizarPacotes(carregado.Repositorios);
            return carregado.RecuperadoDaCopia;
        }, cancelamento);

    public async Task<Resultado<PropostaDeCadastro>> AnalisarPastaAsync(string pasta, CancellationToken cancelamento = default)
    {
        var raizDaPasta = Path.GetFullPath(pasta);
        var internos = await ProcurarRepositoriosInternosAsync(raizDaPasta, cancelamento);
        if (internos.Count > 0)
        {
            return await AnalisarPacoteAsync(raizDaPasta, internos, cancelamento);
        }

        var informacoes = await git.ObterAsync(pasta, cancelamento);
        if (informacoes is null)
        {
            return Resultado<PropostaDeCadastro>.Falha($"A pasta {pasta} não pertence a um repositório Git.");
        }

        if (BuscarPorCaminho(informacoes.Raiz) is { } existente)
        {
            return Resultado<PropostaDeCadastro>.Falha($"Este repositório já está cadastrado como {NomeNoCadastro(existente)}.");
        }

        var proposta = await ProporAsync(informacoes, cancelamento);
        var mensagem = proposta.NomeDetectado is null
            ? "Não foi possível obter o nome original pelo remoto origin. Confirme o nome."
            : $"Nome original detectado: {proposta.NomeDetectado}.";
        return Resultado<PropostaDeCadastro>.Ok(proposta, mensagem);
    }

    public Task<Resultado<Repositorio>> AdicionarPacoteAsync(PropostaDeCadastro proposta, CancellationToken cancelamento = default) =>
        ComAcessoExclusivoAsync(async () =>
        {
            if (proposta.Membros is not { Count: > 0 } propostas || proposta.NomeDetectado is not { } nome)
            {
                return Resultado<Repositorio>.Falha("A pasta não tem repositórios Git para formar um pacote.");
            }

            if (BuscarPacotePorCaminho(proposta.Raiz) is { } pacoteExistente)
            {
                return Resultado<Repositorio>.Falha($"Este pacote já está cadastrado como {pacoteExistente.NomeOriginal}.");
            }

            var idDoPacote = Guid.NewGuid();
            var novos = new List<Repositorio>(repositorios);
            var membros = new List<Guid>();
            foreach (var membro in propostas)
            {
                if (BuscarPorCaminho(membro.Raiz) is { } existente)
                {
                    if (existente.IdDoPacote is not null)
                    {
                        return Resultado<Repositorio>.Falha($"O repositório {existente.NomeOriginal} já pertence ao pacote {NomeNoCadastro(existente)}.");
                    }

                    novos[novos.IndexOf(existente)] = existente with { IdDoPacote = idDoPacote };
                    membros.Add(existente.Id);
                    continue;
                }

                var novo = new Repositorio(Guid.NewGuid(), NomeDoMembro(membro), membro.Raiz, null, ConfiguracaoDeDebug.Padrao, IdDoPacote: idDoPacote);
                novos.Add(novo);
                membros.Add(novo.Id);
            }

            var pacote = new Repositorio(idDoPacote, nome, proposta.Raiz, null, ConfiguracaoDeDebug.Padrao, Membros: membros, IdDoAtivo: membros[0]);
            novos.Add(pacote);
            await SalvarAsync(novos, cancelamento);
            var avisos = propostas.Select(membro => membro.Origem.DescreverAviso()).OfType<string>().Distinct().ToList();
            return Resultado<Repositorio>.Ok(
                pacote,
                Juntar($"Pacote {nome} cadastrado com {DescreverQuantidade(membros.Count)}. Repositório ativo: {NomeDoMembro(propostas[0])}.", avisos.Count == 0 ? null : string.Join(" ", avisos)));
        }, cancelamento);

    public Task<Resultado> DefinirAtivoAsync(Guid idDoPacote, Guid idDoAtivo, CancellationToken cancelamento = default) =>
        ComAcessoExclusivoAsync(async () =>
        {
            if (Buscar(idDoPacote) is not { EhPacote: true } pacote || !pacote.Membros!.Contains(idDoAtivo) || Buscar(idDoAtivo) is not { } ativo)
            {
                return Resultado.Falha("O repositório escolhido não pertence mais ao pacote.");
            }

            if (pacote.IdDoAtivo != idDoAtivo)
            {
                var alterado = pacote with { IdDoAtivo = idDoAtivo };
                await SalvarAsync([.. repositorios.Select(repositorio => repositorio.Id == idDoPacote ? alterado : repositorio)], cancelamento);
            }

            return Resultado.Ok($"Repositório ativo: {ativo.NomeOriginal}. Build, execução, debug e testes vão usar {ativo.NomeOriginal}.");
        }, cancelamento);

    public async Task<Resultado> SincronizarPacoteAsync(Guid idDoPacote, CancellationToken cancelamento = default)
    {
        if (Buscar(idDoPacote) is not { EhPacote: true } pacote || !Directory.Exists(pacote.CaminhoLocal))
        {
            return Resultado.Ok(string.Empty);
        }

        var internos = await ProcurarRepositoriosInternosAsync(pacote.CaminhoLocal, cancelamento);
        var novos = internos.Where(interno => BuscarPorCaminho(interno.Raiz) is null).ToList();
        if (novos.Count == 0)
        {
            return Resultado.Ok(string.Empty);
        }

        var propostas = new List<PropostaDeCadastro>();
        foreach (var interno in novos)
        {
            propostas.Add(await ProporAsync(interno, cancelamento));
        }

        return await ComAcessoExclusivoAsync(async () =>
        {
            if (Buscar(idDoPacote) is not { EhPacote: true } atual)
            {
                return Resultado.Ok(string.Empty);
            }

            var acrescentados = propostas
                .Where(proposta => BuscarPorCaminho(proposta.Raiz) is null)
                .Select(proposta => new Repositorio(Guid.NewGuid(), NomeDoMembro(proposta), proposta.Raiz, null, ConfiguracaoDeDebug.Padrao, IdDoPacote: idDoPacote))
                .ToList();
            if (acrescentados.Count == 0)
            {
                return Resultado.Ok(string.Empty);
            }

            var alterado = atual with { Membros = [.. atual.Membros!, .. acrescentados.Select(membro => membro.Id)] };
            await SalvarAsync([.. repositorios.Select(repositorio => repositorio.Id == idDoPacote ? alterado : repositorio), .. acrescentados], cancelamento);
            var nomes = string.Join(", ", acrescentados.Select(membro => membro.NomeOriginal));
            return Resultado.Ok($"Novos repositórios no pacote {atual.NomeOriginal}: {nomes}.");
        }, cancelamento);
    }

    private async Task<Resultado<PropostaDeCadastro>> AnalisarPacoteAsync(string raiz, IReadOnlyList<InformacoesDoGit> internos, CancellationToken cancelamento)
    {
        if (BuscarPacotePorCaminho(raiz) is { } pacoteExistente)
        {
            return Resultado<PropostaDeCadastro>.Falha($"Este pacote já está cadastrado como {pacoteExistente.NomeOriginal}.");
        }

        var candidatos = new List<InformacoesDoGit>();
        if (await git.ObterAsync(raiz, cancelamento) is { } propria && Caminhos.SaoIguais(propria.Raiz, raiz))
        {
            candidatos.Add(propria);
        }

        candidatos.AddRange(internos);
        var membros = new List<PropostaDeCadastro>();
        foreach (var candidato in candidatos)
        {
            if (BuscarPorCaminho(candidato.Raiz) is { IdDoPacote: not null } emOutroPacote)
            {
                return Resultado<PropostaDeCadastro>.Falha($"O repositório {emOutroPacote.NomeOriginal} já pertence ao pacote {NomeNoCadastro(emOutroPacote)}.");
            }

            membros.Add(await ProporAsync(candidato, cancelamento));
        }

        var nome = Path.GetFileName(raiz.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (!NomeOriginal.EhValido(nome))
        {
            return Resultado<PropostaDeCadastro>.Falha($"A pasta {raiz} não pode ser cadastrada como pacote.");
        }

        var proposta = new PropostaDeCadastro(raiz, nome, membros[0].TamanhoDoHash, membros[0].Origem, membros);
        var nomes = string.Join(", ", membros.Select(NomeDoMembro));
        return Resultado<PropostaDeCadastro>.Ok(proposta, $"A pasta {nome} tem {DescreverQuantidade(membros.Count)}: {nomes}.");
    }

    private async Task<PropostaDeCadastro> ProporAsync(InformacoesDoGit informacoes, CancellationToken cancelamento)
    {
        var origem = LimitesDeCaminho.VerificarOrigem(informacoes.Raiz, await git.ListarArquivosAsync(informacoes.Raiz, cancelamento));
        return new PropostaDeCadastro(informacoes.Raiz, NomeOriginal.ExtrairDoRemoto(informacoes.UrlDoOrigin), informacoes.TamanhoDoHash, origem);
    }

    private async Task<IReadOnlyList<InformacoesDoGit>> ProcurarRepositoriosInternosAsync(string pasta, CancellationToken cancelamento)
    {
        string[] subpastas;
        try
        {
            subpastas = Directory.Exists(pasta) ? Directory.GetDirectories(pasta) : [];
        }
        catch (Exception falha) when (falha is IOException or UnauthorizedAccessException)
        {
            return [];
        }

        var internos = new List<InformacoesDoGit>();
        foreach (var subpasta in subpastas.Order(StringComparer.CurrentCultureIgnoreCase))
        {
            if (Path.GetFileName(subpasta).StartsWith('.') || !Path.Exists(Path.Combine(subpasta, ".git")))
            {
                continue;
            }

            if (await git.ObterAsync(subpasta, cancelamento) is { } informacoes && Caminhos.SaoIguais(informacoes.Raiz, subpasta))
            {
                internos.Add(informacoes);
            }
        }

        return internos;
    }

    private static string NomeDoMembro(PropostaDeCadastro proposta) =>
        proposta.NomeDetectado ?? Path.GetFileName(proposta.Raiz.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

    private static string DescreverQuantidade(int total) => total == 1 ? "1 repositório Git" : $"{total} repositórios Git";

    private string NomeNoCadastro(Repositorio repositorio) =>
        repositorio.IdDoPacote is { } idDoPacote && Buscar(idDoPacote) is { } pacote ? pacote.NomeOriginal : repositorio.NomeOriginal;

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

            var removidos = repositorio.Membros?.Append(id).ToHashSet() ?? [id];
            await SalvarAsync([.. repositorios.Where(candidato => !removidos.Contains(candidato.Id))], cancelamento);
            return Resultado.Ok(repositorio.EhPacote
                ? $"Cadastro do pacote {repositorio.NomeOriginal} e dos seus repositórios removido. Nenhum arquivo foi apagado."
                : $"Cadastro de {repositorio.NomeOriginal} removido. Nenhum arquivo foi apagado.");
        }, cancelamento);

    public IReadOnlyList<Repositorio> CadastrosRemovidosJunto(Guid id) =>
        Buscar(id) is { } repositorio
            ? [.. repositorios.Where(candidato => candidato.Id == id || (repositorio.Membros?.Contains(candidato.Id) ?? false))]
            : [];

    public Task<Resultado> RestaurarAsync(IReadOnlyList<Repositorio> removidos, CancellationToken cancelamento = default) =>
        ComAcessoExclusivoAsync(async () =>
        {
            if (removidos.FirstOrDefault(removido => removido.IdDoPacote is null) is not { } principal)
            {
                return Resultado.Falha("Não há cadastro para restaurar.");
            }

            if (removidos.FirstOrDefault(OcupadoPorOutroCadastro) is { } repetido)
            {
                return Resultado.Falha($"{repetido.NomeOriginal} foi cadastrado de novo depois da remoção, ou o destino do seu ContextPath já é usado por outro cadastro. A remoção não foi desfeita.");
            }

            await SalvarAsync([.. repositorios, .. removidos], cancelamento);
            return Resultado.Ok(principal.EhPacote
                ? $"Cadastro do pacote {principal.NomeOriginal} e dos seus repositórios restaurado."
                : $"Cadastro de {principal.NomeOriginal} restaurado.");
        }, cancelamento);

    private bool OcupadoPorOutroCadastro(Repositorio removido)
    {
        if (Buscar(removido.Id) is not null
            || (removido.EhPacote ? BuscarPacotePorCaminho(removido.CaminhoLocal) : BuscarPorCaminho(removido.CaminhoLocal)) is not null)
        {
            return true;
        }

        return !removido.EhPacote
            && publicacao.DestinoDe(removido) is { Sucesso: true, Valor: { } destino }
            && publicacao.ConflitoComOutrosCadastros(destino, removido.Id, repositorios) is not null;
    }

    public bool HaConflitoAoRestaurar(IReadOnlyList<Repositorio> removidos) => removidos.Any(OcupadoPorOutroCadastro);

    public Task<Resultado<Repositorio>> LocalizarAsync(Guid id, string pasta, CancellationToken cancelamento = default) =>
        ComAcessoExclusivoAsync(async () =>
        {
            if (Buscar(id) is not { } atual)
            {
                return Resultado<Repositorio>.Falha("O repositório não está mais cadastrado.");
            }

            if (atual.EhPacote)
            {
                return Resultado<Repositorio>.Falha($"Para trocar a pasta do pacote {atual.NomeOriginal}, remova o cadastro e cadastre a nova pasta.");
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

    private static List<Repositorio> NormalizarPacotes(IReadOnlyList<Repositorio> carregados)
    {
        var unicos = carregados.DistinctBy(repositorio => repositorio.Id).ToList();
        var porId = unicos.ToDictionary(repositorio => repositorio.Id);
        var pacotes = unicos.Where(repositorio => repositorio.EhPacote).ToDictionary(pacote => pacote.Id);
        return [.. unicos.Select(repositorio =>
        {
            if (repositorio.EhPacote)
            {
                var membros = repositorio.Membros!
                    .Where(id => porId.TryGetValue(id, out var membro)
                        && !membro.EhPacote
                        && membro.IdDoPacote == repositorio.Id
                        && Caminhos.ContemOuCoincide(repositorio.CaminhoLocal, membro.CaminhoLocal))
                    .ToList();
                return membros.Count == 0
                    ? repositorio with { Membros = null, IdDoAtivo = null }
                    : repositorio with { Membros = membros, IdDoAtivo = repositorio.IdDoAtivo is { } ativo && membros.Contains(ativo) ? ativo : membros[0] };
            }

            return repositorio.IdDoPacote is { } idDoPacote
                && !(pacotes.TryGetValue(idDoPacote, out var pacote)
                    && pacote.Membros!.Contains(repositorio.Id)
                    && Caminhos.ContemOuCoincide(pacote.CaminhoLocal, repositorio.CaminhoLocal))
                ? repositorio with { IdDoPacote = null }
                : repositorio;
        })];
    }

    private Repositorio? BuscarPorCaminho(string caminho) =>
        repositorios.FirstOrDefault(repositorio => !repositorio.EhPacote && Caminhos.SaoIguais(repositorio.CaminhoLocal, caminho));

    private Repositorio? BuscarPacotePorCaminho(string caminho) =>
        repositorios.FirstOrDefault(repositorio => repositorio.EhPacote && Caminhos.SaoIguais(repositorio.CaminhoLocal, caminho));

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
