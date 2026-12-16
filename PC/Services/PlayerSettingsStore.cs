using System.IO;
using System.Text.Json;

namespace ChiyuriPlayer.PC.Services;

public sealed record PlayerSettings(string[] Folders, int Volume, bool Shuffle, int RepeatMode)
{
    public static PlayerSettings Default => new(Array.Empty<string>(), 80, false, 0);
}

public sealed class PlayerSettingsStore
{
    private readonly string _directory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ChiyuriPlayer");
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public async Task<PlayerSettings> LoadAsync(CancellationToken token = default)
    {
        var path = Path.Combine(_directory, "settings.json");
        if (!File.Exists(path)) return PlayerSettings.Default;
        try
        {
            await using var stream = File.OpenRead(path);
            var loaded = await JsonSerializer.DeserializeAsync<PlayerSettings>(stream, Options, token);
            if (loaded is null) return PlayerSettings.Default;
            return loaded with
            {
                Folders = loaded.Folders ?? Array.Empty<string>(),
                Volume = Math.Clamp(loaded.Volume, 0, 200),
                RepeatMode = loaded.RepeatMode is >= 0 and <= 2 ? loaded.RepeatMode : 0
            };
        }
        catch (JsonException) { return PlayerSettings.Default; }
        catch (IOException) { return PlayerSettings.Default; }
    }

    public async Task SaveAsync(PlayerSettings settings, CancellationToken token = default)
    {
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "settings.json");
        var temp = path + ".tmp";
        try
        {
            await using (var stream = File.Create(temp))
                await JsonSerializer.SerializeAsync(stream, settings, Options, token);
            File.Move(temp, path, true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}
