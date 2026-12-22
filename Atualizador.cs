using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;

namespace meeTimeTracker;

/// Verifica a última versão publicada no GitHub (releases) e instala por cima da pasta do app.
public static class Atualizador
{
    const string Repo = "eumiguelcampos/meeTimeTracker";
    const string NomeZip = "meeTimeTracker-win-x64.zip";

    public record Info(bool Nova, string Versao, string? Url);

    static HttpClient Cliente()
    {
        var c = new HttpClient();
        c.DefaultRequestHeaders.UserAgent.ParseAdd("meeTimeTracker");
        c.Timeout = TimeSpan.FromSeconds(20);
        return c;
    }

    public static async Task<Info> Verificar()
    {
        using var c = Cliente();
        using var json = JsonDocument.Parse(await c.GetStringAsync($"https://api.github.com/repos/{Repo}/releases/latest"));
        var tag = json.RootElement.GetProperty("tag_name").GetString() ?? "0.0.0";
        var versao = tag.TrimStart('v');
        string? url = null;
        foreach (var a in json.RootElement.GetProperty("assets").EnumerateArray())
            if (a.GetProperty("name").GetString() == NomeZip) url = a.GetProperty("browser_download_url").GetString();
        var atual = typeof(Atualizador).Assembly.GetName().Version ?? new Version(0, 0);
        var nova = Version.TryParse(versao, out var v) && v > atual && url != null;
        return new Info(nova, versao, url);
    }

    /// Baixa o zip, fecha o app e troca os arquivos pela nova versão, depois reabre.
    public static async Task Instalar(string url)
    {
        var pasta = AppContext.BaseDirectory.TrimEnd('\\');
        var temp = Path.Combine(Path.GetTempPath(), "meeTimeTracker-update");
        if (Directory.Exists(temp)) Directory.Delete(temp, true);
        Directory.CreateDirectory(temp);
        var zip = Path.Combine(temp, NomeZip);
        using (var c = Cliente())
        using (var resp = await c.GetAsync(url))
        {
            resp.EnsureSuccessStatusCode();
            await File.WriteAllBytesAsync(zip, await resp.Content.ReadAsByteArrayAsync());
        }
        var script = Path.Combine(temp, "atualizar.ps1");
        File.WriteAllText(script, $@"
$pid0 = {Environment.ProcessId}
try {{ Wait-Process -Id $pid0 -Timeout 30 -ErrorAction SilentlyContinue }} catch {{}}
Expand-Archive -LiteralPath '{zip}' -DestinationPath '{pasta}' -Force
Start-Process -FilePath '{pasta}\meeTimeTracker.exe'
");
        Process.Start(new ProcessStartInfo("powershell", $"-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \"{script}\"") { UseShellExecute = false, CreateNoWindow = true });
    }
}
