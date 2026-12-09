namespace KorvaneZAP;

internal static class Program
{
    public const string ShowEventName = "KorvaneZAP_MostrarJanela_v1";

    [STAThread]
    private static void Main(string[] args)
    {
        // Uma instância só: se já estiver aberto, pede para a outra aparecer e sai.
        using var mutex = new Mutex(true, "KorvaneZAP_InstanciaUnica_v1", out bool primeira);
        if (!primeira)
        {
            try
            {
                using var ev = EventWaitHandle.OpenExisting(ShowEventName);
                ev.Set();
            }
            catch { }
            return;
        }

        using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);

        MigrarDoZapLeve();
        ApplicationConfiguration.Initialize();
        bool minimizado = args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));
        var form = new MainForm(minimizado);

        // Thread que espera o sinal de "mostrar" vindo de uma segunda instância.
        var t = new Thread(() =>
        {
            while (true)
            {
                showEvent.WaitOne();
                try { form.BeginInvoke(new Action(form.ShowFromTray)); } catch { return; }
            }
        }) { IsBackground = true };
        t.Start();

        Application.Run(form);
    }

    /// <summary>Aproveita login e configurações da versão antiga (ZapLeve), se existirem.</summary>
    private static void MigrarDoZapLeve()
    {
        foreach (var raiz in new[] { Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.LocalApplicationData })
        {
            try
            {
                var antiga = Path.Combine(Environment.GetFolderPath(raiz), "ZapLeve");
                var nova = Path.Combine(Environment.GetFolderPath(raiz), "KorvaneZAP");
                if (Directory.Exists(antiga) && !Directory.Exists(nova)) Directory.Move(antiga, nova);
            }
            catch { }
        }
        try
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
            if (k?.GetValue("ZapLeve") != null)
            {
                k.DeleteValue("ZapLeve", false);
                k.SetValue("KorvaneZAP", $"\"{Environment.ProcessPath}\" --minimized");
            }
        }
        catch { }
    }
}
