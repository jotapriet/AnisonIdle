using System.IO;

namespace AnimeScreenSaver;
internal static class Diagnostics
{
    public static void Log(Exception error)
    {
        try
        {
            Directory.CreateDirectory(Settings.Root);
            var path = Path.Combine(Settings.Root, "errors.log");
            if (File.Exists(path) && new FileInfo(path).Length > 1024 * 1024) File.Move(path, path + ".previous", true);
            File.AppendAllText(path, $"{DateTimeOffset.Now:O}\n{error}\n\n");
        }
        catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}

