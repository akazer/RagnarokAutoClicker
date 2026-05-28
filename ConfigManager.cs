using System.Text.Json;
using System.Text.Json.Serialization;

namespace RagnarokAutoClicker;

public class AppConfig
{
    public List<Macro> Macros          { get; set; } = [];
    public ushort      ToggleHotkeyVk  { get; set; } = (ushort)Keys.F6;
    public string      ToggleHotkeyName { get; set; } = "F6";
    public HpConfig    HpConfig        { get; set; } = new();
}

public static class ConfigManager
{
    private static readonly JsonSerializerOptions _opts = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static void Save(AppConfig config, string path) =>
        File.WriteAllText(path, JsonSerializer.Serialize(config, _opts));

    public static AppConfig Load(string path)
    {
        if (!File.Exists(path)) return new AppConfig();
        return JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(path), _opts) ?? new AppConfig();
    }
}
