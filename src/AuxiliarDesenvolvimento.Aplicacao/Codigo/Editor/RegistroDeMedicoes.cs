using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

public sealed record RegistroDeMedicao(
    DateTimeOffset Momento,
    string Controle,
    string Exemplo,
    string Operacao,
    double DuracaoMs,
    long MemoriaWorkingSetBytes,
    int ComprimentoDoTextoEmCaracteres);

public sealed class RegistroDeMedicoes
{
    private readonly List<RegistroDeMedicao> registros = [];

    public IReadOnlyList<RegistroDeMedicao> Registros => registros;

    public void Adicionar(string controle, string exemplo, string operacao, double duracaoMs, int comprimentoDoTextoEmCaracteres)
    {
        var memoria = Process.GetCurrentProcess().WorkingSet64;
        registros.Add(new RegistroDeMedicao(
            DateTimeOffset.Now,
            controle,
            exemplo,
            operacao,
            Math.Round(duracaoMs, 2, MidpointRounding.AwayFromZero),
            memoria,
            comprimentoDoTextoEmCaracteres));
    }

    public string FormatarResumo()
    {
        if (registros.Count == 0)
        {
            return "Nenhuma medição registrada ainda nesta sessão.";
        }

        var texto = new StringBuilder();
        foreach (var item in registros)
        {
            var memoriaMiB = item.MemoriaWorkingSetBytes / (1024.0 * 1024.0);
            texto.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "[{0:HH:mm:ss}] {1} | {2} | {3}: {4:F2} ms | Texto: {5} caracteres UTF-16 | Memória (WorkingSet): {6:F1} MiB",
                item.Momento,
                item.Controle,
                item.Exemplo,
                item.Operacao,
                item.DuracaoMs,
                item.ComprimentoDoTextoEmCaracteres,
                memoriaMiB));
        }

        return texto.ToString().TrimEnd();
    }
}
