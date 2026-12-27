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
    readonly Flyout flyout = new();
    readonly Config cfg = Config.Carregar();
    List<Sessao> historico = new();
    List<ProgramaInfo> instalados = new();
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
        bandeja.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) AlternarFlyout(); };

        foreach (var s in cfg.Selecionados) monitor.Selecionados.Add(s);
        monitor.MinutosInatividade = cfg.MinutosInatividade;
        monitor.SessaoFechada += s => { historico.Insert(0, s); Store.Salvar(historico, cfg.PrazoDias); };
        historico = Store.Carregar();

        Load += async (s, e) => await IniciarWeb();
        FormClosing += (s, e) => { if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); } };
        relogio.Tick += (s, e) => Seguro(Tick);
        relogio.Start();
        Task.Run(() => { try { instalados = Programas.Instalados(); } catch (Exception ex) { Log.Escrever("instalados: " + ex.Message); } });
    }

    static void Seguro(Action a)
    {
        try { a(); } catch (Exception ex) { Log.Escrever(ex.ToString()); }
    }

    async Task IniciarWeb()
    {
        try
        {
            var env = await CoreWebView2Environment.CreateAsync(null, Store.Pasta);
            await web.EnsureCoreWebView2Async(env);
            web.CoreWebView2.Settings.AreDevToolsEnabled = false;
            web.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            web.CoreWebView2.WebMessageReceived += (s, e) => Seguro(() => Mensagem(e.TryGetWebMessageAsString()));
            web.CoreWebView2.SetVirtualHostNameToFolderMapping("mee.app", Path.Combine(AppContext.BaseDirectory, "web"), CoreWebView2HostResourceAccessKind.Allow);
            web.CoreWebView2.Navigate("https://mee.app/index.html");
        }
        catch (Exception ex) { Log.Escrever("webview: " + ex.Message); MessageBox.Show("Não foi possível abrir a tela. Veja " + Store.Pasta + "\\erro.log", "meeTimeTracker"); }
    }

    void Tick()
    {
        monitor.Tick();
        ciclo++;
        bandeja.Text = monitor.Contando ? "meeTimeTracker - contando" : "meeTimeTracker - pausado";
        if (ciclo % 30 == 0 && monitor.Atual != null) Store.Salvar(historico, cfg.PrazoDias);
        if (pronto) EnviarLive();
        if (pronto && ciclo % 5 == 0) EnviarTotais();
        if (flyout.Visible) AtualizarFlyout();
    }

    void EnviarLive()
    {
        var est = new { programa = monitor.ProgramaAtual ?? "", contando = monitor.Contando, segundos = (int)monitor.SegundosSessao, ativo = monitor.ProgramaAtual != null };
        Js("meeLive(" + JsonSerializer.Serialize(est) + ")");
    }

    void EnviarTudo()
    {
        EnviarLive();
        EnviarConfig();
        EnviarSessoes();
        EnviarProjetos();
        EnviarProgramas(Programas.Abertos());
    }

    /// Totais de hoje, semana, mês e por programa, a partir das sessões (inclui a sessão em andamento).
    void EnviarTotais()
    {
        var agora = DateTime.Now;
        double Atual() => monitor.Atual?.SegundosAtivos ?? 0;
        var todas = historico.Concat(monitor.Atual != null ? new[] { monitor.Atual } : Array.Empty<Sessao>()).ToList();
        double hoje = todas.Where(s => s.Inicio.Date == agora.Date).Sum(s => s.SegundosAtivos);
        var semana = todas.Where(s => (agora.Date - s.Inicio.Date).TotalDays < 7 && (agora.Date - s.Inicio.Date).TotalDays >= 0).ToList();
        double mes = todas.Where(s => s.Inicio.Year == agora.Year && s.Inicio.Month == agora.Month).Sum(s => s.SegundosAtivos);
        var porPrograma = semana.GroupBy(s => s.Programa).Select(g => new { nome = cfg.Manuais.FirstOrDefault(m => m.Exe.Equals(g.Key, StringComparison.OrdinalIgnoreCase))?.Nome ?? g.Key, segundos = (int)g.Sum(x => x.SegundosAtivos) })
                                .OrderByDescending(x => x.segundos).ToList();
        Js("meeTotais(" + JsonSerializer.Serialize(new { hoje = (int)hoje, semana = (int)semana.Sum(s => s.SegundosAtivos), mes = (int)mes, porPrograma }) + ")");
    }

    void AlternarFlyout()
    {
        if (flyout.Visible) { flyout.Hide(); return; }
        flyout.Posicionar();
        flyout.Show();
        AtualizarFlyout();
    }

    void AtualizarFlyout()
    {
        var prog = monitor.ProgramaAtual;
        string status = prog == null ? "Sem programa selecionado" : monitor.Contando ? "Contando" : "Pausado por inatividade";
        string nome = prog == null ? "Nenhum programa em uso" : (cfg.Manuais.FirstOrDefault(m => m.Exe.Equals(prog, StringComparison.OrdinalIgnoreCase))?.Nome ?? prog);
        var agora = DateTime.Now;
        double hoje = historico.Concat(monitor.Atual != null ? new[] { monitor.Atual } : Array.Empty<Sessao>())
                               .Where(s => s.Inicio.Date == agora.Date).Sum(s => s.SegundosAtivos);
        flyout.Atualizar(status, nome, Hms(monitor.SegundosSessao), "Hoje: " + Hms(hoje));
    }

    static string Hms(double s) => TimeSpan.FromSeconds((int)s).ToString(@"hh\:mm\:ss");

    void EnviarConfig() =>
        Js("meeConfig(" + JsonSerializer.Serialize(new { selecionados = cfg.Selecionados, minutosInatividade = cfg.MinutosInatividade, prazoDias = cfg.PrazoDias }) + ")");

    void EnviarSessoes()
    {
        var lista = historico.Select(s => new { id = s.Id, programa = s.Programa, inicio = s.Inicio.ToString("HH:mm"), fim = s.Fim.ToString("HH:mm"), dia = s.Inicio.ToString("yyyy-MM-dd"), segundos = (int)s.SegundosAtivos, pausas = s.Pausas, salva = s.Salva, idade = (DateTime.Now - s.Inicio).TotalDays });
        Js("meeSessoes(" + JsonSerializer.Serialize(lista) + ", " + cfg.PrazoDias + ")");
    }

    void EnviarProjetos() => Js("meeProjetos(" + JsonSerializer.Serialize(cfg.Projetos) + ")");

    /// Junta programas abertos, instalados e adicionados à mão, sem repetir.
    void EnviarProgramas(List<ProgramaInfo> abertos)
    {
        var mapa = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        void Add(string exe, string nome, string origem, string caminho = "") { if (!mapa.ContainsKey(exe)) mapa[exe] = new { exe, nome, origem, caminho, sel = cfg.Selecionados.Contains(exe, StringComparer.OrdinalIgnoreCase) }; }
        foreach (var m in cfg.Manuais) Add(m.Exe, m.Nome, "manual", m.Caminho);
        foreach (var a in abertos) Add(a.Exe, a.Nome, "aberto", a.Caminho);
        foreach (var i in instalados) Add(i.Exe, i.Nome, "instalado", i.Caminho);
        foreach (var s in cfg.Selecionados) Add(s, s, "selecionado");
        Js("meeProgramas(" + JsonSerializer.Serialize(mapa.Values) + ")");
    }

    void Js(string script) { if (pronto) web.CoreWebView2.ExecuteScriptAsync(script); }

    void Mensagem(string? texto)
    {
        if (texto == null) return;
        using var doc = JsonDocument.Parse(texto);
        var r = doc.RootElement;
        var cmd = r.GetProperty("cmd").GetString();
        switch (cmd)
        {
            case "pronto":
                pronto = true; EnviarTudo();
                break;
            case "jsErro":
                Log.Escrever("js: " + r.GetProperty("msg").GetString());
                break;
            case "listarProgramas":
                EnviarProgramas(Programas.Abertos());
                break;
            case "varrer":
                instalados = Programas.Instalados();
                EnviarProgramas(Programas.Abertos());
                break;
            case "adicionarExe":
                using (var dlg = new OpenFileDialog { Filter = "Programas|*.exe", Title = "Escolha o executável" })
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                    {
                        var nome = FileVersionInfo.GetVersionInfo(dlg.FileName).ProductName;
                        if (string.IsNullOrWhiteSpace(nome)) nome = Path.GetFileNameWithoutExtension(dlg.FileName);
                        var exe = Path.GetFileNameWithoutExtension(dlg.FileName);
                        if (!cfg.Manuais.Any(m => m.Exe.Equals(exe, StringComparison.OrdinalIgnoreCase)))
                            cfg.Manuais.Add(new Manual { Exe = exe, Nome = nome, Caminho = dlg.FileName });
                        if (!cfg.Selecionados.Any(s => s.Equals(exe, StringComparison.OrdinalIgnoreCase)))
                            cfg.Selecionados.Add(exe);
                        monitor.Selecionados.Add(exe);
                        cfg.Salvar();
                        EnviarConfig();
                        EnviarProgramas(Programas.Abertos());
                    }
                break;
            case "abrir":
                var caminhoAbrir = r.GetProperty("caminho").GetString();
                if (!string.IsNullOrEmpty(caminhoAbrir) && File.Exists(caminhoAbrir))
                    Process.Start(new ProcessStartInfo(caminhoAbrir) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(caminhoAbrir) });
                break;
            case "removerManual":
                var ex = r.GetProperty("exe").GetString()!;
                cfg.Manuais.RemoveAll(m => m.Exe.Equals(ex, StringComparison.OrdinalIgnoreCase));
                cfg.Selecionados.RemoveAll(s => s.Equals(ex, StringComparison.OrdinalIgnoreCase));
                monitor.Selecionados.Remove(ex);
                cfg.Salvar();
                EnviarConfig();
                EnviarProgramas(Programas.Abertos());
                break;
            case "selecionar":
                var selExe = r.GetProperty("exe").GetString()!;
                var on = r.GetProperty("on").GetBoolean();
                cfg.Selecionados.RemoveAll(s => s.Equals(selExe, StringComparison.OrdinalIgnoreCase));
                if (on) cfg.Selecionados.Add(selExe);
                if (on) monitor.Selecionados.Add(selExe); else monitor.Selecionados.Remove(selExe);
                cfg.Salvar();
                EnviarConfig();
                break;
            case "salvarProjeto":
                var pid = r.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
                var proj = pid != null ? cfg.Projetos.FirstOrDefault(p => p.Id == pid) : null;
                if (proj == null) { proj = new Projeto(); cfg.Projetos.Add(proj); }
                proj.Nome = r.GetProperty("nome").GetString() ?? "";
                proj.Cliente = r.GetProperty("cliente").GetString() ?? "";
                proj.Tarifa = r.GetProperty("tarifa").GetDouble();
                cfg.Salvar();
                EnviarProjetos();
                break;
            case "apagarProjeto":
                cfg.Projetos.RemoveAll(p => p.Id == r.GetProperty("id").GetString());
                cfg.Salvar();
                EnviarProjetos();
                break;
            case "salvarSessoes":
                var ids = r.GetProperty("ids").EnumerateArray().Select(x => x.GetString()).ToHashSet();
                foreach (var s in historico.Where(s => ids.Contains(s.Id))) s.Salva = true;
                Store.Salvar(historico, cfg.PrazoDias);
                EnviarSessoes();
                break;
            case "apagarSessao":
                var id = r.GetProperty("id").GetString();
                historico.RemoveAll(s => s.Id == id);
                Store.Salvar(historico, cfg.PrazoDias);
                EnviarSessoes();
                break;
            case "exportarCsv":
                var ids2 = r.GetProperty("ids").EnumerateArray().Select(x => x.GetString()).ToHashSet();
                using (var dlg = new SaveFileDialog { Filter = "CSV|*.csv", FileName = "log_meeTimeTracker.csv" })
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                        Store.ExportarCsv(historico.Where(s => ids2.Contains(s.Id)), dlg.FileName);
                break;
            case "minutosInatividade":
                cfg.MinutosInatividade = Math.Max(1, r.GetProperty("valor").GetInt32());
                monitor.MinutosInatividade = cfg.MinutosInatividade;
                cfg.Salvar();
                break;
            case "prazo":
                cfg.PrazoDias = Math.Max(1, r.GetProperty("valor").GetInt32());
                cfg.Salvar();
                Store.Salvar(historico, cfg.PrazoDias);
                EnviarSessoes();
                break;
            case "verificarAtualizacao":
                _ = VerificarAtualizacao();
                break;
            case "instalarAtualizacao":
                _ = InstalarAtualizacao(r.GetProperty("url").GetString()!);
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
        catch (Exception ex) { Log.Escrever("atualizacao: " + ex.Message); Js("meeAtualizacao({erro:true})"); }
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
        catch (Exception ex) { Log.Escrever("instalar atualizacao: " + ex.Message); Js("meeAtualizacao({erroInstalar:true})"); }
    }

    void MostrarJanela() { Show(); WindowState = FormWindowState.Normal; Activate(); }
}

