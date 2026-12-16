using System.IO;

namespace ChiyuriPlayer.PC.Services;

public sealed class PlaylistImportService
{
    private static readonly HashSet<string> NetworkSchemes = new(StringComparer.OrdinalIgnoreCase)
        { "http", "https", "rtsp", "rtmp", "udp", "tcp", "mms", "smb", "ftp" };

    private static readonly HashSet<string> MediaExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".mp3", ".flac", ".wav", ".m4a", ".aac", ".ogg", ".opus", ".wma", ".aiff",
            ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".webm", ".m4v", ".mpeg", ".mpg"
        };

    public IReadOnlyList<string> ReadEntries(string playlistPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(playlistPath);
        var fullPlaylistPath = Path.GetFullPath(playlistPath);
        if (!File.Exists(fullPlaylistPath))
            throw new FileNotFoundException("Файл плейлиста не найден.", fullPlaylistPath);

        var extension = Path.GetExtension(fullPlaylistPath);
        if (!new[] { ".m3u", ".m3u8", ".pls" }.Contains(extension, StringComparer.OrdinalIgnoreCase))
            throw new NotSupportedException("Поддерживаются только файлы M3U, M3U8 и PLS.");

        var baseDirectory = Path.GetDirectoryName(fullPlaylistPath) ?? Environment.CurrentDirectory;
        var rawEntries = extension.Equals(".pls", StringComparison.OrdinalIgnoreCase)
            ? ReadPlsEntries(fullPlaylistPath)
            : ReadM3uEntries(fullPlaylistPath);

        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in rawEntries)
        {
            var value = raw.Trim().Trim('"').TrimStart('\uFEFF');
            if (value.Length == 0) continue;

            string candidate;
            if (Uri.TryCreate(value, UriKind.Absolute, out var uri))
            {
                if (uri.IsFile)
                {
                    candidate = uri.LocalPath;
                }
                else if (NetworkSchemes.Contains(uri.Scheme) && string.IsNullOrEmpty(uri.UserInfo))
                {
                    candidate = uri.AbsoluteUri;
                }
                else if (value.Contains("://", StringComparison.Ordinal))
                {
                    continue;
                }
                else
                {
                    candidate = ResolveLocalPath(value, baseDirectory);
                }
            }
            else
            {
                candidate = ResolveLocalPath(value, baseDirectory);
            }

            if (Uri.TryCreate(candidate, UriKind.Absolute, out var candidateUri) &&
                NetworkSchemes.Contains(candidateUri.Scheme) &&
                string.IsNullOrEmpty(candidateUri.UserInfo))
            {
                candidate = candidateUri.AbsoluteUri;
            }
            else
            {
                if (!MediaExtensions.Contains(Path.GetExtension(candidate))) continue;
                if (!File.Exists(candidate)) continue;
            }

            if (seen.Add(candidate)) result.Add(candidate);
        }

        return result;
    }

    private static string ResolveLocalPath(string value, string baseDirectory)
    {
        var path = Path.IsPathRooted(value) ? value : Path.Combine(baseDirectory, value);
        return Path.GetFullPath(path);
    }

    private static IReadOnlyList<string> ReadM3uEntries(string path)
    {
        return File.ReadLines(path)
            .Select(x => x.Trim().TrimStart('\uFEFF'))
            .Where(x => x.Length > 0 && !x.StartsWith('#'))
            .ToArray();
    }

    private static IReadOnlyList<string> ReadPlsEntries(string path)
    {
        var entries = new List<(int Order, string Value)>();
        foreach (var line in File.ReadLines(path))
        {
            var trimmed = line.Trim();
            if (!trimmed.StartsWith("File", StringComparison.OrdinalIgnoreCase)) continue;
            var equals = trimmed.IndexOf('=');
            if (equals <= 4) continue;

            var orderText = trimmed.Substring(4, equals - 4);
            if (int.TryParse(orderText, out var order) && order > 0)
                entries.Add((order, trimmed[(equals + 1)..].Trim()));
        }

        return entries.OrderBy(x => x.Order).Select(x => x.Value).ToArray();
    }
}
