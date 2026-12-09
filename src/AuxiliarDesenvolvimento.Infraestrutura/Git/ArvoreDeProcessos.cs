using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using AuxiliarDesenvolvimento.Aplicacao.ControleDeVersao;

namespace AuxiliarDesenvolvimento.Infraestrutura.Git;

public static class ArvoreDeProcessos
{
    private const uint TH32CS_SNAPPROCESS = 0x00000002;
    private static readonly IntPtr InvalidHandleValue = new(-1);

    public static ProcessoDoGit? Identificar(Process processo)
    {
        try
        {
            return new ProcessoDoGit(processo.Id, processo.StartTime);
        }
        catch (Exception falha) when (falha is InvalidOperationException or Win32Exception)
        {
            return null;
        }
    }

    public static IReadOnlyList<ProcessoDoGit> Descendentes(Process principal) =>
        Identificar(principal) is { } raiz ? Descendentes(raiz) : [];

    public static IReadOnlyList<ProcessoDoGit> Descendentes(ProcessoDoGit raiz)
    {
        var abertos = new Dictionary<int, Process>();
        try
        {
            foreach (var id in IdsNaArvore(LerPais(), raiz.Id))
            {
                if (ProcessoDoGit.AbrirComHandle(id) is { } processo)
                {
                    abertos[id] = processo;
                }
            }

            var confirmados = new List<ProcessoDoGit>();
            var inicios = new Dictionary<int, DateTime> { [raiz.Id] = raiz.Inicio };
            foreach (var (filho, pai) in OrdenarPorArvore(LerPais(), raiz.Id))
            {
                if (!abertos.TryGetValue(filho, out var processo) || !inicios.TryGetValue(pai, out var inicioDoPai)
                    || Identificar(processo) is not { } identificado || identificado.Inicio < inicioDoPai)
                {
                    continue;
                }

                inicios[filho] = identificado.Inicio;
                confirmados.Add(identificado);
            }

            return confirmados;
        }
        finally
        {
            foreach (var processo in abertos.Values)
            {
                processo.Dispose();
            }
        }
    }

    private static List<int> IdsNaArvore(List<(int Filho, int Pai)> pais, int raiz) =>
        OrdenarPorArvore(pais, raiz).Select(ligacao => ligacao.Filho).ToList();

    private static List<(int Filho, int Pai)> OrdenarPorArvore(List<(int Filho, int Pai)> pais, int raiz)
    {
        var ligacoes = new List<(int Filho, int Pai)>();
        var visitados = new HashSet<int> { raiz };
        var pendentes = new Queue<int>([raiz]);
        while (pendentes.Count > 0)
        {
            var atual = pendentes.Dequeue();
            foreach (var (filho, pai) in pais)
            {
                if (pai == atual && visitados.Add(filho))
                {
                    ligacoes.Add((filho, pai));
                    pendentes.Enqueue(filho);
                }
            }
        }

        return ligacoes;
    }

    public static void Encerrar(IReadOnlyList<ProcessoDoGit> processos)
    {
        foreach (var esperado in processos)
        {
            try
            {
                using var processo = ProcessoDoGit.AbrirComHandle(esperado.Id);
                if (processo is not null && processo.StartTime == esperado.Inicio)
                {
                    processo.Kill();
                }
            }
            catch (Exception falha) when (falha is InvalidOperationException or Win32Exception)
            {
            }
        }
    }

    public static async Task<IReadOnlyList<ProcessoDoGit>> AguardarEncerramentoAsync(IReadOnlyList<ProcessoDoGit> processos, TimeSpan prazo)
    {
        var cronometro = Stopwatch.StartNew();
        var ativos = new List<ProcessoDoGit>();
        foreach (var esperado in processos)
        {
            if (ProcessoDoGit.AbrirComHandle(esperado.Id) is not { } processo)
            {
                continue;
            }

            using (processo)
            {
                try
                {
                    if (processo.StartTime != esperado.Inicio || processo.HasExited)
                    {
                        continue;
                    }

                    await processo.WaitForExitAsync().WaitAsync(Restante(prazo, cronometro));
                }
                catch (TimeoutException)
                {
                    ativos.Add(esperado);
                }
                catch (Exception falha) when (falha is InvalidOperationException or Win32Exception)
                {
                }
            }
        }

        return ativos;
    }

    public static TimeSpan Restante(TimeSpan prazo, Stopwatch cronometro)
    {
        var restante = prazo - cronometro.Elapsed;
        return restante > TimeSpan.Zero ? restante : TimeSpan.Zero;
    }

    private static List<(int Filho, int Pai)> LerPais()
    {
        var pais = new List<(int, int)>();
        var instantaneo = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
        if (instantaneo == InvalidHandleValue)
        {
            return pais;
        }

        try
        {
            var entrada = new ProcessEntry32 { dwSize = (uint)Marshal.SizeOf<ProcessEntry32>() };
            if (!Process32FirstW(instantaneo, ref entrada))
            {
                return pais;
            }

            do
            {
                pais.Add(((int)entrada.th32ProcessID, (int)entrada.th32ParentProcessID));
            }
            while (Process32NextW(instantaneo, ref entrada));
        }
        finally
        {
            CloseHandle(instantaneo);
        }

        return pais;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry32
    {
        public uint dwSize;
        public uint cntUsage;
        public uint th32ProcessID;
        public IntPtr th32DefaultHeapID;
        public uint th32ModuleID;
        public uint cntThreads;
        public uint th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szExeFile;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32FirstW(IntPtr hSnapshot, ref ProcessEntry32 lppe);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32NextW(IntPtr hSnapshot, ref ProcessEntry32 lppe);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);
}
