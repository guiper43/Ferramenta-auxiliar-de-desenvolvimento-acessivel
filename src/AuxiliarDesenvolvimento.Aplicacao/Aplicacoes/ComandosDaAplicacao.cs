using AuxiliarDesenvolvimento.Aplicacao.Builds;

namespace AuxiliarDesenvolvimento.Aplicacao.Aplicacoes;

public enum ModoDeExecucao
{
    Normal,
    Depuracao,
}

public static class ComandosDaAplicacao
{
    public static Resultado<ComandoDeBuild> Montar(FerramentaDeBuild ferramenta, string? perfil, ModoDeExecucao modo, int portaDeDepuracao)
    {
        if (perfil is not null && !DetectorDePerfis.NomeValido(perfil))
        {
            return Resultado<ComandoDeBuild>.Falha($"O perfil {perfil} tem caracteres não aceitos. Use letras, números, ponto, hífen ou sublinhado.");
        }

        if (portaDeDepuracao is < 1 or > 65535)
        {
            return Resultado<ComandoDeBuild>.Falha("A porta de debug precisa estar entre 1 e 65535.");
        }

        var descricao = modo == ModoDeExecucao.Depuracao ? "depuração da aplicação" : "execução da aplicação";
        var comando = ferramenta == FerramentaDeBuild.Maven
            ? new ComandoDeBuild(ComandosDeBuild.WrapperDoMaven, ArgumentosDoMaven(perfil, modo, portaDeDepuracao), descricao)
            : new ComandoDeBuild(ComandosDeBuild.WrapperDoGradle, ArgumentosDoGradle(perfil, modo, portaDeDepuracao), descricao, PreparacaoDoGradle.ExecucaoDaAplicacao);
        return Resultado<ComandoDeBuild>.Ok(comando, descricao);
    }

    private static List<string> ArgumentosDoMaven(string? perfil, ModoDeExecucao modo, int portaDeDepuracao)
    {
        List<string> argumentos = ["spring-boot:run"];
        if (perfil is not null)
        {
            argumentos.Add($"-Dspring-boot.run.profiles={perfil}");
        }

        if (modo == ModoDeExecucao.Depuracao)
        {
            argumentos.Add($"-Dspring-boot.run.jvmArguments={AgenteDeDepuracao(portaDeDepuracao)}");
        }

        return argumentos;
    }

    private static List<string> ArgumentosDoGradle(string? perfil, ModoDeExecucao modo, int portaDeDepuracao)
    {
        List<string> argumentos = ["--console=plain", "--no-daemon", "--no-configuration-cache", "bootRun"];
        if (perfil is not null)
        {
            argumentos.Add($"-PfaddaPerfilDoSpring={perfil}");
        }

        if (modo == ModoDeExecucao.Depuracao)
        {
            argumentos.Add($"-PfaddaPortaDeDepuracao={portaDeDepuracao}");
        }

        return argumentos;
    }

    public static string AgenteDeDepuracao(int porta) =>
        $"-agentlib:jdwp=transport=dt_socket,server=y,suspend=y,address=127.0.0.1:{porta}";

    public static string DescreverPerfil(string? perfil) =>
        perfil is null ? "o perfil padrão do projeto" : $"o perfil {perfil}";
}
