using System.Text.RegularExpressions;
using AuxiliarDesenvolvimento.Aplicacao.Builds;
using AuxiliarDesenvolvimento.Aplicacao.Execucoes;

namespace AuxiliarDesenvolvimento.Infraestrutura.Processos;

public sealed partial class BuildRunnerCmd(ExecutorDeProcessos executor) : IBuildRunner
{
    private const string SelecaoDeTesteGradle = """
        gradle.settingsEvaluated { settings ->
            def propriedades = gradle.startParameter.projectProperties
            def pasta = new File(settings.rootProject.projectDir, propriedades.auxiliarPastaDeTeste).canonicalFile
            def pendentes = [settings.rootProject]
            def selecionados = []
            while (!pendentes.isEmpty()) {
                def atual = pendentes.remove(pendentes.size() - 1)
                if (atual.projectDir.canonicalFile == pasta) { selecionados.add(atual) }
                pendentes.addAll(atual.children)
            }
            if (selecionados.size() != 1) {
                throw new GradleException("Pasta de módulo sem projeto Gradle inequívoco: " + propriedades.auxiliarPastaDeTeste)
            }
            def caminho = selecionados[0].path
            def tarefa = caminho == ':' ? ':test' : caminho + ':test'
            gradle.startParameter.setTaskNames([tarefa, '--tests', propriedades.auxiliarClasseDeTeste])
        }
        """;

    public async Task<ResultadoDoProcesso> ExecutarAsync(string raiz, ComandoDeBuild comando, IProgress<LinhaDeSaida> saida, CancellationToken cancelamento)
    {
        if (raiz.StartsWith(@"\\", StringComparison.Ordinal))
        {
            return ResultadoDoProcesso.NaoIniciado(
                "O cmd.exe precisa de uma pasta de trabalho local. Use uma pasta local ou mapeie o compartilhamento para uma unidade.");
        }

        if (comando.Wrapper is not (ComandosDeBuild.WrapperDoMaven or ComandosDeBuild.WrapperDoGradle) ||
            comando.Argumentos.Any(argumento => !ArgumentoPermitido().IsMatch(argumento)))
        {
            return ResultadoDoProcesso.NaoIniciado(
                "O comando de build contém um wrapper ou argumentos incompatíveis com o cmd.exe.");
        }

        if (!comando.SelecionaProjetoGradle)
        {
            return await ExecutarWrapperAsync(raiz, comando.Wrapper, comando.Argumentos, saida, cancelamento);
        }

        return await TestarClasseNoGradleAsync(raiz, comando, saida, cancelamento);
    }

    private async Task<ResultadoDoProcesso> TestarClasseNoGradleAsync(
        string raiz, ComandoDeBuild comando, IProgress<LinhaDeSaida> saida, CancellationToken cancelamento)
    {
        var inicializacao = Path.Combine(Path.GetTempPath(), $"auxiliar-{Guid.NewGuid():N}.init.gradle");
        if (!ArgumentoPermitido().IsMatch(inicializacao))
        {
            return ResultadoDoProcesso.NaoIniciado("O caminho temporário não pode ser usado para selecionar o projeto no Gradle.");
        }

        try
        {
            await File.WriteAllTextAsync(inicializacao, SelecaoDeTesteGradle, cancelamento);
            return await ExecutarWrapperAsync(
                raiz, comando.Wrapper, ["--init-script", inicializacao, .. comando.Argumentos], saida, cancelamento);
        }
        catch (OperationCanceledException) when (cancelamento.IsCancellationRequested)
        {
            return ResultadoDoProcesso.Cancelado();
        }
        catch (Exception erro) when (erro is IOException or UnauthorizedAccessException)
        {
            return ResultadoDoProcesso.NaoIniciado($"Não foi possível preparar a seleção de teste no Gradle: {erro.Message}");
        }
        finally
        {
            try
            {
                File.Delete(inicializacao);
            }
            catch (Exception erro) when (erro is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private Task<ResultadoDoProcesso> ExecutarWrapperAsync(
        string raiz, string wrapper, IReadOnlyList<string> parametros, IProgress<LinhaDeSaida> saida, CancellationToken cancelamento)
    {
        var argumentos = string.Join(' ', parametros.Select(argumento =>
            argumento.Contains(' ') ? $"\"{argumento}\"" : argumento));
        var cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        return executor.ExecutarLinhaDeComandoAsync(cmd, $"/d /v:off /s /c \"\".\\{wrapper}\" {argumentos}\"", raiz, saida, cancelamento);
    }

    [GeneratedRegex(@"\A[\p{L}\p{N}\p{M}_\-.:$=/\\, ]+\z")]
    private static partial Regex ArgumentoPermitido();
}
