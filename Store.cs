using System.Text.Json;

namespace meeTimeTracker;

/// Sessões em %LOCALAPPDATA%\meeTimeTracker\sessions.json. Não salvas expiram após o prazo.
public static class Store
{
    public static string Pasta => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "meeTimeTracker");
    static string Arquivo => Path.Combine(Pasta, "sessions.json");
    static readonly JsonSerializerOptions Opc = new() { WriteIndented = true };

    public static List<Sessao> Carregar()
    {
        if (!File.Exists(Arquivo)) return new();
        try { return JsonSerializer.Deserialize<List<Sessao>>(File.ReadAllText(Arquivo)) ?? new(); }
        catch { return new(); }
    }

    public static void Salvar(List<Sessao> lista, int prazoDias)
    {
        Directory.CreateDirectory(Pasta);
        var limite = DateTime.Now.AddDays(-prazoDias);
        lista.RemoveAll(s => !s.Salva && s.Inicio < limite);
        File.WriteAllText(Arquivo, JsonSerializer.Serialize(lista, Opc));
    }

    public static string ExportarCsv(IEnumerable<Sessao> sessoes, string caminho)
    {
        var linhas = new List<string> { "programa;inicio;fim;segundos_ativos;pausas_inatividade;origem" };
        foreach (var s in sessoes)
            linhas.Add($"{s.Programa};{s.Inicio:yyyy-MM-dd HH:mm:ss};{s.Fim:yyyy-MM-dd HH:mm:ss};{(int)s.SegundosAtivos};{s.Pausas};automatico");
        var corpo = string.Join("\n", linhas) + "\n";
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(corpo)));
        File.WriteAllText(caminho, corpo + $"# sha256={hash}\n");
        return hash;
    }
}
