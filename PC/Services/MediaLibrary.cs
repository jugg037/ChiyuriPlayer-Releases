using System.Collections.ObjectModel;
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
        var found = new List<MediaEntry>();
        await Task.Run(() =>
        {
            foreach (var root in roots.Where(Directory.Exists))
            {
                token.ThrowIfCancellationRequested();
                var pending = new Stack<string>();
                pending.Push(root);
                while (pending.Count > 0)
                {
                    token.ThrowIfCancellationRequested();
                    var dir = pending.Pop();
                    try
                    {
                        foreach (var file in Directory.EnumerateFiles(dir))
                        {
                            var ext = Path.GetExtension(file);
                            if (Audio.Contains(ext) || Video.Contains(ext))
                            {
                                try
                                {
                                    var info = new FileInfo(file);
                                    found.Add(new(info.Name, file, Audio.Contains(ext) ? "Аудио" : "Видео", info.Length));
                                }
                                catch (IOException) { }
                                catch (UnauthorizedAccessException) { }
                            }
                        }
                        foreach (var child in Directory.EnumerateDirectories(dir))
                            try { pending.Push(child); } catch (UnauthorizedAccessException) { }
                    }
                    catch (UnauthorizedAccessException) { }
                    catch (IOException) { }
                }
            }
        }, token);
        return found.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }
}