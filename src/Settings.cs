using System.Text.Json;

namespace KorvaneZAP;

public class Settings
{
    // Desempenho
    public bool EconomiaAoOcultar { get; set; } = true;   // memória "Low" quando minimizado/bandeja
    public bool ReduzirAnimacoes { get; set; } = true;

    // Janela / comportamento
    public bool FecharParaBandeja { get; set; } = true;
    public bool IniciarComWindows { get; set; } = false;
    public bool BusinessEnabled { get; set; }
    public bool BusinessActive { get; set; }
    public bool Notificacoes { get; set; } = true;
    public int X { get; set; } = -1;
    public int Y { get; set; } = -1;
    public int W { get; set; } = 1200;
    public int H { get; set; } = 800;
    public bool Maximizada { get; set; } = false;

    // Aparência e sons
    public string Tema { get; set; } = "padrao";          // chave de tema do inject.js
    public string SomModo { get; set; } = "padrao";       // padrao | personalizado | mudo
    public string SomArquivo { get; set; } = "";          // cópia em dados\sons

    // Tudo fica ao lado do executável (app portátil): ...\KorvaneZAP\dados
    public static string Dados => Path.Combine(AppContext.BaseDirectory, "dados");
    public static string Pasta => Dados;
    private static string Arquivo => Path.Combine(Pasta, "config.json");
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static Settings Load()
    {
        try
        {
            if (File.Exists(Arquivo))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(Arquivo)) ?? new Settings();
        }
        catch { }
        return new Settings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Pasta);
            var tmp = Arquivo + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
            File.Move(tmp, Arquivo, true);
        }
        catch { }
    }

}
