using System.Text.Json;

namespace meeTimeTracker;

public class Manual { public string Exe { get; set; } = ""; public string Nome { get; set; } = ""; public string Caminho { get; set; } = ""; }
public class Projeto { public string Id { get; set; } = Guid.NewGuid().ToString("N"); public string Nome { get; set; } = ""; public string Cliente { get; set; } = ""; public double Tarifa { get; set; } }

/// Configurações e cadastros em %LOCALAPPDATA%\meeTimeTracker\config.json.
public class Config
{
    public List<string> Selecionados { get; set; } = new();
    public List<Manual> Manuais { get; set; } = new();
    public List<Projeto> Projetos { get; set; } = new();
    public int MinutosInatividade { get; set; } = 5;
    public int PrazoDias { get; set; } = 7;

    static string Arquivo => Path.Combine(Store.Pasta, "config.json");
    static readonly JsonSerializerOptions Opc = new() { WriteIndented = true };

    public static Config Carregar()
    {
        try { if (File.Exists(Arquivo)) return JsonSerializer.Deserialize<Config>(File.ReadAllText(Arquivo)) ?? new Config(); }
        catch (Exception ex) { Log.Escrever("config: " + ex.Message); }
        return new Config();
    }

    public void Salvar()
    {
        Directory.CreateDirectory(Store.Pasta);
        File.WriteAllText(Arquivo, JsonSerializer.Serialize(this, Opc));
    }
}

public static class Log
{
    public static void Escrever(string msg)
    {
        try
        {
            Directory.CreateDirectory(Store.Pasta);
            File.AppendAllText(Path.Combine(Store.Pasta, "erro.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {msg}\n");
        }
        catch { }
    }
}
