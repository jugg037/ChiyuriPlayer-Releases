using System.Net;
using System.Text;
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
    var audioPath = Path.Combine(root, "root-track.mp3");
    var videoPath = Path.Combine(nested, "nested-video.mkv");
    File.WriteAllText(audioPath, "audio");
    File.WriteAllText(videoPath, "video");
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

    var import = new PlaylistImportService();
    var m3uPath = Path.Combine(root, "import.m3u");
    File.WriteAllText(m3uPath, string.Join(Environment.NewLine, new[]
    {
        "#EXTM3U",
        "#EXTINF:123,Track",
        "root-track.mp3",
        "Albums/Album A/nested-video.mkv",
        "root-track.mp3",
        "https://example.invalid/live/channel.m3u8",
        "https://user:password@example.invalid/private.mp3"
    }), new UTF8Encoding(false));

    var m3uEntries = import.ReadEntries(m3uPath);
    Check(m3uEntries.Count == 3, "imports local and network M3U entries and removes duplicates");
    Check(Path.GetFullPath(m3uEntries[0]) == Path.GetFullPath(audioPath),
        "resolves M3U relative paths against the playlist directory");
    Check(m3uEntries[2] == "https://example.invalid/live/channel.m3u8",
        "preserves supported network streams and rejects credential-bearing URLs");

    var plsPath = Path.Combine(root, "import.pls");
    File.WriteAllText(plsPath, string.Join(Environment.NewLine, new[]
    {
        "[playlist]",
        "NumberOfEntries=2",
        "File2=Albums/Album A/nested-video.mkv",
        "Title2=Video",
        "File1=root-track.mp3",
        "Title1=Audio",
        "Version=2"
    }), new UTF8Encoding(false));

    var plsEntries = import.ReadEntries(plsPath);
    Check(plsEntries.Count == 2 && Path.GetFullPath(plsEntries[0]) == Path.GetFullPath(audioPath),
        "imports PLS entries in numeric track order");
}
finally
{
    try { Directory.Delete(root, true); } catch { }
}

var playlistStore = new PlaylistStore();
var playlistName = "CI-" + Guid.NewGuid().ToString("N");
var playlistTracks = new[] { "C:/Media/one.mp3", "D:/Movies/two.mkv" };
try
{
    await playlistStore.SaveAsync(new PlaylistData(playlistName, playlistTracks));
    var all = await playlistStore.LoadAllAsync();
    var saved = all.FirstOrDefault(x => x.Name == playlistName);
    Check(saved is not null, "saves and reloads a named playlist");
    Check(saved!.Tracks.SequenceEqual(playlistTracks), "preserves playlist track order and paths");
}
finally
{
    await playlistStore.DeleteAsync(playlistName);
}
Check(!(await playlistStore.LoadAllAsync()).Any(x => x.Name == playlistName),
    "deletes a playlist without touching media files");

try
{
    await playlistStore.SaveAsync(new PlaylistData("Избранное", new[] { "C:/Media/favorite.mp3" }));
    var favorites = (await playlistStore.LoadAllAsync())
        .FirstOrDefault(x => x.Name == "Избранное");
    Check(favorites?.Tracks.SingleOrDefault() == "C:/Media/favorite.mp3",
        "persists favorites as a dedicated named playlist");
}
finally
{
    await playlistStore.DeleteAsync("Избранное");
}

var settingsStore = new PlayerSettingsStore();
var previousSettings = await settingsStore.LoadAsync();
var testSettings = new PlayerSettings(new[] { root }, 137, true, 2);
try
{
    await settingsStore.SaveAsync(testSettings);
    var restored = await settingsStore.LoadAsync();
    Check(restored.Volume == 137 && restored.Shuffle && restored.RepeatMode == 2,
        "persists volume, shuffle and repeat settings");
    Check(restored.Folders.SequenceEqual(testSettings.Folders),
        "persists media library folders");
}
finally
{
    await settingsStore.SaveAsync(previousSettings);
}

var equalizerStore = new EqualizerSettingsStore();
var previousEqualizer = await equalizerStore.LoadAsync();
var testEqualizer = new EqualizerSettings(true, 4.5f, new[] { -3f, 0f, 8.5f });
try
{
    await equalizerStore.SaveAsync(testEqualizer);
    var restored = await equalizerStore.LoadAsync();
    Check(restored.Enabled && Math.Abs(restored.Preamp - 4.5f) < 0.001f,
        "persists equalizer enabled state and preamp");
    Check(restored.Bands.SequenceEqual(testEqualizer.Bands),
        "persists equalizer band values");
    await equalizerStore.SaveAsync(new EqualizerSettings(true, 99f, new[] { -99f, 0f, 99f }));
    var clamped = await equalizerStore.LoadAsync();
    Check(clamped.Preamp == 20f && clamped.Bands.SequenceEqual(new[] { -20f, 0f, 20f }),
        "clamps equalizer values to supported safe range");
}
finally
{
    await equalizerStore.SaveAsync(previousEqualizer);
}

var webDavXml = """
<?xml version="1.0" encoding="utf-8"?>
<D:multistatus xmlns:D="DAV:">
  <D:response>
    <D:href>/dav/library/</D:href>
    <D:propstat><D:prop><D:resourcetype><D:collection/></D:resourcetype><D:displayname>Library</D:displayname></D:prop><D:status>HTTP/1.1 200 OK</D:status></D:propstat>
  </D:response>
  <D:response>
    <D:href>/dav/library/albums/</D:href>
    <D:propstat><D:prop><D:resourcetype><D:collection/></D:resourcetype><D:displayname>Albums</D:displayname></D:prop><D:status>HTTP/1.1 200 OK</D:status></D:propstat>
  </D:response>
  <D:response>
    <D:href>/dav/library/song.mp3</D:href>
    <D:propstat><D:prop><D:resourcetype/><D:displayname>Song</D:displayname><D:getcontentlength>5242880</D:getcontentlength></D:prop><D:status>HTTP/1.1 200 OK</D:status></D:propstat>
  </D:response>
  <D:response>
    <D:href>/dav/library/readme.txt</D:href>
    <D:propstat><D:prop><D:resourcetype/><D:displayname>Text</D:displayname></D:prop><D:status>HTTP/1.1 200 OK</D:status></D:propstat>
  </D:response>
  <D:response>
    <D:href>https://evil.example/steal.mp3</D:href>
    <D:propstat><D:prop><D:resourcetype/><D:displayname>External</D:displayname></D:prop><D:status>HTTP/1.1 200 OK</D:status></D:propstat>
  </D:response>
</D:multistatus>
""";
var webDavHandler = new StaticWebDavHandler(webDavXml);
using (var webDavClient = new HttpClient(webDavHandler))
using (var webDavService = new WebDavService(webDavClient))
{
    var listed = await webDavService.ListAsync(
        new Uri("https://dav.example.test/dav/library"), "test-user", "secret");
    Check(listed.Count == 2, "WebDAV lists collections and supported media only");
    Check(listed[0].IsCollection && listed[0].Name == "Albums",
        "WebDAV lists folders before media files");
    Check(!listed[1].IsCollection && listed[1].Name == "Song" && listed[1].Size == 5 * 1024 * 1024,
        "WebDAV reads media file metadata and content length");
    Check(webDavHandler.LastDepth == "1", "WebDAV uses Depth: 1 for directory enumeration");
    Check(webDavHandler.LastAuthorization ==
          "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("test-user:secret")),
        "WebDAV sends supplied credentials only in the authorization header");

    var rejectedHttpCredentials = false;
    try
    {
        await webDavService.ListAsync(new Uri("http://dav.example.test/library/"), "test-user", "secret");
    }
    catch (InvalidOperationException) { rejectedHttpCredentials = true; }
    Check(rejectedHttpCredentials, "WebDAV refuses to send credentials over unencrypted HTTP");
    var rejectedUrlCredentials = false;
    try
    {
        await webDavService.ListAsync(new Uri("https://user:secret@dav.example.test/library/"));
    }
    catch (ArgumentException) { rejectedUrlCredentials = true; }
    Check(rejectedUrlCredentials, "WebDAV rejects credentials embedded in URL user-info");
}

Console.WriteLine("All ChiyuriPlayer PC service checks passed.");

sealed class StaticWebDavHandler : HttpMessageHandler
{
    private readonly string _xml;
    public string? LastDepth { get; private set; }
    public string? LastAuthorization { get; private set; }

    public StaticWebDavHandler(string xml) => _xml = xml;

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastDepth = request.Headers.TryGetValues("Depth", out var depth) ? depth.SingleOrDefault() : null;
        LastAuthorization = request.Headers.Authorization?.ToString();
        return Task.FromResult(new HttpResponseMessage((HttpStatusCode)207)
        {
            Content = new StringContent(_xml, Encoding.UTF8, "application/xml")
        });
    }
}
