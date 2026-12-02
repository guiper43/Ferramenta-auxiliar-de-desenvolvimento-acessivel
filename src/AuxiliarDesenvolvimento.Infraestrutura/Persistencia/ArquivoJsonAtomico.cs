using System.Text.Json;
using AuxiliarDesenvolvimento.Aplicacao;

namespace AuxiliarDesenvolvimento.Infraestrutura.Persistencia;

public sealed record LeituraDeArquivo<T>(T? Dados, bool RecuperadoDaCopia);

public sealed class ArquivoJsonAtomico<T>(string caminho, Action<T>? validar = null) where T : class
{
    private static readonly JsonSerializerOptions Opcoes = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        RespectNullableAnnotations = true,
    };

    private readonly SemaphoreSlim gravacao = new(1, 1);

    public string Caminho { get; } = caminho;

    public string CaminhoDaCopia => Caminho + ".bak";

    public async Task<LeituraDeArquivo<T>> LerAsync(CancellationToken cancelamento)
    {
        var nome = Path.GetFileName(Caminho);
        if (!File.Exists(Caminho))
        {
            return File.Exists(CaminhoDaCopia)
                ? new LeituraDeArquivo<T>(await LerCopiaAsync(nome, cancelamento), true)
                : new LeituraDeArquivo<T>(null, false);
        }

        try
        {
            return new LeituraDeArquivo<T>(await DesserializarAsync(Caminho, cancelamento), false);
        }
        catch (JsonException) when (File.Exists(CaminhoDaCopia))
        {
            return new LeituraDeArquivo<T>(await LerCopiaAsync(nome, cancelamento), true);
        }
        catch (JsonException excecao)
        {
            throw new FalhaDeOperacaoException($"O arquivo {nome} está corrompido e não há cópia de recuperação.", excecao);
        }
        catch (IOException excecao)
        {
            throw new FalhaDeOperacaoException($"Não foi possível ler o arquivo {nome}: {excecao.Message}", excecao);
        }
        catch (UnauthorizedAccessException excecao)
        {
            throw new FalhaDeOperacaoException($"Sem permissão para ler o arquivo {nome}.", excecao);
        }
    }

    public async Task GravarAsync(T dados, CancellationToken cancelamento)
    {
        var nome = Path.GetFileName(Caminho);
        var temporario = $"{Caminho}.{Guid.NewGuid():N}.tmp";
        await gravacao.WaitAsync(cancelamento);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Caminho)!);
            await using (var fluxo = File.Create(temporario))
            {
                await JsonSerializer.SerializeAsync(fluxo, dados, Opcoes, cancelamento);
            }

            await DesserializarAsync(temporario, cancelamento);
            await SubstituirAsync(temporario, cancelamento);
        }
        catch (IOException excecao)
        {
            throw new FalhaDeOperacaoException($"Não foi possível gravar o arquivo {nome}: {excecao.Message}", excecao);
        }
        catch (UnauthorizedAccessException excecao)
        {
            throw new FalhaDeOperacaoException($"Sem permissão para gravar o arquivo {nome}.", excecao);
        }
        finally
        {
            try
            {
                File.Delete(temporario);
            }
            catch (Exception excecao) when (excecao is IOException or UnauthorizedAccessException)
            {
            }
            finally
            {
                gravacao.Release();
            }
        }
    }

    private async Task SubstituirAsync(string temporario, CancellationToken cancelamento)
    {
        const int tentativas = 5;
        for (var tentativa = 1; ; tentativa++)
        {
            try
            {
                if (File.Exists(Caminho))
                {
                    var atual = await LerAsync(cancelamento);
                    File.Replace(temporario, Caminho, atual.RecuperadoDaCopia ? null : CaminhoDaCopia);
                }
                else
                {
                    File.Move(temporario, Caminho);
                }

                return;
            }
            catch (IOException) when (tentativa < tentativas && File.Exists(temporario))
            {
                await Task.Delay(50 * tentativa, cancelamento);
            }
        }
    }

    private async Task<T> LerCopiaAsync(string nome, CancellationToken cancelamento)
    {
        try
        {
            return await DesserializarAsync(CaminhoDaCopia, cancelamento);
        }
        catch (JsonException excecao)
        {
            throw new FalhaDeOperacaoException($"O arquivo {nome} e a cópia de recuperação estão corrompidos.", excecao);
        }
        catch (IOException excecao)
        {
            throw new FalhaDeOperacaoException($"Não foi possível ler a cópia de recuperação de {nome}: {excecao.Message}", excecao);
        }
        catch (UnauthorizedAccessException excecao)
        {
            throw new FalhaDeOperacaoException($"Sem permissão para ler a cópia de recuperação de {nome}.", excecao);
        }
    }

    private async Task<T> DesserializarAsync(string caminhoDoArquivo, CancellationToken cancelamento)
    {
        await using var fluxo = new FileStream(
            caminhoDoArquivo, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 4096, FileOptions.Asynchronous);
        var dados = await JsonSerializer.DeserializeAsync<T>(fluxo, Opcoes, cancelamento)
            ?? throw new JsonException("Conteúdo vazio.");
        validar?.Invoke(dados);
        return dados;
    }
}
