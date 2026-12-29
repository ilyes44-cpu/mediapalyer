using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Screenbox.Core.Contexts;
using Screenbox.Core.Enums;
using Screenbox.Core.Factories;
using Screenbox.Core.Helpers;
using Screenbox.Core.Models;
using Screenbox.Core.Services;
using Screenbox.Core.ViewModels;
using Windows.System;

namespace Screenbox.Core.Coordinators;

/// <inheritdoc cref="IChannelListCoordinator"/>
public sealed class ChannelListCoordinator : IChannelListCoordinator
{
    private readonly IPlaylistService _playlistService;
    private readonly IPlaylistThumbnailService _thumbnailService;
    private readonly MediaViewModelFactory _mediaFactory;
    private readonly PlaylistsContext _playlistsContext;
    private readonly ILogger<PlaylistViewModel> _playlistLogger;
    private readonly ILogger<ChannelListCoordinator> _logger;
    private readonly DispatcherQueue _dispatcherQueue;

    public ChannelListCoordinator(
        IPlaylistService playlistService,
        IPlaylistThumbnailService thumbnailService,
        MediaViewModelFactory mediaFactory,
        PlaylistsContext playlistsContext,
        ILogger<PlaylistViewModel> playlistLogger,
        ILogger<ChannelListCoordinator> logger)
    {
        _playlistService = playlistService;
        _thumbnailService = thumbnailService;
        _mediaFactory = mediaFactory;
        _playlistsContext = playlistsContext;
        _playlistLogger = playlistLogger;
        _logger = logger;
        _dispatcherQueue = DispatcherQueue.GetForCurrentThread();
    }

    /// <summary>
    /// Builds the playlist to save for a queue opened from an M3U file or link whose entries are all
    /// network streams. Returns <c>null</c> for every other queue.
    /// </summary>
    public static PlaylistRecordDto? CreateRecord(QueueSession session)
    {
        if (session.IsEmpty || session.ShuffleMode)
        {
            return null;
        }

        QueueOrigin? origin = session.Items[0].Origin;
        if (origin is not { Kind: RecentItemKind.MediaCollection } ||
            !ChannelListHelper.IsChannelListSource(origin.SourceId))
        {
            return null;
        }

        if (session.Items.Any(item => item.Origin != origin || !ChannelListHelper.IsNetworkLocation(item.Media.Location)))
        {
            return null;
        }

        return new PlaylistRecordDto
        {
            Id = ChannelListHelper.GetListId(origin.SourceId).ToString(),
            DisplayName = origin.Title,
            LastUpdated = DateTimeOffset.Now,
            Items = session.Items.Select(item => RawMediaRecordDto.FromMediaViewModel(item.Media)).ToList()
        };
    }

    public async Task SaveAsync(QueueSession session)
    {
        try
        {
            if (CreateRecord(session) is not { } record)
            {
                return;
            }

            // A list can hold thousands of channels, so write it away from the UI thread.
            await Task.Run(async () =>
            {
                // Keep the name if the user renamed the saved list.
                if (await _playlistService.LoadPlaylistAsync(record.Id) is { } existing)
                {
                    record.DisplayName = existing.DisplayName;
                }

                await _playlistService.SavePlaylistAsync(record);
            });

            _dispatcherQueue.TryExecuteOrEnqueue(() => Show(record));
        }
        catch (Exception ex)
        {
            // The message may not contain the list address, which can hold a password.
            _logger.LogError(ex, "Failed to save a channel list.");
        }
    }

    private void Show(PlaylistRecordDto record)
    {
        try
        {
            if (_playlistsContext.Playlists.FirstOrDefault(p => p.Id == record.Id) is { } existing)
            {
                existing.Load(record);
                return;
            }

            var playlist = new PlaylistViewModel(_playlistService, _thumbnailService, _mediaFactory, _playlistLogger);
            playlist.Load(record);
            _playlistsContext.Playlists.Insert(0, playlist);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to show a saved channel list.");
        }
    }
}
