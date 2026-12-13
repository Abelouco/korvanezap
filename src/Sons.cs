using System.Runtime.InteropServices;
using System.Text;

namespace KorvaneZAP;

// Toca o som de notificação escolhido pelo usuário (mp3/wav) via MCI do Windows.
// O arquivo é copiado para dados\sons para não depender do original.
public static class Sons
{
    public const long TamanhoMaximo = 2 * 1024 * 1024;
    private const string Alias = "zlsom";
    private static string aberto;
    private static long ultimoTick;

    public static string Pasta => Path.Combine(Settings.Dados, "sons");

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern int mciSendString(string cmd, StringBuilder ret, int retLen, IntPtr hwnd);

    public static bool Valido(string caminho)
    {
        try
        {
            if (string.IsNullOrEmpty(caminho) || !File.Exists(caminho)) return false;
            var ext = Path.GetExtension(caminho).ToLowerInvariant();
            return (ext == ".mp3" || ext == ".wav") && new FileInfo(caminho).Length is > 0 and <= TamanhoMaximo;
        }
        catch { return false; }
    }

    // Copia o arquivo para dados\sons e devolve o novo caminho (ou null).
    public static string Importar(string origem)
    {
        if (!Valido(origem)) return null;
        try
        {
            Directory.CreateDirectory(Pasta);
            var destino = Path.Combine(Pasta, "mensagem" + Path.GetExtension(origem).ToLowerInvariant());
            Fechar();
            foreach (var velho in Directory.GetFiles(Pasta, "mensagem.*")) { try { File.Delete(velho); } catch { } }
            File.Copy(origem, destino, true);
            return destino;
        }
        catch { return null; }
    }

    // Toca o arquivo; ignora chamadas a menos de 300 ms da anterior.
    public static void Tocar(string caminho)
    {
        var agora = Environment.TickCount64;
        if (agora - ultimoTick < 300) return;
        ultimoTick = agora;
        if (!Valido(caminho)) return;
        try
        {
            if (aberto != caminho)
            {
                Fechar();
                var tipo = caminho.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) ? "waveaudio" : "mpegvideo";
                if (mciSendString($"open \"{caminho}\" type {tipo} alias {Alias}", null, 0, IntPtr.Zero) != 0) return;
                aberto = caminho;
            }
            mciSendString($"play {Alias} from 0", null, 0, IntPtr.Zero);
        }
        catch { }
    }

    public static void Fechar()
    {
        if (aberto == null) return;
        try { mciSendString($"close {Alias}", null, 0, IntPtr.Zero); } catch { }
        aberto = null;
    }
}
