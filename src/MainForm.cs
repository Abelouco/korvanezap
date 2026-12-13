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
    private readonly WebView2 pessoal = CriarWebView();
    private WebView2 empresarial;
    private Task carregarEmpresa;
    private bool empresaPronta;
    private CoreWebView2Environment ambiente;
    private readonly AccountSelection contas;
    private readonly Panel painelWeb = new() { Dock = DockStyle.Fill };
    private readonly FlowLayoutPanel barraContas = new() { Dock = DockStyle.Top, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Height = 46, Padding = new Padding(8, 5, 0, 4), BackColor = Color.FromArgb(22, 36, 43) };
    private readonly Button btPessoal = BotaoConta();
    private readonly Button btEmpresa = BotaoConta();
    private readonly Label carregando = new() { Text = "Abrindo WhatsApp Business…", Dock = DockStyle.Fill, ForeColor = Color.White, TextAlign = ContentAlignment.MiddleCenter, Visible = false };
    private WebView2 web => contas.Active == ZapAccount.Business && empresaPronta ? empresarial : pessoal;
    private ZapAccount contaNotificacao;
    private static WebView2 CriarWebView() => new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(17, 27, 33) };
    private static Button BotaoConta() => new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(110, 34), FlatStyle = FlatStyle.Flat, Padding = new Padding(9, 0, 9, 0), ForeColor = Color.White, UseVisualStyleBackColor = false };
    private readonly NotifyIcon tray = new();
    private readonly Icon icone;
    private readonly bool iniciarMinimizado;

    private bool sairDeVerdade;
    private bool pronto;
    private readonly Dictionary<CoreWebView2, string> scriptsCfg = new();
    private CoreWebView2Notification ultimaNotificacao;

    private ToolStripMenuItem miUsoMem, miAnim, miIniciar, miNotif, miBandeja, miEconomia;

    public MainForm(bool minimizado)
    {
        contas = new AccountSelection(s.BusinessEnabled, s.BusinessActive);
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

        btPessoal.Text = AccountInfo.Label(ZapAccount.Personal);
        btPessoal.Click += async (_, _) => await SelecionarConta(ZapAccount.Personal);
        btEmpresa.Click += async (_, _) => await SelecionarConta(ZapAccount.Business);
        barraContas.Controls.AddRange(new Control[] { btPessoal, btEmpresa });
        painelWeb.Controls.Add(pessoal);
        painelWeb.Controls.Add(carregando);
        Controls.Add(painelWeb);
        Controls.Add(barraContas);
        ExibirConta();
        MontarBandeja();

        Load += async (_, _) => await IniciarWebView();
        Activated += (_, _) => AoAtivar();
        Deactivate += (_, _) => AoDesativar();
        timerInativo.Tick += (_, _) => AoFicarInativo();
        timerLimpeza.Tick += (_, _) => LimparMemoriaProcessos();
        timerInativo.Start();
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
        // Manutenção: a porta local de diagnóstico só liga se existir o arquivo
        // "diagnostico.porta" (com o número da porta) ao lado do executável.
        try
        {
            var arq = Path.Combine(AppContext.BaseDirectory, "diagnostico.porta");
            if (File.Exists(arq) && int.TryParse(File.ReadAllText(arq).Trim(), out var porta) && porta is > 1024 and < 65535)
                a.Add("--remote-debugging-port=" + porta);
        }
        catch { }
        return string.Join(" ", a);
    }

    private async Task IniciarWebView()
    {
        try
        {
            var dados = Path.Combine(Settings.Dados, "WebView2");
            var opcoes = new CoreWebView2EnvironmentOptions(ArgumentosNavegador());
            ambiente = await CoreWebView2Environment.CreateAsync(null, dados, opcoes);
            await pessoal.EnsureCoreWebView2Async(ambiente);
            await ConfigurarWebView(pessoal, ZapAccount.Personal);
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

        pronto = true;
        ExibirConta();
        if (iniciarMinimizado) EsconderNaBandeja();
        if (contas.Active == ZapAccount.Business) await SelecionarConta(ZapAccount.Business);
    }

    private async Task SelecionarConta(ZapAccount conta)
    {
        contas.Select(conta);
        PersistirContas();
        ExibirConta();
        if (!pronto || conta != ZapAccount.Business || empresaPronta) return;
        var tarefa = carregarEmpresa ??= InicializarEmpresa();
        try { await tarefa; }
        catch (Exception ex)
        {
            if (!ReferenceEquals(carregarEmpresa, tarefa) || IsDisposed) return;
            conta = contas.Active;
            carregarEmpresa = null;
            empresarial?.Dispose();
            empresarial = null;
            empresaPronta = false;
            if (contas.RollbackIfBusiness(ZapAccount.Personal))
            {
                PersistirContas();
                ExibirConta();
                if (conta == ZapAccount.Business && Visible)
                    MessageBox.Show(this, "Não foi possível abrir o WhatsApp Business. A outra conta não foi desconectada.\n\n" + ex.Message, "KorvaneZAP", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }

    private async Task InicializarEmpresa()
    {
        empresarial = CriarWebView();
        empresarial.Visible = false;
        painelWeb.Controls.Add(empresarial);
        _ = empresarial.Handle;
        var opcoes = ambiente.CreateCoreWebView2ControllerOptions();
        opcoes.ProfileName = "KorvaneZAPBusiness";
        await empresarial.EnsureCoreWebView2Async(ambiente, opcoes);
        await ConfigurarWebView(empresarial, ZapAccount.Business);
        empresaPronta = true;
        ExibirConta();
    }

    private void PersistirContas()
    {
        s.BusinessEnabled = contas.BusinessEnabled;
        s.BusinessActive = contas.BusinessActive;
        s.Save();
    }

    private void ExibirConta()
    {
        btEmpresa.Text = contas.BusinessEnabled ? AccountInfo.Label(ZapAccount.Business) : "+ Adicionar conta";
        btEmpresa.AccessibleName = contas.BusinessEnabled ? "Abrir WhatsApp Business" : "Adicionar conta do WhatsApp Business";
        btPessoal.AccessibleName = "Abrir WhatsApp";
        btPessoal.BackColor = contas.Active == ZapAccount.Personal ? Color.FromArgb(0, 102, 80) : Color.FromArgb(35, 52, 60);
        btEmpresa.BackColor = contas.Active == ZapAccount.Business ? Color.FromArgb(0, 102, 80) : Color.FromArgb(35, 52, 60);
        pessoal.Visible = contas.Active == ZapAccount.Personal;
        if (empresarial != null) empresarial.Visible = contas.BusinessActive && empresaPronta;
        carregando.Visible = contas.BusinessActive && !empresaPronta;
        if (carregando.Visible) carregando.BringToFront();
        else web.BringToFront();
        AplicarMemoria();
        AtualizarTitulo();
    }

    private async Task ConfigurarWebView(WebView2 view, ZapAccount conta)
    {
        var core = view.CoreWebView2;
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
        core.NotificationReceived += (_, e) => AoReceberNotificacao(conta, e);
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
            BeginInvoke(new Action(() => { try { view.CoreWebView2?.Reload(); } catch { } }));
        };
        core.DocumentTitleChanged += (_, _) => { if (contas.Active == conta) AtualizarTitulo(); };

        await core.AddScriptToExecuteOnDocumentCreatedAsync(LerRecurso("inject.js"));
        await AtualizarScriptCfg(core);
        core.Navigate(Url);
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
        theme = s.Tema ?? "padrao",
        // "custom": o JS cala o som do WhatsApp e pede ao app para tocar o arquivo.
        sound = s.SomModo == "personalizado" && Sons.Valido(s.SomArquivo) ? "custom" : (s.SomModo == "mudo" ? "mute" : "default"),
    });

    // Temas prontos: chave usada no inject.js → nome no menu.
    private static readonly (string chave, string nome)[] Temas =
    {
        ("padrao", "Padrão do WhatsApp"), ("meianoite", "Meia-noite"), ("roxo", "Roxo"),
        ("verde", "Verde hacker"), ("rosa", "Rosa"), ("contraste", "Alto contraste"),
    };

    private async Task AtualizarScriptCfg(CoreWebView2 core)
    {
        if (scriptsCfg.TryGetValue(core, out var scriptCfgId)) core.RemoveScriptToExecuteOnDocumentCreated(scriptCfgId);
        // Este script é registrado depois do inject.js, mas o inject.js só aplica
        // a configuração no DOMContentLoaded; até lá a variável já existe.
        scriptsCfg[core] = await core.AddScriptToExecuteOnDocumentCreatedAsync(
            "window.__ZL_CFG = " + CfgJson() + ";");
    }

    private async void EnviarCfg()
    {
        s.Save();
        if (!pronto) return;
        foreach (var view in new[] { pessoal, empresarial })
        {
            var core = view?.CoreWebView2;
            if (core == null) continue;
            try { core.PostWebMessageAsJson(CfgJson()); await AtualizarScriptCfg(core); } catch { }
        }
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
                    (sender as CoreWebView2)?.PostWebMessageAsJson(CfgJson());
                    break;
                case "play-sound":
                    if (s.SomModo == "personalizado") Sons.Tocar(s.SomArquivo);
                    break;
            }
        }
        catch { }
    }

    // ------------------------------------------------------------------ Notificações

    private void AoReceberNotificacao(ZapAccount conta, CoreWebView2NotificationReceivedEventArgs e)
    {
        var n = e.Notification;
        e.Handled = true; // nós decidimos o que mostrar

        if (!s.Notificacoes) return;

        var titulo = n.Title ?? "";
        var corpo = n.Body ?? "";
        // Janela em primeiro plano: o próprio WhatsApp já mostra a mensagem.
        if (EmPrimeiroPlano && contas.Active == conta) return;

        try { n.ReportShown(); } catch { }
        ultimaNotificacao = n;
        contaNotificacao = conta;
        tray.ShowBalloonTip(5000,
            Cortar(AccountInfo.Label(conta) + (string.IsNullOrWhiteSpace(titulo) ? "" : " · " + titulo), 60),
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
        var aparencia = new ToolStripMenuItem("Tema");
        foreach (var (chave, nome) in Temas)
        {
            var mi = new ToolStripMenuItem(nome) { Checked = s.Tema == chave, Tag = chave };
            mi.Click += (_, _) =>
            {
                s.Tema = chave;
                foreach (ToolStripMenuItem o in aparencia.DropDownItems) o.Checked = (string)o.Tag == chave;
                EnviarCfg();
            };
            aparencia.DropDownItems.Add(mi);
        }
        var sons = MontarMenuSons();
        var opcoes = new ToolStripMenuItem("Opções");
        opcoes.DropDownItems.AddRange(new ToolStripItem[] { miNotif, miBandeja, miIniciar });

        miUsoMem = new ToolStripMenuItem("Uso de memória: —") { Enabled = false };
        var miRecarregar = new ToolStripMenuItem("Recarregar WhatsApp", null, (_, _) => { try { web.CoreWebView2?.Reload(); } catch { } });
        var miAtalhos = new ToolStripMenuItem("Atalhos…", null, (_, _) => MostrarAtalhos());
        var miSair = new ToolStripMenuItem("Sair (libera toda a memória)", null, (_, _) => SairDoApp());

        menu.Items.AddRange(new ToolStripItem[]
        {
            miAbrir, new ToolStripSeparator(),
            aparencia, sons, desempenho, opcoes, miUsoMem, new ToolStripSeparator(),
            miRecarregar, miAtalhos, miSair
        });
        menu.Opening += (_, _) => miUsoMem.Text = "Uso de memória: " + UsoMemoria();

        tray.Icon = icone;
        tray.Text = "KorvaneZAP";
        tray.ContextMenuStrip = menu;
        tray.Visible = true;
        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) AlternarJanela(); };
        tray.BalloonTipClicked += async (_, _) =>
        {
            ShowFromTray();
            var n = ultimaNotificacao;
            var conta = contaNotificacao;
            ultimaNotificacao = null;
            if (n != null) await SelecionarConta(conta);
            try { n?.ReportClicked(); } catch { }
        };
    }

    private ToolStripMenuItem MontarMenuSons()
    {
        var menu = new ToolStripMenuItem("Som de mensagem");
        var miPadrao = new ToolStripMenuItem("Som padrão do WhatsApp");
        var miCustom = new ToolStripMenuItem("Som personalizado");
        var miMudo = new ToolStripMenuItem("Sem som");
        var miEscolher = new ToolStripMenuItem("Escolher arquivo de som…");
        var miTestar = new ToolStripMenuItem("Testar som personalizado", null, (_, _) => Sons.Tocar(s.SomArquivo));
        void Marcar()
        {
            var temArquivo = Sons.Valido(s.SomArquivo);
            if (s.SomModo == "personalizado" && !temArquivo) s.SomModo = "padrao";
            miPadrao.Checked = s.SomModo == "padrao";
            miCustom.Checked = s.SomModo == "personalizado";
            miMudo.Checked = s.SomModo == "mudo";
            miCustom.Enabled = miTestar.Enabled = temArquivo;
            miCustom.Text = temArquivo ? "Som personalizado (" + Path.GetFileName(s.SomArquivo) + ")" : "Som personalizado (nenhum arquivo)";
        }
        void Modo(string m) { s.SomModo = m; Marcar(); EnviarCfg(); }
        miPadrao.Click += (_, _) => Modo("padrao");
        miCustom.Click += (_, _) => Modo("personalizado");
        miMudo.Click += (_, _) => Modo("mudo");
        miEscolher.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Title = "Escolha o som de mensagem", Filter = "Áudio (*.mp3;*.wav)|*.mp3;*.wav" };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            var copia = Sons.Importar(dlg.FileName);
            if (copia == null) { Aviso("Arquivo inválido. Use MP3 ou WAV de até 2 MB."); return; }
            s.SomArquivo = copia;
            Modo("personalizado");
            Sons.Tocar(copia);
        };
        menu.DropDownItems.AddRange(new ToolStripItem[] { miPadrao, miCustom, miMudo, new ToolStripSeparator(), miEscolher, miTestar });
        menu.DropDownOpening += (_, _) => Marcar();
        Marcar();
        return menu;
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
            AplicarMemoria();
            AgendarLimpeza(2500);
        }
    }

    // ---- Economia em segundo plano ----
    // Minimizado, na bandeja ou há mais de 1 minuto atrás de outras janelas:
    // o motor vai para o modo de memória baixa e a RAM ociosa de TODOS os
    // processos do WebView2 é devolvida ao Windows (volta sob demanda).
    private readonly System.Windows.Forms.Timer timerInativo = new() { Interval = 15_000 };
    private DateTime ultimoPrimeiroPlano = DateTime.Now;
    private readonly System.Windows.Forms.Timer timerLimpeza = new();
    private bool inativo;

    private void AoAtivar()
    {
        ultimoPrimeiroPlano = DateTime.Now;
        timerLimpeza.Stop();
        if (inativo) { inativo = false; AplicarMemoria(); }
    }

    private void AoDesativar()
    {
        ultimoPrimeiroPlano = DateTime.Now;
    }

    // Verificação periódica (não depende de a janela já ter recebido foco).
    private void AoFicarInativo()
    {
        if (EmPrimeiroPlano) { ultimoPrimeiroPlano = DateTime.Now; return; }
        if (!s.EconomiaAoOcultar || !pronto || inativo) return;
        if ((DateTime.Now - ultimoPrimeiroPlano).TotalSeconds < 60) return;
        inativo = true;
        AplicarMemoria();
        AgendarLimpeza(2500);
    }

    private void AgendarLimpeza(int ms)
    {
        timerLimpeza.Stop();
        timerLimpeza.Interval = ms;
        timerLimpeza.Start();
    }

    private void LimparMemoriaProcessos()
    {
        timerLimpeza.Stop();
        if (EmPrimeiroPlano && !inativo) return;
        try { SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, -1, -1); } catch { }
        var ids = new HashSet<int>();
        foreach (var view in new[] { pessoal, empresarial })
        {
            try
            {
                var env = view?.CoreWebView2?.Environment;
                if (env == null) continue;
                foreach (var info in env.GetProcessInfos()) ids.Add(info.ProcessId);
            }
            catch { }
        }
        foreach (var id in ids)
        {
            try { using var p = Process.GetProcessById(id); SetProcessWorkingSetSize(p.Handle, -1, -1); } catch { }
        }
        // repete de tempos em tempos enquanto continuar em segundo plano
        if (s.EconomiaAoOcultar) AgendarLimpeza(5 * 60_000);
    }

    private void ModoNormal()
    {
        inativo = false;
        timerLimpeza.Stop();
        AplicarMemoria();
    }

    private void AplicarMemoria()
    {
        foreach (var view in new[] { pessoal, empresarial })
        {
            try
            {
                if (view?.CoreWebView2 == null) continue;
                var reduzir = s.EconomiaAoOcultar && (inativo || !Visible || WindowState == FormWindowState.Minimized || view != web);
                view.CoreWebView2.MemoryUsageTargetLevel = reduzir ? CoreWebView2MemoryUsageTargetLevel.Low : CoreWebView2MemoryUsageTargetLevel.Normal;
            }
            catch { }
        }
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
        var t = contas.BusinessActive && !empresaPronta ? "" : web.CoreWebView2?.DocumentTitle ?? "";
        var m = System.Text.RegularExpressions.Regex.Match(t, @"^\(\d+\)");
        Text = (m.Success ? m.Value + " " : "") + "KorvaneZAP · " + AccountInfo.Label(contas.Active);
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
        if (disposing) { tray.Dispose(); Sons.Fechar(); }
        base.Dispose(disposing);
    }
}
