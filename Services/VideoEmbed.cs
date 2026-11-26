using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;

namespace CourseConnect.Services;

public static class VideoEmbed
{
    private static readonly Regex SafeId = new("^[A-Za-z0-9_-]{6,20}$", RegexOptions.Compiled);
    private static readonly Regex Digits = new("^[0-9]{4,15}$", RegexOptions.Compiled);

    /// <summary>True only for absolute http/https URLs (blocks javascript:, data:, file: etc.).</summary>
    public static bool IsSafeHttpUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    /// <summary>Returns an iframe-safe embed URL for YouTube / Vimeo links, otherwise null.</summary>
    public static string ToEmbedUrl(string url)
    {
        if (!IsSafeHttpUrl(url)) return null;
        var uri = new Uri(url);
        var host = uri.Host.ToLowerInvariant();

        if (host == "youtu.be")
        {
            var id = uri.AbsolutePath.Trim('/');
            return SafeId.IsMatch(id) ? $"https://www.youtube-nocookie.com/embed/{id}" : null;
        }

        if (host == "youtube.com" || host == "www.youtube.com" || host == "m.youtube.com")
        {
            var query = QueryHelpers.ParseQuery(uri.Query);
            if (query.TryGetValue("v", out var v) && SafeId.IsMatch(v.ToString()))
                return $"https://www.youtube-nocookie.com/embed/{v}";
            var parts = uri.AbsolutePath.Trim('/').Split('/');
            if (parts.Length == 2 && (parts[0] == "embed" || parts[0] == "shorts") && SafeId.IsMatch(parts[1]))
                return $"https://www.youtube-nocookie.com/embed/{parts[1]}";
            return null;
        }

        if (host == "vimeo.com" || host == "www.vimeo.com")
        {
            var id = uri.AbsolutePath.Trim('/');
            return Digits.IsMatch(id) ? $"https://player.vimeo.com/video/{id}" : null;
        }

        return null;
    }
}
