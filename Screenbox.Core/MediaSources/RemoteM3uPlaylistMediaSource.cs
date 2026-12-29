using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Screenbox.Core.Enums;
using Screenbox.Core.Helpers;

namespace Screenbox.Core.MediaSources;

/// <summary>
/// A channel list behind a web link. Expanding it downloads the list; anything that turns out not to
/// be a channel list expands to nothing, so the player opens the link directly.
/// </summary>
public sealed class RemoteM3uPlaylistMediaSource : IUriMediaSource, IExpandableMediaSource
{
    private const int MaxPlaylistBytes = 128 * 1024 * 1024;
    private static readonly TimeSpan ResponseTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromMinutes(3);
    private static readonly HttpClient Client = CreateClient();

    public RemoteM3uPlaylistMediaSource(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        Uri = uri;
    }

    public Uri Uri { get; }

    public string Location => Uri.OriginalString;

    public string Name => ChannelListHelper.GetListName(Location);

    public MediaPlaybackType MediaType => MediaPlaybackType.Playlist;

    public async Task<IReadOnlyList<ExpandedMediaItem>> ExpandAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(ResponseTimeout);
            using HttpResponseMessage response =
                await Client.GetAsync(Uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            response.EnsureSuccessStatusCode();

            timeout.CancelAfter(DownloadTimeout);
            using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            string? content = await M3uParser.ReadPlaylistTextAsync(stream, MaxPlaylistBytes, timeout.Token);
            if (content is null)
            {
                return Array.Empty<ExpandedMediaItem>();
            }

            var result = new List<ExpandedMediaItem>();
            Uri baseUri = response.RequestMessage?.RequestUri ?? Uri;
            foreach (M3uEntry entry in M3uParser.Parse(content, baseUri, timeout.Token))
            {
                // A downloaded list must not make the app open files on this computer.
                if (ChannelListHelper.IsNetworkLocation(entry.Target) &&
                    Uri.TryCreate(entry.Target, UriKind.Absolute, out Uri? target))
                {
                    result.Add(new ExpandedMediaItem(new UriMediaSource(target), entry.Title, entry.Duration));
                }
            }

            return result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return Array.Empty<ExpandedMediaItem>();
        }
    }

    public override string ToString() => Location;

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };

        // Many IPTV providers only answer to media player user agents.
        client.DefaultRequestHeaders.UserAgent.ParseAdd("VLC/3.0 LibVLC/3.0");
        return client;
    }
}
