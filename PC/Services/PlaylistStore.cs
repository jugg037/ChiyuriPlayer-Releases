using System.IO;
using System.Text.Json;

namespace ChiyuriPlayer.PC.Services;

public sealed record PlaylistData(string Name, IReadOnlyList<string> Tracks);

public sealed class PlaylistStore
{
    private readonly string _root = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ChiyuriPlayer", "Playlists");

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public async Task<IReadOnlyList<PlaylistData>> LoadAllAsync(CancellationToken token = default)
    {
        Directory.CreateDirectory(_root);
        var result = new List<PlaylistData>();
        foreach (var file in Directory.EnumerateFiles(_root, "*.json"))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                await using var stream = File.OpenRead(file);
                var playlist = await JsonSerializer.DeserializeAsync<PlaylistData>(stream, JsonOptions, token);
                if (playlist is not null && !string.IsNullOrWhiteSpace(playlist.Name))
                    result.Add(playlist with
                    {
                        Tracks = (playlist.Tracks ?? Array.Empty<string>())
                            .Where(x => !string.IsNullOrWhiteSpace(x)).ToArray()
                    });
            }
            catch (JsonException) { }
            catch (IOException) { }
        }
        return result.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    public async Task SaveAsync(PlaylistData playlist, CancellationToken token = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(playlist.Name);
        Directory.CreateDirectory(_root);
        var safeName = NormalizeName(playlist.Name);
        var target = Path.Combine(_root, safeName + ".json");
        var temp = target + ".tmp";
        try
        {
            await using (var stream = File.Create(temp))
                await JsonSerializer.SerializeAsync(stream, playlist, JsonOptions, token);
            File.Move(temp, target, true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    public async Task DeleteAsync(string name)
    {
        var safeName = NormalizeName(name);
        var target = Path.Combine(_root, safeName + ".json");
        await Task.Run(() => { if (File.Exists(target)) File.Delete(target); });
    }

    private static string NormalizeName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var safe = string.Concat(name.Trim().Select(c =>
            Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        safe = safe.Trim().TrimEnd('.');
        if (safe.Length > 80) safe = safe[..80];
        if (string.IsNullOrWhiteSpace(safe))
            throw new ArgumentException("Название плейлиста не содержит допустимых символов.", nameof(name));

        var stem = Path.GetFileNameWithoutExtension(safe);
        var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
              "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" };
        if (reserved.Contains(stem)) safe = "_" + safe;
        return safe;
    }
}
