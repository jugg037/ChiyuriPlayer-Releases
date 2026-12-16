using System.IO;
using System.Text.Json;

namespace ChiyuriPlayer.PC.Services;

public sealed record EqualizerSettings(bool Enabled, float Preamp, float[] Bands)
{
    public static EqualizerSettings Default => new(true, 0, Array.Empty<float>());
}

public sealed class EqualizerSettingsStore
{
    private readonly string _directory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ChiyuriPlayer");
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public async Task<EqualizerSettings> LoadAsync(CancellationToken token = default)
    {
        var path = Path.Combine(_directory, "equalizer.json");
        if (!File.Exists(path)) return EqualizerSettings.Default;
        try
        {
            await using var stream = File.OpenRead(path);
            var loaded = await JsonSerializer.DeserializeAsync<EqualizerSettings>(stream, Options, token);
            if (loaded is null) return EqualizerSettings.Default;
            return loaded with
            {
                Preamp = float.IsFinite(loaded.Preamp) ? Math.Clamp(loaded.Preamp, -20f, 20f) : 0f,
                Bands = (loaded.Bands ?? Array.Empty<float>())
                    .Select(x => float.IsFinite(x) ? Math.Clamp(x, -20f, 20f) : 0f)
                    .Take(32).ToArray()
            };
        }
        catch (JsonException) { return EqualizerSettings.Default; }
        catch (IOException) { return EqualizerSettings.Default; }
    }

    public async Task SaveAsync(EqualizerSettings settings, CancellationToken token = default)
    {
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "equalizer.json");
        var temp = path + ".tmp";
        var safe = settings with
        {
            Preamp = float.IsFinite(settings.Preamp) ? Math.Clamp(settings.Preamp, -20f, 20f) : 0f,
            Bands = (settings.Bands ?? Array.Empty<float>())
                .Select(x => float.IsFinite(x) ? Math.Clamp(x, -20f, 20f) : 0f)
                .Take(32).ToArray()
        };
        try
        {
            await using (var stream = File.Create(temp))
                await JsonSerializer.SerializeAsync(stream, safe, Options, token);
            File.Move(temp, path, true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}
