using System.IO;
using System.Net.Http;
using System.Text.Json;

namespace AnimeScreenSaver;

public sealed class ThemeService : IDisposable
{
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(90) };
    private readonly ThemeSelector selector = new();
    private List<Theme> catalog = new();
    public string CacheDirectory { get; } = Path.Combine(Settings.Root, "videos");
    public ThemeService() { http.DefaultRequestHeaders.Accept.ParseAdd("application/json"); http.DefaultRequestHeaders.UserAgent.ParseAdd("AnisonIdle/1.0"); Directory.CreateDirectory(CacheDirectory); }
    public async Task InitializeAsync(CancellationToken ct)
    {
        var file = Path.Combine(Settings.Root, "catalog-graphql-v1.json");
        try { catalog = JsonSerializer.Deserialize<List<Theme>>(await File.ReadAllTextAsync(file, ct)) ?? new(); } catch (IOException) { } catch (JsonException) { }
        if (catalog.Count > 0 && File.GetLastWriteTimeUtc(file) > DateTime.UtcNow.AddDays(-7)) return;
        var loaded = new List<Theme>();
        try
        {
            using var response = await FetchCatalogAsync(ct);
            ParseGraphQl(response.RootElement, loaded);
            if (loaded.Count == 0) throw new JsonException("La API respondió sin temas con vídeos compatibles.");
            catalog = loaded.DistinctBy(t => t.Id).ToList(); await File.WriteAllTextAsync(file, JsonSerializer.Serialize(catalog), ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException or IOException)
        {
            if (ct.IsCancellationRequested) throw;
            Diagnostics.Log(ex);
            // A later failed page must not discard successfully loaded earlier pages.
            if (loaded.Count > 0)
            {
                catalog = catalog.Concat(loaded).DistinctBy(t => t.Id).ToList();
                await File.WriteAllTextAsync(file, JsonSerializer.Serialize(catalog), ct);
            }
            if (catalog.Count == 0) throw new InvalidOperationException("No se pudo cargar AnimeThemes: " + ex.Message, ex);
        }
    }
    public const string CatalogQuery = """
        query ScreenSaverCatalog {
          animethemeShuffle(first: 100, spoiler: false) {
            id slug
            anime { title { romaji } }
            song { title { romaji native } performances { artist { name { main } } } }
            animethemeentries { id nsfw spoiler videos { nodes { link resolution } } }
          }
        }
        """;
    private async Task<JsonDocument> FetchCatalogAsync(CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://graphql.animethemes.moe/")
        {
            Content = new StringContent(JsonSerializer.Serialize(new { query = CatalogQuery }), System.Text.Encoding.UTF8, "application/json")
        };
        using var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"La API GraphQL de AnimeThemes devolvió HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).", null, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
    }
    public static void ParseGraphQl(JsonElement root, List<Theme> output)
    {
        if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Array && errors.GetArrayLength() > 0)
            throw new JsonException("Error GraphQL: " + string.Join("; ", errors.EnumerateArray().Select(e => Str(e, "message"))));
        if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("animethemeShuffle", out var themes) || themes.ValueKind != JsonValueKind.Array)
            throw new JsonException("Respuesta GraphQL sin lista de temas.");
        // Normalize the GraphQL connections and multilingual fields into our internal parser.
        var anime = new List<object>();
        foreach (var theme in themes.EnumerateArray())
        {
            var name = theme.GetProperty("anime").GetProperty("title").GetProperty("romaji").GetString() ?? "";
            object? song = null;
            if (theme.TryGetProperty("song", out var s) && s.ValueKind == JsonValueKind.Object)
            {
                var title = s.GetProperty("title");
                var romaji = Str(title, "romaji");
                song = new { title = string.IsNullOrWhiteSpace(romaji) ? Str(title, "native") : romaji,
                    artists = Items(s, "performances").Select(p => new { name = p.GetProperty("artist").GetProperty("name").GetProperty("main").GetString() }).ToArray() };
            }
            var entries = Items(theme, "animethemeentries").Select(e => new {
                id = Str(e, "id"), nsfw = e.GetProperty("nsfw").GetBoolean(), spoiler = e.GetProperty("spoiler").GetBoolean(),
                videos = Items(e.GetProperty("videos"), "nodes").ToArray()
            }).ToArray();
            anime.Add(new { name, animethemes = new[] { new { id = Str(theme, "id"), slug = Str(theme, "slug"), song, animethemeentries = entries } } });
        }
        using var normalized = JsonDocument.Parse(JsonSerializer.Serialize(new { anime }));
        Parse(normalized.RootElement, output);
    }
    private static string Str(JsonElement e, string key) => e.TryGetProperty(key, out var v) ? v.ToString() : "";
    private static IEnumerable<JsonElement> Items(JsonElement e, string key) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().ToArray() : Array.Empty<JsonElement>();
    public static void Parse(JsonElement root, List<Theme> output)
    {
        foreach (var anime in Items(root, "anime")) foreach (var theme in Items(anime, "animethemes"))
        {
            string song = "", artists = "";
            if (theme.TryGetProperty("song", out var s) && s.ValueKind == JsonValueKind.Object)
            { song = Str(s, "title"); artists = string.Join(", ", Items(s, "artists").Select(a => Str(a, "name"))); }
            foreach (var entry in Items(theme, "animethemeentries"))
            {
                // Exclude explicitly flagged spoilers and adult entries.
                if (Str(entry, "spoiler") is "True" or "1" || Str(entry, "nsfw") is "True" or "1") continue;
                var video = Items(entry, "videos").OrderByDescending(v => int.TryParse(Str(v, "resolution"), out var r) ? r : 0).FirstOrDefault();
                if (video.ValueKind != JsonValueKind.Object) continue;
                var url = Str(video, "link");
                if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https" || !uri.Host.EndsWith(".animethemes.moe", StringComparison.OrdinalIgnoreCase)) continue;
                output.Add(new(Str(theme, "id") + ":" + Str(entry, "id"), Str(anime, "name"), Str(theme, "slug"), song, artists, url));
            }
        }
    }
    public async Task<(Theme Theme, string Path)> PrepareAsync(Settings settings, CancellationToken ct)
    {
        if (catalog.Count == 0) await InitializeAsync(ct);
        var pool = catalog.Where(t => settings.Filter == "Ambos" || t.Type.StartsWith(settings.Filter, StringComparison.OrdinalIgnoreCase)).ToArray();
        Exception? failure = null;
        for (var attempt = 0; attempt < 6; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            var theme = selector.Choose(pool, settings.HistorySize);
            var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(theme.Url)));
            var path = Path.Combine(CacheDirectory, hash + ".webm");
            try
            {
                if (!File.Exists(path))
                {
                    using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct); deadline.CancelAfter(TimeSpan.FromSeconds(90));
                    var downloadToken = deadline.Token;
                    using var response = await http.GetAsync(theme.Url, HttpCompletionOption.ResponseHeadersRead, downloadToken); response.EnsureSuccessStatusCode();
                    const long max = 250L * 1024 * 1024;
                    if (response.Content.Headers.ContentLength > max) throw new IOException("Vídeo demasiado grande.");
                    try
                    {
                        await using var input = await response.Content.ReadAsStreamAsync(downloadToken);
                        await using var output = File.Create(path + ".part");
                        var buffer = new byte[81920]; long total = 0; int count;
                        while ((count = await input.ReadAsync(buffer, downloadToken)) > 0) { total += count; if (total > max) throw new IOException("Límite de descarga excedido."); await output.WriteAsync(buffer.AsMemory(0, count), downloadToken); }
                        if (total == 0) throw new IOException("Vídeo vacío.");
                    }
                    catch { File.Delete(path + ".part"); throw; }
                    File.Move(path + ".part", path, true);
                }
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow); return (theme, path);
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException or TaskCanceledException)
            { ct.ThrowIfCancellationRequested(); failure = ex; await Task.Delay(1000 * (attempt + 1), ct); }
        }
        throw new IOException("No se ha podido preparar un vídeo.", failure);
    }
    public void Trim(int megabytes, params string[] protectedPaths)
    {
        var files = new DirectoryInfo(CacheDirectory).GetFiles("*.webm").OrderBy(f => f.LastWriteTimeUtc).ToArray(); long size = files.Sum(f => f.Length);
        foreach (var f in files) { if (size <= megabytes * 1024L * 1024) break; if (protectedPaths.Contains(f.FullName)) continue; try { var n = f.Length; f.Delete(); size -= n; } catch (IOException) { } }
    }
    public void Clear() { foreach (var file in Directory.GetFiles(CacheDirectory)) try { File.Delete(file); } catch (IOException) { } }
    public void Dispose() => http.Dispose();
}




