using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;

namespace KorvaneZAP;

public class MainForm : Form
{
    private const string Url = "https://web.whatsapp.com/";

    private readonly Settings s = Settings.Load();
    private readonly WebView2 web = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(17, 27, 33) };
    private readonly NotifyIcon tray = new();
    private readonly Icon icone;
    private readonly bool iniciarMinimizado;

    private bool sairDeVerdade;
    private bool pronto;
    private string scriptCfgId;
    private CoreWebView2Notification ultimaNotificacao;

    private ToolStripMenuItem miUsoMem, miAnim, miIniciar, miNotif, miBandeja, miEconomia;

    public MainForm(bool minimizado)
    {
        iniciarMinimizado = minimizado;
        icone = CarregarIcone();
        Text = "KorvaneZAP";
        Icon = icone;
        BackColor = Color.FromArgb(17, 27, 33);
        MinimumSize = new Size(640, 480);
        StartPosition = FormStartPosition.Manual;

        var area = Screen.PrimaryScreen.WorkingArea;
        var w = Math.Clamp(s.W, 640, area.Width);
        var h = Math.Clamp(s.H, 480, area.Height);
        var x = s.X >= 0 ? s.X : area.Left + (area.Width - w) / 2;
        var y = s.Y >= 0 ? s.Y : area.Top + (area.Height - h) / 2;
        var r = new Rectangle(x, y, w, h);
        if (!Screen.AllScreens.Any(sc => sc.WorkingArea.IntersectsWith(r)))
            r = new Rectangle(area.Left + (area.Width - w) / 2, area.Top + (area.Height - h) / 2, w, h);
        Bounds = r;
        if (s.Maximizada) WindowState = FormWindowState.Maximized;
        if (minimizado) WindowState = FormWindowState.Minimized;

        Controls.Add(web);
        MontarBandeja();

        Load += async (_, _) => await IniciarWebView();
    }

    // ------------------------------------------------------------------ WebView2

    private string ArgumentosNavegador()
    {
        var a = new List<string>
        {
            "--renderer-process-limit=1",
            "--disable-features=Translate,MediaRouter,OptimizationHints,AutofillServerCommunication,msSmartScreenProtection,msEdgeShoppingAssistant",
            "--disable-component-update",
            "--no-pings",
        };
        if (s.ReduzirAnimacoes) a.Add("--force-prefers-reduced-motion");
        return string.Join(" ", a);
    }

    private async Task IniciarWebView()
    {
        try
        {
            var dados = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KorvaneZAP", "WebView2");
            var opcoes = new CoreWebView2EnvironmentOptions(ArgumentosNavegador());
            var env = await CoreWebView2Environment.CreateAsync(null, dados, opcoes);
            await web.EnsureCoreWebView2Async(env);
        }
        catch (WebView2RuntimeNotFoundException)
        {
            MessageBox.Show("O componente Microsoft Edge WebView2 não foi encontrado.\n\nInstale o \"WebView2 Runtime\" (gratuito, da Microsoft) e abra o KorvaneZAP de novo.",
                "KorvaneZAP", MessageBoxButtons.OK, MessageBoxIcon.Error);
            try { Process.Start(new ProcessStartInfo("https://go.microsoft.com/fwlink/p/?LinkId=2124703") { UseShellExecute = true }); } catch { }
            SairDoApp();
            return;
        }
        catch (Exception ex)
        {
            MessageBox.Show("Não consegui iniciar o motor do WhatsApp Web:\n\n" + ex.Message, "KorvaneZAP", MessageBoxButtons.OK, MessageBoxIcon.Error);
            SairDoApp();
            return;
        }

        var core = web.CoreWebView2;
        var cfg = core.Settings;
        cfg.IsStatusBarEnabled = false;
        cfg.IsPasswordAutosaveEnabled = false;
        cfg.IsGeneralAutofillEnabled = false;
        cfg.AreDevToolsEnabled = false;
        cfg.IsZoomControlEnabled = true;

        core.PermissionRequested += (_, e) =>
        {
            if (e.PermissionKind == CoreWebView2PermissionKind.Notifications)
                e.State = CoreWebView2PermissionState.Allow;
        };
        core.NotificationReceived += AoReceberNotificacao;
        core.WebMessageReceived += AoReceberMensagem;
        core.NewWindowRequested += (_, e) =>
        {
            if (!EhWhatsApp(e.Uri)) { e.Handled = true; AbrirNoNavegador(e.Uri); }
        };
        core.NavigationStarting += (_, e) =>
        {
            if (!EhWhatsApp(e.Uri) && !e.Uri.StartsWith("about:", StringComparison.OrdinalIgnoreCase))
            { e.Cancel = true; AbrirNoNavegador(e.Uri); }
        };
        core.ProcessFailed += (_, e) =>
        {
            if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited) return;
            BeginInvoke(new Action(() => { try { web.CoreWebView2?.Reload(); } catch { } }));
        };
        core.DocumentTitleChanged += (_, _) => AtualizarTitulo();

        await core.AddScriptToExecuteOnDocumentCreatedAsync(LerRecurso("inject.js"));
        await AtualizarScriptCfg();

        pronto = true;
        core.Navigate(Url);

        if (iniciarMinimizado) EsconderNaBandeja();
    }

    private static bool EhWhatsApp(string uri)
    {
        if (!Uri.TryCreate(uri, UriKind.Absolute, out var u)) return true; // blob:, data: etc. ficam no app
        if (u.Scheme != "http" && u.Scheme != "https") return true;
        var h = u.Host.ToLowerInvariant();
        return h == "web.whatsapp.com" || h == "whatsapp.com" || h.EndsWith(".whatsapp.com") || h.EndsWith(".whatsapp.net");
    }

    private static void AbrirNoNavegador(string uri)
    {
        try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); } catch { }
    }

    // ------------------------------------------------------------------ Configuração para o script

    private string CfgJson() => JsonSerializer.Serialize(new
    {
        type = "config",
        reduceMotion = s.ReduzirAnimacoes,
    });

    private async Task AtualizarScriptCfg()
    {
        var core = web.CoreWebView2;
        if (core == null) return;
        if (scriptCfgId != null) core.RemoveScriptToExecuteOnDocumentCreated(scriptCfgId);
        // Este script é registrado depois do inject.js, mas o inject.js só aplica
        // a configuração no DOMContentLoaded; até lá a variável já existe.
        scriptCfgId = await core.AddScriptToExecuteOnDocumentCreatedAsync(
            "window.__ZL_CFG = " + CfgJson() + ";");
    }

    private async void EnviarCfg()
    {
        s.Save();
        if (!pronto || web.CoreWebView2 == null) return;
        try
        {
            web.CoreWebView2.PostWebMessageAsJson(CfgJson());
            await AtualizarScriptCfg();
        }
        catch { }
    }

    // ------------------------------------------------------------------ Mensagens do script

    private void AoReceberMensagem(object sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            var root = doc.RootElement;
            var tipo = root.TryGetProperty("type", out var t) ? t.GetString() : "";
            switch (tipo)
            {
                case "ready":
                    web.CoreWebView2.PostWebMessageAsJson(CfgJson());
                    break;
            }
        }
        catch { }
    }

    // ------------------------------------------------------------------ Notificações

    private void AoReceberNotificacao(object sender, CoreWebView2NotificationReceivedEventArgs e)
    {
        var n = e.Notification;
        e.Handled = true; // nós decidimos o que mostrar

        if (!s.Notificacoes) return;

        var titulo = n.Title ?? "";
        var corpo = n.Body ?? "";
        // Janela em primeiro plano: o próprio WhatsApp já mostra a mensagem.
        if (EmPrimeiroPlano) return;

        try { n.ReportShown(); } catch { }
        ultimaNotificacao = n;
        tray.ShowBalloonTip(5000,
            string.IsNullOrWhiteSpace(titulo) ? "WhatsApp" : Cortar(titulo, 60),
            string.IsNullOrWhiteSpace(corpo) ? "Nova mensagem" : Cortar(corpo, 200),
            ToolTipIcon.None);
    }

    private static string Cortar(string t, int max) => t.Length <= max ? t : t[..(max - 1)] + "…";

    private void Aviso(string msg) => tray.ShowBalloonTip(3000, "KorvaneZAP", msg, ToolTipIcon.Info);

    // ------------------------------------------------------------------ Bandeja

    private void MontarBandeja()
    {
        var menu = new ContextMenuStrip();
        var miAbrir = new ToolStripMenuItem("Abrir WhatsApp", null, (_, _) => ShowFromTray()) { Font = new Font(menu.Font, FontStyle.Bold) };

        miEconomia = Opcao("Economizar memória quando minimizado", s.EconomiaAoOcultar, v => s.EconomiaAoOcultar = v);
        miAnim = Opcao("Reduzir animações", s.ReduzirAnimacoes, v => { s.ReduzirAnimacoes = v; EnviarCfg(); });
        var desempenho = new ToolStripMenuItem("Desempenho");
        desempenho.DropDownItems.AddRange(new ToolStripItem[] { miEconomia, miAnim });

        miNotif = Opcao("Mostrar notificações", s.Notificacoes, v => s.Notificacoes = v);
        miBandeja = Opcao("Fechar (X) manda para a bandeja", s.FecharParaBandeja, v => s.FecharParaBandeja = v);
        miIniciar = Opcao("Iniciar com o Windows (minimizado)", s.IniciarComWindows, v => { s.IniciarComWindows = v; AplicarInicializacao(); });
        var opcoes = new ToolStripMenuItem("Opções");
        opcoes.DropDownItems.AddRange(new ToolStripItem[] { miNotif, miBandeja, miIniciar });

        miUsoMem = new ToolStripMenuItem("Uso de memória: —") { Enabled = false };
        var miRecarregar = new ToolStripMenuItem("Recarregar WhatsApp", null, (_, _) => { try { web.CoreWebView2?.Reload(); } catch { } });
        var miAtalhos = new ToolStripMenuItem("Atalhos…", null, (_, _) => MostrarAtalhos());
        var miSair = new ToolStripMenuItem("Sair (libera toda a memória)", null, (_, _) => SairDoApp());

        menu.Items.AddRange(new ToolStripItem[]
        {
            miAbrir, new ToolStripSeparator(),
            desempenho, opcoes, miUsoMem, new ToolStripSeparator(),
            miRecarregar, miAtalhos, miSair
        });
        menu.Opening += (_, _) => miUsoMem.Text = "Uso de memória: " + UsoMemoria();

        tray.Icon = icone;
        tray.Text = "KorvaneZAP";
        tray.ContextMenuStrip = menu;
        tray.Visible = true;
        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) AlternarJanela(); };
        tray.BalloonTipClicked += (_, _) =>
        {
            ShowFromTray();
            var n = ultimaNotificacao;
            ultimaNotificacao = null;
            try { n?.ReportClicked(); } catch { }
        };
    }

    private ToolStripMenuItem Opcao(string texto, bool valor, Action<bool> aoMudar)
    {
        var mi = new ToolStripMenuItem(texto) { Checked = valor, CheckOnClick = true };
        mi.CheckedChanged += (_, _) => { aoMudar(mi.Checked); s.Save(); };
        return mi;
    }

    private void MostrarAtalhos()
    {
        MessageBox.Show(this,
            "Ctrl+Alt+W  — mostrar/esconder o KorvaneZAP (funciona em qualquer lugar do Windows)\n" +
            "Ctrl + roda do mouse — zoom",
            "KorvaneZAP — Atalhos", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private string UsoMemoria()
    {
        try
        {
            long total = Process.GetCurrentProcess().PrivateMemorySize64;
            var env = web.CoreWebView2?.Environment;
            if (env != null)
            {
                foreach (var info in env.GetProcessInfos())
                {
                    try { using var p = Process.GetProcessById(info.ProcessId); total += p.PrivateMemorySize64; } catch { }
                }
            }
            return $"{total / (1024 * 1024)} MB";
        }
        catch { return "—"; }
    }

    // ------------------------------------------------------------------ Mostrar / esconder / economia

    private void AlternarJanela()
    {
        if (EmPrimeiroPlano) EsconderNaBandeja();
        else ShowFromTray();
    }

    public void ShowFromTray()
    {
        Show();
        if (WindowState == FormWindowState.Minimized)
            WindowState = s.Maximizada ? FormWindowState.Maximized : FormWindowState.Normal;
        Activate();
        ModoNormal();
    }

    private void EsconderNaBandeja()
    {
        Hide();
        AoOcultar();
    }

    private void AoOcultar()
    {
        if (s.EconomiaAoOcultar)
        {
            try { if (web.CoreWebView2 != null) web.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low; } catch { }
            try
            {
                var pr = Process.GetCurrentProcess();
                SetProcessWorkingSetSize(pr.Handle, -1, -1); // devolve memória ociosa do próprio app
            }
            catch { }
        }
    }

    private void ModoNormal()
    {
        try { if (web.CoreWebView2 != null) web.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal; } catch { }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (!pronto) return;
        if (WindowState == FormWindowState.Minimized) AoOcultar();
        else if (Visible) ModoNormal();
    }

    private void AtualizarTitulo()
    {
        // Mostra o número de não lidas que o WhatsApp põe no título, ex.: "(3) KorvaneZAP".
        var t = web.CoreWebView2?.DocumentTitle ?? "";
        var m = System.Text.RegularExpressions.Regex.Match(t, @"^\(\d+\)");
        Text = m.Success ? m.Value + " KorvaneZAP" : "KorvaneZAP";
        tray.Text = Text;
    }

    // ------------------------------------------------------------------ Fechar / sair

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        SalvarJanela();
        if (!sairDeVerdade && s.FecharParaBandeja && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            EsconderNaBandeja();
            return;
        }
        tray.Visible = false;
        base.OnFormClosing(e);
    }

    private void SalvarJanela()
    {
        if (WindowState == FormWindowState.Normal && Visible)
        {
            s.X = Left; s.Y = Top; s.W = Width; s.H = Height;
        }
        if (WindowState != FormWindowState.Minimized && Visible) s.Maximizada = WindowState == FormWindowState.Maximized;
        s.Save();
    }

    private void SairDoApp()
    {
        sairDeVerdade = true;
        tray.Visible = false;
        Close();
        Application.Exit();
    }

    private void AplicarInicializacao()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
            if (k == null) return;
            if (s.IniciarComWindows) k.SetValue("KorvaneZAP", $"\"{Environment.ProcessPath}\" --minimized");
            else k.DeleteValue("KorvaneZAP", false);
        }
        catch { }
    }

    // ------------------------------------------------------------------ Atalho global

    private const int WM_HOTKEY = 0x0312;
    private const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_NOREPEAT = 0x4000;

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    private bool EmPrimeiroPlano => Visible && WindowState != FormWindowState.Minimized && GetForegroundWindow() == Handle;
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("kernel32.dll")] private static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);
    private static bool SetProcessWorkingSetSize(IntPtr proc, int min, int max) => SetProcessWorkingSetSize(proc, (IntPtr)min, (IntPtr)max);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        RegisterHotKey(Handle, 1, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, (uint)Keys.W);
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        UnregisterHotKey(Handle, 1);
        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == 1) { AlternarJanela(); return; }
        base.WndProc(ref m);
    }

    // ------------------------------------------------------------------ Recursos

    private static string LerRecurso(string nome)
    {
        using var st = Assembly.GetExecutingAssembly().GetManifestResourceStream(nome);
        using var r = new StreamReader(st);
        return r.ReadToEnd();
    }

    private static Icon CarregarIcone()
    {
        try
        {
            using var st = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico");
            return new Icon(st);
        }
        catch { return SystemIcons.Application; }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) tray.Dispose();
        base.Dispose(disposing);
    }
}
