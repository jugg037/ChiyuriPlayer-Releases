using ChiyuriPlayer.PC.Services;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("TEST FAILED: " + message);
    Console.WriteLine("PASS: " + message);
}

var root = Path.Combine(Path.GetTempPath(), "ChiyuriPlayer.Tests", Guid.NewGuid().ToString("N"));
var nested = Path.Combine(root, "Albums", "Album A");
Directory.CreateDirectory(nested);

try
{
    File.WriteAllText(Path.Combine(root, "root-track.mp3"), "audio");
    File.WriteAllText(Path.Combine(nested, "nested-video.mkv"), "video");
    File.WriteAllText(Path.Combine(nested, "ignore.txt"), "not media");

    var library = new MediaLibrary();
    var entries = await library.ScanAsync(new[] { root, root, nested });

    Check(entries.Count == 2, "scans supported audio and video files exactly once");
    Check(entries.Any(x => x.Name == "root-track.mp3" && x.Kind == "Аудио"),
        "classifies audio correctly");
    Check(entries.Any(x => x.Name == "nested-video.mkv" && x.Kind == "Видео"),
        "classifies video correctly");
    Check(entries.All(x => x.Size > 0), "returns file sizes");
    Check(entries.SequenceEqual(entries.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)),
        "sorts the media library deterministically");

    using var cancellation = new CancellationTokenSource();
    cancellation.Cancel();
    var cancelled = false;
    try
    {
        await library.ScanAsync(new[] { root }, cancellation.Token);
    }
    catch (OperationCanceledException)
    {
        cancelled = true;
    }

    Check(cancelled, "honours cancellation before scanning");
    Console.WriteLine("All media-library checks passed.");
}
finally
{
    try { Directory.Delete(root, true); } catch { }
}
