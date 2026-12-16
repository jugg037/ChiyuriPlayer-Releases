using System.IO;
using System.Net.Http;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace ChiyuriPlayer.PC.Services;

public sealed record WebDavEntry(string Name, Uri Uri, bool IsCollection, long? Size)
{
    public string KindLabel => IsCollection ? "Папка" : "Файл";
    public string SizeLabel => IsCollection ? string.Empty :
        Size is long size ? $"{size / 1024d / 1024d:0.0} MB" : string.Empty;
}

public sealed class WebDavService : IDisposable
{
    private static readonly XNamespace Dav = "DAV:";
    private static readonly HashSet<string> MediaExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".flac", ".wav", ".m4a", ".aac", ".ogg", ".opus", ".wma", ".aiff",
        ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".webm", ".m4v", ".mpeg", ".mpg"
    };

    private readonly HttpClient _client;
    private readonly bool _ownsClient;

    public WebDavService(HttpClient? client = null)
    {
        _ownsClient = client is null;
        _client = client ?? new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
    }

    public async Task<IReadOnlyList<WebDavEntry>> ListAsync(
        Uri folder,
        string? username = null,
        string? password = null,
        CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(folder);
        if (folder.Scheme is not ("http" or "https"))
            throw new NotSupportedException("WebDAV работает через HTTP или HTTPS.");
        if (!string.IsNullOrEmpty(folder.UserInfo))
            throw new ArgumentException("Укажите URL без логина и пароля.", nameof(folder));
        if (!string.IsNullOrEmpty(password) && string.IsNullOrEmpty(username))
            throw new ArgumentException("Для пароля требуется указать имя пользователя.", nameof(username));
        if ((!string.IsNullOrEmpty(username) || !string.IsNullOrEmpty(password)) &&
            !folder.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Для передачи учётных данных требуется HTTPS.");

        var builder = new UriBuilder(folder);
        if (!builder.Path.EndsWith('/')) builder.Path += "/";
        folder = builder.Uri;

        using var request = new HttpRequestMessage(new HttpMethod("PROPFIND"), folder);
        request.Headers.TryAddWithoutValidation("Depth", "1");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/xml"));
        if (!string.IsNullOrEmpty(username))
        {
            var bytes = Encoding.UTF8.GetBytes(username + ":" + (password ?? string.Empty));
            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Basic", Convert.ToBase64String(bytes));
        }

        request.Content = new StringContent(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
            "<d:propfind xmlns:d=\"DAV:\"><d:allprop/></d:propfind>",
            Encoding.UTF8, "application/xml");

        using var response = await _client.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, token);

        if (response.StatusCode == HttpStatusCode.Unauthorized ||
            response.StatusCode == HttpStatusCode.Forbidden)
            throw new UnauthorizedAccessException("Сервер отклонил доступ. Проверьте права и учётные данные.");

        if (response.StatusCode != (HttpStatusCode)207 && !response.IsSuccessStatusCode)
            throw new HttpRequestException(
                $"WebDAV вернул HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).");

        await using var stream = await response.Content.ReadAsStreamAsync(token);
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            Async = true,
            MaxCharactersInDocument = 2_000_000
        };
        using var reader = XmlReader.Create(stream, settings);
        var document = await XDocument.LoadAsync(reader, LoadOptions.None, token);

        var results = new List<WebDavEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var responseNode in document.Descendants(Dav + "response"))
        {
            token.ThrowIfCancellationRequested();
            var href = responseNode.Element(Dav + "href")?.Value?.Trim();
            if (string.IsNullOrWhiteSpace(href)) continue;
            if (!Uri.TryCreate(folder, href, out var itemUri)) continue;
            if (!string.IsNullOrEmpty(itemUri.UserInfo) ||
                !string.Equals(itemUri.Scheme, folder.Scheme, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(itemUri.Host, folder.Host, StringComparison.OrdinalIgnoreCase) ||
                itemUri.Port != folder.Port)
                continue;

            itemUri = new UriBuilder(itemUri) { Fragment = string.Empty }.Uri;
            if (SameResource(itemUri, folder) || !seen.Add(itemUri.AbsoluteUri)) continue;

            var properties = responseNode.Elements(Dav + "propstat")
                .Where(x => IsSuccessfulPropstat(x.Element(Dav + "status")?.Value))
                .Select(x => x.Element(Dav + "prop"))
                .FirstOrDefault(x => x is not null);
            if (properties is null) continue;

            var isCollection = properties.Element(Dav + "resourcetype")?
                .Element(Dav + "collection") is not null;
            var name = GetDisplayName(properties.Element(Dav + "displayname")?.Value, itemUri);
            if (string.IsNullOrWhiteSpace(name)) continue;

            long? size = null;
            if (long.TryParse(properties.Element(Dav + "getcontentlength")?.Value, out var parsedSize))
                size = Math.Max(0, parsedSize);

            if (!isCollection && !MediaExtensions.Contains(Path.GetExtension(itemUri.AbsolutePath)))
                continue;

            results.Add(new WebDavEntry(name, itemUri, isCollection, size));
        }

        return results
            .OrderByDescending(x => x.IsCollection)
            .ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }

    private static bool IsSuccessfulPropstat(string? status)
    {
        if (string.IsNullOrWhiteSpace(status)) return true;
        return status.Contains(" 200 ", StringComparison.Ordinal) ||
               status.EndsWith(" 200 OK", StringComparison.OrdinalIgnoreCase);
    }

    private static bool SameResource(Uri first, Uri second)
    {
        var firstPath = first.AbsolutePath.TrimEnd('/');
        var secondPath = second.AbsolutePath.TrimEnd('/');
        return string.Equals(firstPath, secondPath, StringComparison.OrdinalIgnoreCase);
    }

    private static string GetDisplayName(string? displayName, Uri uri)
    {
        if (!string.IsNullOrWhiteSpace(displayName)) return displayName.Trim();
        var path = Uri.UnescapeDataString(uri.AbsolutePath.TrimEnd('/'));
        var slash = path.LastIndexOf('/');
        return slash >= 0 ? path[(slash + 1)..] : uri.Host;
    }

    public void Dispose()
    {
        if (_ownsClient) _client.Dispose();
    }
}
