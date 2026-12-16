using System.IO;

namespace ChiyuriPlayer.PC.Services;

public sealed record MediaEntry(string Name, string Path, string Kind, long Size)
{
    public string DisplaySize => $"{Size / 1024d / 1024d:0.0} MB";
}

public sealed class MediaLibrary
{
    private static readonly HashSet<string> Audio = new(StringComparer.OrdinalIgnoreCase)
        { ".mp3", ".flac", ".wav", ".m4a", ".aac", ".ogg", ".opus", ".wma", ".aiff" };
    private static readonly HashSet<string> Video = new(StringComparer.OrdinalIgnoreCase)
        { ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".webm", ".m4v", ".mpeg", ".mpg" };

    public async Task<IReadOnlyList<MediaEntry>> ScanAsync(IEnumerable<string> roots, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(roots);
        var found = new Dictionary<string, MediaEntry>(StringComparer.OrdinalIgnoreCase);
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        await Task.Run(() =>
        {
            foreach (var candidate in roots)
            {
                token.ThrowIfCancellationRequested();
                if (string.IsNullOrWhiteSpace(candidate)) continue;

                string root;
                try { root = Path.GetFullPath(candidate); }
                catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException) { continue; }
                if (!Directory.Exists(root) || !visited.Add(root)) continue;

                var pending = new Stack<string>();
                pending.Push(root);
                while (pending.Count > 0)
                {
                    token.ThrowIfCancellationRequested();
                    var dir = pending.Pop();
                    try
                    {
                        var attributes = File.GetAttributes(dir);
                        if ((attributes & FileAttributes.ReparsePoint) != 0) continue;

                        foreach (var file in Directory.EnumerateFiles(dir))
                        {
                            token.ThrowIfCancellationRequested();
                            try
                            {
                                var ext = Path.GetExtension(file);
                                if (!Audio.Contains(ext) && !Video.Contains(ext)) continue;
                                var info = new FileInfo(file);
                                if (!info.Exists) continue;
                                found.TryAdd(info.FullName, new MediaEntry(
                                    info.Name, info.FullName, Audio.Contains(ext) ? "Аудио" : "Видео", info.Length));
                            }
                            catch (IOException) { }
                            catch (UnauthorizedAccessException) { }
                        }

                        foreach (var child in Directory.EnumerateDirectories(dir))
                        {
                            token.ThrowIfCancellationRequested();
                            try
                            {
                                var fullChild = Path.GetFullPath(child);
                                if (visited.Add(fullChild) &&
                                    (File.GetAttributes(fullChild) & FileAttributes.ReparsePoint) == 0)
                                    pending.Push(fullChild);
                            }
                            catch (IOException) { }
                            catch (UnauthorizedAccessException) { }
                        }
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }, token);

        return found.Values.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }
}
