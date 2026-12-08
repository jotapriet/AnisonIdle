using AnimeScreenSaver;
using System.Text.Json;

static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
var selector = new ThemeSelector();
var pool = Enumerable.Range(1, 10).Select(i => new Theme(i.ToString(), "Anime", "OP1", "Song", "Artist", "https://v.animethemes.moe/test.webm")).ToArray();
var selected = Enumerable.Range(0, 10).Select(_ => selector.Choose(pool, 9).Id).ToArray();
Check(selected.Distinct().Count() == 10, "History repeated before exhaustion");
for (int i = 0; i < 50; i++) selector.Choose(pool, 500);
try { selector.Choose(Array.Empty<Theme>(), 30); throw new Exception("Empty selection accepted"); } catch (InvalidOperationException) { }
using var doc = JsonDocument.Parse("""
{"anime":[{"name":"Example","animethemes":[{"id":1,"slug":"OP1","song":{"title":"Song","artists":[{"name":"Artist"}]},"animethemeentries":[{"id":2,"spoiler":false,"nsfw":false,"videos":[{"link":"https://v.animethemes.moe/test.webm","resolution":1080}]},{"id":3,"spoiler":true,"videos":[{"link":"https://v.animethemes.moe/spoiler.webm"}]},{"id":4,"videos":[{"link":"https://evil.example/test.webm"}]}]}]}]}
""");
var parsed = new List<Theme>(); ThemeService.Parse(doc.RootElement, parsed);
Check(parsed.Count == 1 && parsed[0].Artists == "Artist" && parsed[0].Type == "OP1", "Unexpected API parsing");
var settings = new Settings { IdleMinutes = double.NaN, Volume = 999, Filter = "bad" }; settings.Validate();
Check(settings.IdleMinutes == 5 && settings.Volume == 100 && settings.Filter == "Ambos", "Invalid settings not normalized");
Console.WriteLine("All smoke tests passed.");

// The current API is GraphQL: connections use videos.nodes and titles are objects.
using (var graph = JsonDocument.Parse("""
{"data":{"animethemeShuffle":[{"id":1,"slug":"ED2","anime":{"title":{"romaji":"Graph Anime"}},"song":{"title":{"romaji":null,"native":"Native Song"},"performances":[{"artist":{"name":{"main":"Singer"}}}]},"animethemeentries":[{"id":2,"nsfw":false,"spoiler":false,"videos":{"nodes":[{"link":"https://v.animethemes.moe/test.webm","resolution":1080}]}}]}]}}
"""))
{
    var result = new List<Theme>(); ThemeService.ParseGraphQl(graph.RootElement, result);
    Check(result.Count == 1 && result[0].Anime == "Graph Anime" && result[0].Song == "Native Song" && result[0].Artists == "Singer", "GraphQL mapping failed");
}
using (var error = JsonDocument.Parse("""{"errors":[{"message":"Invalid query"}]}"""))
{
    try { ThemeService.ParseGraphQl(error.RootElement, new()); throw new Exception("GraphQL errors ignored"); } catch (JsonException) { }
}
if (args.Contains("--live"))
{
    using var client = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(90) };
    client.DefaultRequestHeaders.UserAgent.ParseAdd("AnisonIdle/1.0");
    client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
    using var response = await client.PostAsync("https://graphql.animethemes.moe/", new System.Net.Http.StringContent(JsonSerializer.Serialize(new { query = ThemeService.CatalogQuery }), System.Text.Encoding.UTF8, "application/json"));
    response.EnsureSuccessStatusCode();
    using var live = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    var result = new List<Theme>(); ThemeService.ParseGraphQl(live.RootElement, result);
    Check(result.Count > 0, "Live API returned no usable themes");
    Console.WriteLine($"Live GraphQL: {result.Count} usable themes.");
    using var video = await client.GetAsync(result[0].Url);
    video.EnsureSuccessStatusCode();
    var bytes = await video.Content.ReadAsByteArrayAsync();
    Check(bytes.Length > 4 && bytes[0] == 0x1a && bytes[1] == 0x45 && bytes[2] == 0xdf && bytes[3] == 0xa3, "Downloaded content is not WebM/Matroska");
    Console.WriteLine($"Live video: {bytes.Length:N0} bytes, WebM signature OK.");
}
Console.WriteLine("GraphQL tests passed.");


