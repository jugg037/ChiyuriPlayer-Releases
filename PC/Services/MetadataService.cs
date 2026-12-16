using System.IO;

namespace ChiyuriPlayer.PC.Services;

public sealed record MediaMetadata(string Title, string Artist, string Album, uint Year, uint Track, string[] Genres);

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
            tag.Genres ?? Array.Empty<string>());
    }

    public void Save(string path, MediaMetadata metadata)
    {
        using var file = TagLib.File.Create(path);
        file.Tag.Title = metadata.Title?.Trim() ?? string.Empty;
        file.Tag.Performers = string.IsNullOrWhiteSpace(metadata.Artist)
            ? Array.Empty<string>()
            : metadata.Artist.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        file.Tag.Album = metadata.Album?.Trim() ?? string.Empty;
        file.Tag.Year = metadata.Year;
        file.Tag.Track = metadata.Track;
        file.Tag.Genres = metadata.Genres ?? Array.Empty<string>();
        file.Save();
    }
}
