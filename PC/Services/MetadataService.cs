using System.IO;
using System.Text;
using TagLib.Id3v2;

namespace ChiyuriPlayer.PC.Services;

public sealed record MediaMetadata(
    string Title, string Artist, string Album, uint Year, uint Track, string[] Genres, string Lyrics);

public sealed class MetadataService
{
    public MediaMetadata Read(string path)
    {
        using var file = TagLib.File.Create(path);
        var tag = file.Tag;
        return new MediaMetadata(
            string.IsNullOrWhiteSpace(tag.Title) ? Path.GetFileNameWithoutExtension(path) : tag.Title,
            string.Join("; ", tag.Performers ?? Array.Empty<string>()),
            tag.Album ?? string.Empty,
            tag.Year,
            tag.Track,
            tag.Genres ?? Array.Empty<string>(),
            ReadLyrics(file, path));
    }

    public void Save(string path, MediaMetadata metadata)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path)) throw new FileNotFoundException("Медиафайл не найден.", path);

        var backupDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ChiyuriPlayer", "Backups");
        Directory.CreateDirectory(backupDirectory);
        var backup = Path.Combine(backupDirectory,
            DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmssfff") + "-" +
            Guid.NewGuid().ToString("N") + "-" + Path.GetFileName(path));
        File.Copy(path, backup, false);

        var sidecar = Path.ChangeExtension(path, ".lrc");
        var temporarySidecar = sidecar + ".tmp";
        try
        {
            var lyricsEmbedded = false;
            using (var file = TagLib.File.Create(path))
            {
                var tag = file.Tag;
                tag.Title = metadata.Title?.Trim() ?? string.Empty;
                tag.Performers = string.IsNullOrWhiteSpace(metadata.Artist)
                    ? Array.Empty<string>()
                    : metadata.Artist.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                tag.Album = metadata.Album?.Trim() ?? string.Empty;
                tag.Year = metadata.Year;
                tag.Track = metadata.Track;
                tag.Genres = metadata.Genres ?? Array.Empty<string>();

                var extension = Path.GetExtension(path).ToLowerInvariant();
                var lyrics = metadata.Lyrics ?? string.Empty;
                if (new[] { ".flac", ".ogg", ".oga", ".opus" }.Contains(extension))
                {
                    var xiph = file.GetTag(TagLib.TagTypes.Xiph, true) as TagLib.Ogg.XiphComment;
                    if (xiph is not null)
                    {
                        if (string.IsNullOrWhiteSpace(lyrics)) xiph.RemoveField("LYRICS");
                        else xiph.SetField("LYRICS", lyrics);
                        lyricsEmbedded = true;
                    }
                }
                else if (new[] { ".mp3", ".aiff", ".wav" }.Contains(extension))
                {
                    var id3 = file.GetTag(TagLib.TagTypes.Id3v2, true) as TagLib.Id3v2.Tag;
                    if (id3 is not null)
                    {
                        var frame = UnsynchronisedLyricsFrame.Get(id3, string.Empty, "eng", true);
                        frame.Text = lyrics;
                        lyricsEmbedded = true;
                    }
                }

                file.Save();
            }

            if (!lyricsEmbedded)
            {
                if (string.IsNullOrWhiteSpace(metadata.Lyrics))
                {
                    if (File.Exists(sidecar)) File.Delete(sidecar);
                }
                else
                {
                    File.WriteAllText(temporarySidecar, metadata.Lyrics, new UTF8Encoding(false));
                    File.Move(temporarySidecar, sidecar, true);
                }
            }
        }
        catch
        {
            try
            {
                if (File.Exists(temporarySidecar)) File.Delete(temporarySidecar);
                File.Copy(backup, path, true);
            }
            catch (Exception restoreException)
            {
                throw new IOException("Сохранение метаданных не удалось, и автоматическое восстановление не завершилось. Резервная копия: " + backup, restoreException);
            }
            throw;
        }
    }

    private static string ReadLyrics(TagLib.File file, string path)
    {
        try
        {
            var extension = Path.GetExtension(path).ToLowerInvariant();
            if (new[] { ".flac", ".ogg", ".oga", ".opus" }.Contains(extension) &&
                file.GetTag(TagLib.TagTypes.Xiph, false) is TagLib.Ogg.XiphComment xiph)
            {
                var lyrics = xiph.GetField("LYRICS").FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(lyrics)) return lyrics;
                lyrics = xiph.GetField("UNSYNCEDLYRICS").FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(lyrics)) return lyrics;
            }
            if (new[] { ".mp3", ".aiff", ".wav" }.Contains(extension) &&
                file.GetTag(TagLib.TagTypes.Id3v2, false) is TagLib.Id3v2.Tag id3)
            {
                var frame = UnsynchronisedLyricsFrame.Get(id3, string.Empty, "eng", false)
                    ?? UnsynchronisedLyricsFrame.GetPreferred(id3, string.Empty, "eng");
                if (!string.IsNullOrWhiteSpace(frame?.Text)) return frame.Text;
            }
        }
        catch { }

        var sidecar = Path.ChangeExtension(path, ".lrc");
        return File.Exists(sidecar) ? File.ReadAllText(sidecar) : string.Empty;
    }
}
