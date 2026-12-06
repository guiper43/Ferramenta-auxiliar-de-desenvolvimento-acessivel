using System.Globalization;
using System.Text;
using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao.Execucoes;

public static class LogDeBuild
{
    public const string UltimoNoRepositorio = @"copilot-build-evidence\latest-gradle-build.txt";
    public const long LimiteNoRepositorio = 16 * 1024 * 1024;
    private const int LimiteDoResultadoNoRepositorio = 4000;
    private const string AvisoDeLinhaCortada = "[início da linha omitido] ";
    private const int LimiteDeNomesNoHistorico = 1000;
    private const int LimiteDoNomeDoRepositorioNoHistorico = 100;
    private const string FormatoDoHorario = "yyyy-MM-dd HH:mm:ss zzz";
    private static readonly UTF8Encoding Utf8SemBom = new(false);

    public static string NomeNoHistorico(string nomeDoRepositorio, DateTimeOffset inicio, int numero)
    {
        var nomeCurto = nomeDoRepositorio.Length > LimiteDoNomeDoRepositorioNoHistorico
            ? nomeDoRepositorio[..LimiteDoNomeDoRepositorioNoHistorico].TrimEnd(' ', '.')
            : nomeDoRepositorio;
        var nome = $"{inicio.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture)}-{nomeCurto}";
        return numero == 1 ? $"{nome}.txt" : $"{nome}-{numero}.txt";
    }

    public static string? RecusaDaPastaDeLogs(string raiz, string pasta, ICaminhosFisicos caminhosFisicos) =>
        FicaDentroDoRepositorio(raiz, pasta, caminhosFisicos) switch
        {
            true => "a pasta fica dentro do repositório.",
            null => "não foi possível confirmar onde a pasta e o repositório ficam fisicamente.",
            false => null,
        };

    public static bool? FicaDentroDoRepositorio(string raiz, string pasta, ICaminhosFisicos caminhosFisicos)
    {
        if (Caminhos.ContemOuCoincide(raiz, pasta))
        {
            return true;
        }

        if (caminhosFisicos.Resolver(raiz) is not { } raizFisica || caminhosFisicos.Resolver(pasta) is not { } pastaFisica)
        {
            return null;
        }

        return Caminhos.ContemOuCoincide(raizFisica, pastaFisica);
    }

    public static string ConteudoNoRepositorio(Execucao execucao, string raiz, long limiteDeBytes = LimiteNoRepositorio)
    {
        var linhas = execucao.Linhas;
        var cabecalho = Cabecalho(execucao, raiz, execucao.Resumo.MensagemFinal);
        var disponivelComOResultadoCompleto = limiteDeBytes - Utf8SemBom.GetByteCount(cabecalho);
        if (disponivelComOResultadoCompleto < 0 || PrimeiraLinhaQueCabe(linhas, disponivelComOResultadoCompleto) > 0)
        {
            cabecalho = Cabecalho(execucao, raiz, Encurtar(execucao.Resumo.MensagemFinal));
        }

        var texto = new StringBuilder(cabecalho);
        var disponivel = limiteDeBytes - Utf8SemBom.GetByteCount(cabecalho);
        var primeira = PrimeiraLinhaQueCabe(linhas, disponivel);
        string? finalDaUltimaLinha = null;
        if (primeira > 0)
        {
            var semOAviso = disponivel - Utf8SemBom.GetByteCount(AvisoDeOmissao(linhas.Count)) - Environment.NewLine.Length;
            primeira = PrimeiraLinhaQueCabe(linhas, semOAviso);
            if (primeira == linhas.Count)
            {
                primeira--;
                finalDaUltimaLinha = FinalQueCabe(linhas[primeira], semOAviso);
            }
        }

        if (primeira > 0)
        {
            texto.AppendLine(AvisoDeOmissao(primeira));
        }

        if (finalDaUltimaLinha is not null)
        {
            texto.Append(PrefixoDe(linhas[primeira])).Append(AvisoDeLinhaCortada).AppendLine(finalDaUltimaLinha);
            return texto.ToString();
        }

        for (var indice = primeira; indice < linhas.Count; indice++)
        {
            texto.Append(PrefixoDe(linhas[indice])).AppendLine(linhas[indice].Texto);
        }

        return texto.ToString();
    }

    private static string FinalQueCabe(LinhaDeSaida linha, long disponivel)
    {
        var bytesDoTexto = disponivel - Utf8SemBom.GetByteCount(PrefixoDe(linha)) - Utf8SemBom.GetByteCount(AvisoDeLinhaCortada) - Environment.NewLine.Length;
        var texto = linha.Texto;
        var inicio = texto.Length;
        var usados = 0L;
        while (inicio > 0)
        {
            var caracteres = inicio > 1 && char.IsLowSurrogate(texto[inicio - 1]) && char.IsHighSurrogate(texto[inicio - 2]) ? 2 : 1;
            var tamanho = Utf8SemBom.GetByteCount(texto.AsSpan(inicio - caracteres, caracteres));
            if (usados + tamanho > bytesDoTexto)
            {
                break;
            }

            usados += tamanho;
            inicio -= caracteres;
        }

        return texto[inicio..];
    }

    private static int PrimeiraLinhaQueCabe(IReadOnlyList<LinhaDeSaida> linhas, long disponivel)
    {
        var primeira = linhas.Count;
        var usados = 0L;
        while (primeira > 0)
        {
            var linha = linhas[primeira - 1];
            var tamanho = (long)Utf8SemBom.GetByteCount(PrefixoDe(linha)) + Utf8SemBom.GetByteCount(linha.Texto) + Environment.NewLine.Length;
            if (usados + tamanho > disponivel)
            {
                break;
            }

            usados += tamanho;
            primeira--;
        }

        return primeira;
    }

    private static string AvisoDeOmissao(int linhasOmitidas) =>
        $"[{linhasOmitidas} linha(s) inicial(is) omitida(s) para o arquivo caber no limite do script de sincronização.]";

    private static string Encurtar(string resultado) =>
        resultado.Length > LimiteDoResultadoNoRepositorio
            ? $"{resultado[..LimiteDoResultadoNoRepositorio]} [resultado encurtado]"
            : resultado;

    private static string Cabecalho(Execucao execucao, string raiz, string resultado)
    {
        var texto = new StringBuilder();
        texto.AppendLine("Log de build da FADDA");
        texto.AppendLine($"Repositório: {execucao.NomeDoRepositorio}");
        texto.AppendLine($"Pasta: {raiz}");
        texto.AppendLine($"Ação: {execucao.Descricao}");
        texto.AppendLine($"Comando: {execucao.Comando}");
        texto.AppendLine($"Início: {execucao.Inicio.ToString(FormatoDoHorario, CultureInfo.InvariantCulture)}");
        texto.AppendLine($"Término: {execucao.Termino?.ToString(FormatoDoHorario, CultureInfo.InvariantCulture)}");
        texto.AppendLine($"Resultado: {resultado}");
        texto.AppendLine();
        texto.AppendLine("Saída:");
        return texto.ToString();
    }

    private static string PrefixoDe(LinhaDeSaida linha) => linha.DaSaidaDeErro ? "[erro] " : string.Empty;

    private static async Task EscreverNoHistoricoAsync(string caminho, Execucao execucao, string raiz)
    {
        await using var escritor = new StreamWriter(caminho, false, Utf8SemBom);
        await escritor.WriteAsync(Cabecalho(execucao, raiz, execucao.Resumo.MensagemFinal));
        foreach (var linha in execucao.Linhas)
        {
            await escritor.WriteAsync(PrefixoDe(linha));
            await escritor.WriteLineAsync(linha.Texto);
        }
    }

    public static async Task<string> GravarNoRepositorioAsync(string raiz, string conteudo, ICaminhosFisicos caminhosFisicos)
    {
        var falha = await TentarAsync(() =>
        {
            var destino = Path.Combine(raiz, UltimoNoRepositorio);
            if (Path.GetFullPath(destino).Length > LimitesDeCaminho.MaximoDaOrigem)
            {
                throw new IOException($"o caminho do arquivo passa de {LimitesDeCaminho.MaximoDaOrigem} caracteres, e o script de sincronização não o lê. Mova o repositório para uma pasta com caminho mais curto.");
            }

            if (caminhosFisicos.Resolver(raiz) is not { } raizFisica ||
                caminhosFisicos.Resolver(Path.GetDirectoryName(destino)!) is not { } pastaFisica ||
                !Caminhos.ContemOuCoincide(raizFisica, pastaFisica) ||
                Caminhos.SaoIguais(raizFisica, pastaFisica))
            {
                throw new IOException("a pasta copilot-build-evidence não fica dentro do repositório.");
            }

            if (Directory.Exists(Path.GetDirectoryName(destino)) &&
                File.GetAttributes(Path.GetDirectoryName(destino)!).HasFlag(FileAttributes.ReparsePoint))
            {
                throw new IOException("a pasta copilot-build-evidence é uma junção ou um link, e o script de sincronização ignora o que fica nela. Troque-a por uma pasta comum.");
            }

            return SubstituirAsync(destino, conteudo);
        });
        return falha is null
            ? $"Log gravado em {UltimoNoRepositorio}."
            : $"Não foi possível gravar o log em {UltimoNoRepositorio}: {falha}";
    }

    public static async Task<string> GravarNoHistoricoAsync(
        Execucao execucao,
        string raiz,
        string? pastaDeLogs,
        ICaminhosFisicos caminhosFisicos,
        IEnumerable<Repositorio>? outrosCadastrados = null)
    {
        if (pastaDeLogs is null)
        {
            return "Histórico não gravado: configure a pasta de logs.";
        }

        string? criado = null;
        var falha = await TentarAsync(async () =>
        {
            if (RecusaDaPastaDeLogs(raiz, pastaDeLogs, caminhosFisicos) is { } recusa)
            {
                throw new IOException(recusa);
            }

            if ((outrosCadastrados ?? []).FirstOrDefault(outro => FicaDentroDoRepositorio(outro.CaminhoLocal, pastaDeLogs, caminhosFisicos) == true) is { } dono)
            {
                throw new IOException($"a pasta fica dentro de {dono.NomeOriginal}, outro repositório cadastrado.");
            }

            criado = await CriarNoHistoricoAsync(execucao, raiz, pastaDeLogs);
        });
        return falha is null
            ? $"Histórico gravado como {criado}."
            : $"Não foi possível gravar o histórico em {pastaDeLogs}: {falha} Use Configurar pasta de logs para escolher outra pasta.";
    }

    private static async Task SubstituirAsync(string destino, string conteudo)
    {
        var pasta = Path.GetDirectoryName(destino)!;
        Directory.CreateDirectory(pasta);
        var temporario = Path.Combine(pasta, $"~{Path.GetFileNameWithoutExtension(destino)}-{Guid.NewGuid():N}.tmp");
        try
        {
            await File.WriteAllTextAsync(temporario, conteudo, Utf8SemBom);
            File.Move(temporario, destino, overwrite: true);
        }
        finally
        {
            File.Delete(temporario);
        }
    }

    private static async Task<string> CriarNoHistoricoAsync(Execucao execucao, string raiz, string pastaDeLogs)
    {
        Directory.CreateDirectory(pastaDeLogs);
        var temporario = Path.Combine(pastaDeLogs, $"~{Guid.NewGuid():N}.tmp");
        try
        {
            await EscreverNoHistoricoAsync(temporario, execucao, raiz);
            for (var numero = 1; numero <= LimiteDeNomesNoHistorico; numero++)
            {
                var nome = NomeNoHistorico(execucao.NomeDoRepositorio, execucao.Inicio, numero);
                var caminho = Path.Combine(pastaDeLogs, nome);
                try
                {
                    File.Move(temporario, caminho, overwrite: false);
                    return nome;
                }
                catch (IOException) when (File.Exists(caminho))
                {
                }
            }

            throw new IOException($"já existem {LimiteDeNomesNoHistorico} arquivos com o horário deste build.");
        }
        finally
        {
            File.Delete(temporario);
        }
    }

    private static async Task<string?> TentarAsync(Func<Task> gravar)
    {
        try
        {
            await gravar();
            return null;
        }
        catch (Exception falha) when (falha is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return falha.Message;
        }
    }
}
