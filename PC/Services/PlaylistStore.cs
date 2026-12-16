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
                if (playlist is not null) result.Add(playlist);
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
        var safeName = string.Concat(playlist.Name.Trim().Select(c =>
            Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        var target = Path.Combine(_root, safeName + ".json");
        var temp = target + ".tmp";
        await using (var stream = File.Create(temp))
            await JsonSerializer.SerializeAsync(stream, playlist, JsonOptions, token);
        File.Move(temp, target, true);
    }

    public async Task DeleteAsync(string name)
    {
        var safeName = string.Concat(name.Trim().Select(c =>
            Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        var target = Path.Combine(_root, safeName + ".json");
        await Task.Run(() => { if (File.Exists(target)) File.Delete(target); });
    }
}
