using System.IO;
using System.Text.Json;

namespace AnimeScreenSaver;

public sealed record Settings
{
    public double IdleMinutes { get; set; } = 5;
    public string Filter { get; set; } = "Ambos";
    public bool Muted { get; set; } = true;
    public int Volume { get; set; } = 50;
    public int ChangeSeconds { get; set; } = 0;
    public int HistorySize { get; set; } = 30;
    public int CacheMegabytes { get; set; } = 1024;
    public static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AnimeScreenSaver");
    public static Settings Load()
    {
        try { var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(Path.Combine(Root, "settings.json"))) ?? new(); s.Validate(); return s; }
        catch { return new(); }
    }
    public void Validate()
    {
        IdleMinutes = Math.Clamp(double.IsFinite(IdleMinutes) ? IdleMinutes : 5, 0.1, 1440);
        Volume = Math.Clamp(Volume, 0, 100); ChangeSeconds = Math.Clamp(ChangeSeconds, 0, 3600);
        HistorySize = Math.Clamp(HistorySize, 0, 500); CacheMegabytes = Math.Clamp(CacheMegabytes, 256, 16384);
        if (Filter is not ("Ambos" or "OP" or "ED")) Filter = "Ambos";
    }
    public void Save()
    {
        Validate(); Directory.CreateDirectory(Root);
        var path = Path.Combine(Root, "settings.json");
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(path + ".tmp", path, true);
    }
}
public sealed record Theme(string Id, string Anime, string Type, string Song, string Artists, string Url);

public sealed class ThemeSelector
{
    private readonly Queue<string> recent = new();
    public Theme Choose(IReadOnlyList<Theme> themes, int history)
    {
        if (themes.Count == 0) throw new InvalidOperationException("No hay temas disponibles para este filtro.");
        var candidates = themes.Where(t => !recent.Contains(t.Id)).ToArray();
        // Reduce history only when the entire available pool has been exhausted.
        while (candidates.Length == 0 && recent.Count > 0) { recent.Dequeue(); candidates = themes.Where(t => !recent.Contains(t.Id)).ToArray(); }
        var selected = candidates[Random.Shared.Next(candidates.Length)];
        recent.Enqueue(selected.Id); while (recent.Count > history) recent.Dequeue();
        return selected;
    }
}

