using System.Diagnostics;
using System.Runtime.InteropServices;

namespace meeTimeTracker;

public class Sessao
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Programa { get; set; } = "";
    public string Exe { get; set; } = "";
    public DateTime Inicio { get; set; }
    public DateTime Fim { get; set; }
    public double SegundosAtivos { get; set; }
    public int Pausas { get; set; }
    public bool Salva { get; set; }
}

/// Acompanha o programa em primeiro plano; só conta quando ele está ativo e o usuário não está inativo.
public class Monitor
{
    [StructLayout(LayoutKind.Sequential)]
    struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder s, int n);

    static readonly HashSet<string> ClassesDeSistema = new() { "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "NotifyIconOverflowWindow", "TrayNotifyWnd", "Progman", "WorkerW" };
    string? ultimoPrograma;

    /// Bandeja do Windows ou o próprio meeTimeTracker em foco: não é troca de programa.
    bool EhJanelaDeSistema(IntPtr hwnd, uint pid)
    {
        if (pid == (uint)Environment.ProcessId) return true;
        var sb = new System.Text.StringBuilder(128);
        GetClassName(hwnd, sb, sb.Capacity);
        return ClassesDeSistema.Contains(sb.ToString());
    }

    public HashSet<string> Selecionados { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public int MinutosInatividade { get; set; } = 5;

    public string? ProgramaAtual { get; private set; }
    public bool Contando { get; private set; }
    public double SegundosSessao { get; private set; }
    public Sessao? Atual { get; private set; }

    public event Action<Sessao>? SessaoFechada;

    public void Tick()
    {
        var fg = GetForegroundWindow();
        string? exe = null;
        bool ativo = fg != IntPtr.Zero && !IsIconic(fg);
        if (ativo)
        {
            GetWindowThreadProcessId(fg, out uint pid);
            if (EhJanelaDeSistema(fg, pid)) exe = ultimoPrograma;
            else { try { exe = Process.GetProcessById((int)pid).ProcessName; ultimoPrograma = exe; } catch { exe = null; } }
        }
        bool selecionado = exe != null && Selecionados.Contains(exe);
        bool inativo = IdleSegundos() >= MinutosInatividade * 60;

        if (!selecionado)
        {
            FecharSessao();
            ProgramaAtual = null; Contando = false;
            return;
        }

        if (Atual == null || Atual.Exe != exe) { FecharSessao(); Atual = new Sessao { Programa = exe!, Exe = exe!, Inicio = DateTime.Now }; SegundosSessao = 0; }
        ProgramaAtual = exe;

        if (inativo)
        {
            if (Contando) Atual.Pausas++;
            Contando = false;
        }
        else
        {
            Contando = true;
            Atual.SegundosAtivos += 1;
            SegundosSessao += 1;
        }
        Atual.Fim = DateTime.Now;
    }

    public void FecharSessao()
    {
        if (Atual == null) return;
        if (Atual.SegundosAtivos >= 1) { Atual.Fim = DateTime.Now; SessaoFechada?.Invoke(Atual); }
        Atual = null; SegundosSessao = 0; Contando = false;
    }

    static double IdleSegundos()
    {
        var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
        if (!GetLastInputInfo(ref info)) return 0;
        return (Environment.TickCount64 - info.dwTime) / 1000.0;
    }
}
