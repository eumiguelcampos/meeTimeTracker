using System.Diagnostics;
using Microsoft.Win32;

namespace meeTimeTracker;

public record ProgramaInfo(string Exe, string Nome, string Origem, string Caminho = "");

/// Encontra programas instalados (registro do Windows) e os que estão abertos agora.
public static class Programas
{
    public static List<ProgramaInfo> Instalados()
    {
        var achados = new Dictionary<string, ProgramaInfo>(StringComparer.OrdinalIgnoreCase);
        string[] raizes = { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" };
        foreach (var (hive, nomeHive) in new[] { (Registry.LocalMachine, "HKLM"), (Registry.CurrentUser, "HKCU") })
            foreach (var raiz in raizes)
            {
                using var chave = hive.OpenSubKey(raiz);
                if (chave == null) continue;
                foreach (var sub in chave.GetSubKeyNames())
                {
                    try
                    {
                        using var k = chave.OpenSubKey(sub);
                        var nome = k?.GetValue("DisplayName") as string;
                        var local = k?.GetValue("InstallLocation") as string;
                        if (string.IsNullOrWhiteSpace(nome) || string.IsNullOrWhiteSpace(local) || !Directory.Exists(local)) continue;
                        if (EhSistema(local) || nome.StartsWith("Microsoft Windows", StringComparison.OrdinalIgnoreCase) || nome.StartsWith("Update for", StringComparison.OrdinalIgnoreCase)) continue;
                        foreach (var exe in Directory.EnumerateFiles(local, "*.exe", SearchOption.TopDirectoryOnly))
                        {
                            var nomeExe = Path.GetFileNameWithoutExtension(exe);
                            if (nomeExe.Contains("uninst", StringComparison.OrdinalIgnoreCase) || nomeExe.Contains("setup", StringComparison.OrdinalIgnoreCase)) continue;
                            if (!achados.ContainsKey(nomeExe)) achados[nomeExe] = new ProgramaInfo(nomeExe, nome, "instalado", exe);
                        }
                    }
                    catch (Exception ex) { Log.Escrever("varredura " + nomeHive + ": " + ex.Message); }
                }
            }
        return achados.Values.OrderBy(p => p.Nome).ToList();
    }

    /// Ignora componentes do próprio Windows (pasta C:\Windows, exceto apps da Microsoft Store).
    static bool EhSistema(string caminho)
    {
        if (string.IsNullOrEmpty(caminho)) return false;
        var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        return caminho.StartsWith(win, StringComparison.OrdinalIgnoreCase);
    }

    public static List<ProgramaInfo> Abertos()
    {
        var lista = new List<ProgramaInfo>();
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.MainWindowHandle == IntPtr.Zero) continue;
                string caminho0 = ""; try { caminho0 = p.MainModule!.FileName; } catch { }
                if (EhSistema(caminho0)) continue;
                string nome = p.ProcessName;
                try { var pn = FileVersionInfo.GetVersionInfo(p.MainModule!.FileName).ProductName; if (!string.IsNullOrWhiteSpace(pn)) nome = pn; } catch { }
                string caminho = ""; try { caminho = p.MainModule!.FileName; } catch { }
                lista.Add(new ProgramaInfo(p.ProcessName, nome, "aberto", caminho));
            }
            catch (Exception ex) { Log.Escrever("aberto: " + ex.Message); }
            finally { p.Dispose(); }
        }
        return lista.GroupBy(x => x.Exe, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
    }
}
