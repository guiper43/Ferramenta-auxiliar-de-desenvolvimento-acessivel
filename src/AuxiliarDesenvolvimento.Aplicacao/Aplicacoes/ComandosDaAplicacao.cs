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
        if (ferramenta != FerramentaDeBuild.Maven)
        {
            return Resultado<ComandoDeBuild>.Falha("A execução da aplicação ainda só atende repositórios Maven. O suporte ao Gradle virá em um próximo incremento.");
        }

        if (perfil is not null && !DetectorDePerfis.NomeValido(perfil))
        {
            return Resultado<ComandoDeBuild>.Falha($"O perfil {perfil} tem caracteres não aceitos. Use letras, números, ponto, hífen ou sublinhado.");
        }

        if (portaDeDepuracao is < 1 or > 65535)
        {
            return Resultado<ComandoDeBuild>.Falha("A porta de debug precisa estar entre 1 e 65535.");
        }

        List<string> argumentos = ["spring-boot:run"];
        if (perfil is not null)
        {
            argumentos.Add($"-Dspring-boot.run.profiles={perfil}");
        }

        if (modo == ModoDeExecucao.Depuracao)
        {
            argumentos.Add($"-Dspring-boot.run.jvmArguments={AgenteDeDepuracao(portaDeDepuracao)}");
        }

        var descricao = modo == ModoDeExecucao.Depuracao ? "depuração da aplicação" : "execução da aplicação";
        return Resultado<ComandoDeBuild>.Ok(new ComandoDeBuild(ComandosDeBuild.WrapperDoMaven, argumentos, descricao), descricao);
    }

    public static string AgenteDeDepuracao(int porta) =>
        $"-agentlib:jdwp=transport=dt_socket,server=y,suspend=y,address=127.0.0.1:{porta}";

    public static string DescreverPerfil(string? perfil) =>
        perfil is null ? "o perfil padrão do projeto" : $"o perfil {perfil}";
}
