using System.Diagnostics;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace meeTimeTracker;

public class Form1 : Form
{
    readonly WebView2 web = new() { Dock = DockStyle.Fill };
    readonly System.Windows.Forms.Timer relogio = new() { Interval = 1000 };
    readonly NotifyIcon bandeja = new() { Visible = true, Text = "meeTimeTracker" };
    readonly Monitor monitor = new();
    List<Sessao> historico = new();
    int prazoDias = 7;
    bool pronto;
    int ciclo;

    public Form1()
    {
        Text = "meeTimeTracker";
        Width = 1100; Height = 720; MinimumSize = new Size(900, 600);
        Controls.Add(web);
        Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        bandeja.Icon = Icon;

        var menu = new ContextMenuStrip();
        menu.Items.Add("Abrir", null, (s, e) => MostrarJanela());
        menu.Items.Add("Sair", null, (s, e) => { bandeja.Visible = false; Application.Exit(); });
        bandeja.ContextMenuStrip = menu;
        bandeja.DoubleClick += (s, e) => MostrarJanela();

        monitor.SessaoFechada += s => { historico.Insert(0, s); Store.Salvar(historico, prazoDias); };
        historico = Store.Carregar();

        Load += async (s, e) => await IniciarWeb();
        FormClosing += (s, e) => { if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); } };
        relogio.Tick += (s, e) => Tick();
        relogio.Start();
    }

    async Task IniciarWeb()
    {
        var env = await CoreWebView2Environment.CreateAsync(null, Store.Pasta);
        await web.EnsureCoreWebView2Async(env);
        web.CoreWebView2.Settings.AreDevToolsEnabled = false;
        web.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
        web.CoreWebView2.WebMessageReceived += (s, e) => Mensagem(e.TryGetWebMessageAsString());
        web.CoreWebView2.NavigationCompleted += (s, e) => { };
        web.CoreWebView2.SetVirtualHostNameToFolderMapping("mee.app", Path.Combine(AppContext.BaseDirectory, "web"), CoreWebView2HostResourceAccessKind.Allow);
        web.CoreWebView2.Navigate("https://mee.app/index.html");
    }

    void Tick()
    {
        monitor.Tick();
        ciclo++;
        bandeja.Text = monitor.Contando ? "meeTimeTracker - contando" : "meeTimeTracker - pausado";
        if (ciclo % 30 == 0 && monitor.Atual != null) Store.Salvar(historico, prazoDias);
        if (pronto) EnviarLive();
    }

    void EnviarLive()
    {
        var est = new
        {
            programa = monitor.ProgramaAtual ?? "",
            contando = monitor.Contando,
            segundos = (int)monitor.SegundosSessao,
            ativo = monitor.ProgramaAtual != null
        };
        Js("meeLive(" + JsonSerializer.Serialize(est) + ")");
    }

    void EnviarTudo()
    {
        EnviarLive();
        EnviarSessoes();
        Js("meeConfig(" + JsonSerializer.Serialize(new { selecionados = monitor.Selecionados, minutosInatividade = monitor.MinutosInatividade, prazoDias }) + ")");
    }

    void EnviarSessoes()
    {
        var lista = historico.Select(s => new { id = s.Id, programa = s.Programa, inicio = s.Inicio.ToString("HH:mm"), fim = s.Fim.ToString("HH:mm"), dia = s.Inicio.ToString("yyyy-MM-dd"), segundos = (int)s.SegundosAtivos, pausas = s.Pausas, salva = s.Salva, idade = (DateTime.Now - s.Inicio).TotalDays });
        Js("meeSessoes(" + JsonSerializer.Serialize(lista) + ", " + prazoDias + ")");
    }

    void Js(string script) { if (pronto) web.CoreWebView2.ExecuteScriptAsync(script); }

    void Mensagem(string? texto)
    {
        if (texto == null) return;
        using var doc = JsonDocument.Parse(texto);
        var r = doc.RootElement;
        switch (r.GetProperty("cmd").GetString())
        {
            case "verificarAtualizacao":
                _ = VerificarAtualizacao();
                break;
            case "instalarAtualizacao":
                _ = InstalarAtualizacao(r.GetProperty("url").GetString()!);
                break;
            case "pronto":
                pronto = true; EnviarTudo();
                break;
            case "listarAbertos":
                var nomes = Process.GetProcesses().Where(p => p.MainWindowHandle != IntPtr.Zero).Select(p => p.ProcessName).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n);
                Js("meeAbertos(" + JsonSerializer.Serialize(nomes) + ")");
                break;
            case "selecionar":
                var exe = r.GetProperty("exe").GetString()!;
                if (r.GetProperty("on").GetBoolean()) monitor.Selecionados.Add(exe); else monitor.Selecionados.Remove(exe);
                EnviarTudo();
                break;
            case "salvarSessoes":
                var ids = r.GetProperty("ids").EnumerateArray().Select(x => x.GetString()).ToHashSet();
                foreach (var s in historico.Where(s => ids.Contains(s.Id))) s.Salva = true;
                Store.Salvar(historico, prazoDias);
                EnviarSessoes();
                break;
            case "apagarSessao":
                var id = r.GetProperty("id").GetString();
                historico.RemoveAll(s => s.Id == id && s.Salva);
                Store.Salvar(historico, prazoDias);
                EnviarSessoes();
                break;
            case "exportarCsv":
                var ids2 = r.GetProperty("ids").EnumerateArray().Select(x => x.GetString()).ToHashSet();
                using (var dlg = new SaveFileDialog { Filter = "CSV|*.csv", FileName = "log_meeTimeTracker.csv" })
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                        Store.ExportarCsv(historico.Where(s => ids2.Contains(s.Id)), dlg.FileName);
                break;
            case "minutosInatividade":
                monitor.MinutosInatividade = Math.Max(1, r.GetProperty("valor").GetInt32());
                break;
            case "prazo":
                prazoDias = Math.Max(1, r.GetProperty("valor").GetInt32());
                Store.Salvar(historico, prazoDias);
                EnviarSessoes();
                break;
        }
    }

    async Task VerificarAtualizacao()
    {
        try
        {
            var info = await Atualizador.Verificar();
            Js("meeAtualizacao(" + JsonSerializer.Serialize(new { nova = info.Nova, versao = info.Versao, url = info.Url }) + ")");
        }
        catch (Exception)
        {
            Js("meeAtualizacao({erro:true})");
        }
    }

    async Task InstalarAtualizacao(string url)
    {
        try
        {
            Js("meeAtualizacao({instalando:true})");
            await Atualizador.Instalar(url);
            bandeja.Visible = false;
            Application.Exit();
        }
        catch (Exception)
        {
            Js("meeAtualizacao({erroInstalar:true})");
        }
    }

    void MostrarJanela() { Show(); WindowState = FormWindowState.Normal; Activate(); }
}



