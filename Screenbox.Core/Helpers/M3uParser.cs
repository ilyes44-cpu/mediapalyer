using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Screenbox.Core.Helpers;

/// <summary>
/// One playable line of an M3U playlist with the data from its <c>#EXTINF</c> tag.
/// </summary>
/// <param name="Target">An absolute URI string or a local file path.</param>
/// <param name="Title">The entry name written in the playlist, if any.</param>
/// <param name="Duration">The entry duration, if the playlist states a positive one.</param>
public sealed record M3uEntry(string Target, string? Title, TimeSpan? Duration);

/// <summary>
/// Parses M3U and M3U8 playlist text. This type performs no file or network access of its own.
/// </summary>
public static class M3uParser
{
    private const string ExtInfPrefix = "#EXTINF:";

    /// <summary>
    /// Gets a value indicating whether the text is an HLS stream manifest, which must be
    /// played directly instead of being expanded into its segments.
    /// </summary>
    public static bool IsHlsManifest(string content) =>
        content.Contains("#EXT-X-TARGETDURATION", StringComparison.OrdinalIgnoreCase) ||
        content.Contains("#EXT-X-STREAM-INF", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Returns the playable entries of a playlist. Relative lines are resolved against
    /// <paramref name="baseUri"/> and skipped when there is none. HLS manifests yield no entries.
    /// </summary>
    public static IReadOnlyList<M3uEntry> Parse(string content, Uri? baseUri, CancellationToken cancellationToken = default)
    {
        var result = new List<M3uEntry>();
        if (IsHlsManifest(content))
        {
            return result;
        }

        string? title = null;
        TimeSpan? duration = null;

        foreach (string rawLine in content.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            cancellationToken.ThrowIfCancellationRequested();

            string line = rawLine.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (line.StartsWith(ExtInfPrefix, StringComparison.OrdinalIgnoreCase))
            {
                (title, duration) = ParseExtInf(line);
                continue;
            }

            if (line[0] == '#')
            {
                continue;
            }

            if (ResolveTarget(line, baseUri) is { } target)
            {
                result.Add(new M3uEntry(target, title, duration));
            }

            title = null;
            duration = null;
        }

        return result;
    }

    /// <summary>
    /// Reads a downloaded stream as playlist text. Returns <c>null</c> as soon as the first bytes show
    /// that it is not an M3U playlist (for example a live video stream), or when it exceeds
    /// <paramref name="maxBytes"/>.
    /// </summary>
    public static async Task<string?> ReadPlaylistTextAsync(Stream stream, int maxBytes, CancellationToken cancellationToken = default)
    {
        // Enough for a byte order mark, a few blank lines and the longest marker.
        const int sniffLength = 64;

        using var buffer = new MemoryStream();
        byte[] chunk = new byte[16 * 1024];
        bool isVerified = false;
        while (true)
        {
            int read = await stream.ReadAsync(chunk, cancellationToken);
            buffer.Write(chunk, 0, read);
            if (buffer.Length > maxBytes)
            {
                return null;
            }

            if (!isVerified && (buffer.Length >= sniffLength || read == 0))
            {
                if (!StartsLikePlaylist(buffer.GetBuffer().AsSpan(0, (int)Math.Min(buffer.Length, sniffLength))))
                {
                    return null;
                }

                isVerified = true;
            }

            if (read == 0)
            {
                break;
            }
        }

        buffer.Position = 0;
        using var reader = new StreamReader(buffer, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return await reader.ReadToEndAsync(cancellationToken);
    }

    private static bool StartsLikePlaylist(ReadOnlySpan<byte> head)
    {
        string text = Encoding.UTF8.GetString(head).TrimStart('\uFEFF').TrimStart();
        return text.StartsWith("#EXTM3U", StringComparison.OrdinalIgnoreCase) ||
               text.StartsWith(ExtInfPrefix, StringComparison.OrdinalIgnoreCase);
    }

    private static string? ResolveTarget(string line, Uri? baseUri)
    {
        if (Uri.TryCreate(line, UriKind.Absolute, out Uri? uri))
        {
            return uri.IsFile ? uri.LocalPath : line;
        }

        if (baseUri is null || !Uri.TryCreate(baseUri, line, out Uri? resolved))
        {
            return null;
        }

        return resolved.IsFile ? resolved.LocalPath : resolved.AbsoluteUri;
    }

    private static (string? Title, TimeSpan? Duration) ParseExtInf(string line)
    {
        string body = line.Substring(ExtInfPrefix.Length);
        int commaIndex = FindTitleSeparator(body);
        if (commaIndex < 0)
        {
            return (null, null);
        }

        string title = body.Substring(commaIndex + 1).Trim();
        string durationPart = body.Substring(0, commaIndex).Trim();

        int spaceIndex = durationPart.IndexOf(' ');
        string durationText = spaceIndex >= 0 ? durationPart.Substring(0, spaceIndex) : durationPart;

        TimeSpan? duration = null;
        if (double.TryParse(durationText, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds)
            && seconds > 0)
        {
            duration = TimeSpan.FromSeconds(seconds);
        }

        return (title.Length == 0 ? null : title, duration);
    }

    /// <summary>
    /// Finds the comma before the title. IPTV lists put quoted attributes before it, and those
    /// values can contain commas themselves (for example <c>group-title="News, Sport"</c>).
    /// </summary>
    private static int FindTitleSeparator(string body)
    {
        bool inQuotes = false;
        for (int i = 0; i < body.Length; i++)
        {
            if (body[i] == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (body[i] == ',' && !inQuotes)
            {
                return i;
            }
        }

        // Unbalanced quotes: fall back to the first comma.
        return body.IndexOf(',');
    }
}
