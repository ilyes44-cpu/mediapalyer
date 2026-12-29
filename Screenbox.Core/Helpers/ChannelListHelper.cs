using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Screenbox.Core.Helpers;

/// <summary>
/// Rules that decide which locations are IPTV channel lists and how a saved list is identified.
/// </summary>
public static class ChannelListHelper
{
    private static readonly string[] NetworkSchemes =
        ["http", "https", "rtsp", "rtsps", "rtmp", "rtmps", "rtp", "udp", "mms", "mmsh", "srt"];

    /// <summary>Gets a value indicating whether the location is a network stream address.</summary>
    public static bool IsNetworkLocation(string location) =>
        Uri.TryCreate(location, UriKind.Absolute, out Uri? uri) && NetworkSchemes.Contains(uri.Scheme);

    /// <summary>
    /// Gets a value indicating whether a web address may be a channel list, so it must be downloaded
    /// and inspected before playing.
    /// </summary>
    public static bool IsRemotePlaylist(Uri uri)
    {
        if (!IsWebAddress(uri))
        {
            return false;
        }

        string path = uri.AbsolutePath;
        return path.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase) ||
               path.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase) ||
               IsProviderLink(uri);
    }

    /// <summary>
    /// Gets a value indicating whether a queue created from this location can be saved as a channel list.
    /// </summary>
    public static bool IsChannelListSource(string location)
    {
        if (string.IsNullOrEmpty(location))
        {
            return false;
        }

        if (Uri.TryCreate(location, UriKind.Absolute, out Uri? uri) && !uri.IsFile)
        {
            return IsRemotePlaylist(uri);
        }

        return location.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase) ||
               location.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Gets the display name of a list. It never includes the query string, which for IPTV
    /// provider links holds the user name and password.
    /// </summary>
    public static string GetListName(string location)
    {
        if (Uri.TryCreate(location, UriKind.Absolute, out Uri? uri) && IsWebAddress(uri))
        {
            string fileName = Uri.UnescapeDataString(uri.Segments.LastOrDefault()?.Trim('/') ?? string.Empty);
            string name = Path.GetFileNameWithoutExtension(fileName);
            return IsProviderLink(uri) || string.IsNullOrWhiteSpace(name) ? uri.Host : name;
        }

        string localName = Path.GetFileNameWithoutExtension(location);
        return string.IsNullOrWhiteSpace(localName) ? location : localName;
    }

    /// <summary>
    /// Gets the identifier of a saved list. The same file or link always produces the same identifier,
    /// so opening it again updates the saved list instead of adding a copy.
    /// </summary>
    public static Guid GetListId(string location)
    {
        string key = IsNetworkLocation(location) ? location : location.ToUpperInvariant();
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes("channel-list:" + key));
        return new Guid(hash.AsSpan(0, 16));
    }

    private static bool IsWebAddress(Uri uri) =>
        uri.IsAbsoluteUri && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    // Xtream-style links such as /get.php?username=..&password=..&type=m3u_plus
    private static bool IsProviderLink(Uri uri) =>
        uri.AbsolutePath.EndsWith("/get.php", StringComparison.OrdinalIgnoreCase) ||
        uri.Query.TrimStart('?').Split('&').Any(p => p.StartsWith("type=m3u", StringComparison.OrdinalIgnoreCase));
}
