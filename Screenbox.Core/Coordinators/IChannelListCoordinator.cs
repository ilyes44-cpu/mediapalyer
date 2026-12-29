using System.Threading.Tasks;
using Screenbox.Core.Models;

namespace Screenbox.Core.Coordinators;

/// <summary>
/// Keeps IPTV channel lists that the user opens as saved playlists.
/// </summary>
public interface IChannelListCoordinator
{
    /// <summary>
    /// Saves or updates the playlist for <paramref name="session"/> when it was opened from a channel list.
    /// Other sessions are ignored. Failures are logged and never thrown.
    /// </summary>
    Task SaveAsync(QueueSession session);
}
