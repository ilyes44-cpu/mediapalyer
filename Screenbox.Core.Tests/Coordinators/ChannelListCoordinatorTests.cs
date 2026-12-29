using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Screenbox.Core.Coordinators;
using Screenbox.Core.MediaSources;
using Screenbox.Core.Models;
using Screenbox.Core.ViewModels;

namespace Screenbox.Core.Tests.Coordinators;

public class ChannelListCoordinatorTests
{
    private static QueueSession CreateSession(string source, params string[] items)
    {
        List<MediaViewModel> media = items.Select(i => new MediaViewModel(new UriMediaSource(new Uri(i)))).ToList();
        return new QueueSession(0, media, origin: QueueOrigin.ForMediaCollection("List", source));
    }

    [Test]
    public async Task CreateRecord_NetworkChannelList_ReturnsPlaylist()
    {
        var session = CreateSession(@"C:\Lists\tv.m3u", "http://example.com/1.ts", "udp://@239.0.0.1:1234");

        PlaylistRecordDto? record = ChannelListCoordinator.CreateRecord(session);

        await Assert.That(record).IsNotNull();
        await Assert.That(record!.DisplayName).IsEqualTo("List");
        await Assert.That(record.Items.Count).IsEqualTo(2);
    }

    [Test]
    public async Task CreateRecord_ListWithLocalFiles_ReturnsNull()
    {
        var session = CreateSession(@"C:\Lists\mixed.m3u", "http://example.com/1.ts", "file:///C:/Videos/a.mp4");

        await Assert.That(ChannelListCoordinator.CreateRecord(session)).IsNull();
    }

    [Test]
    public async Task CreateRecord_FolderQueue_ReturnsNull()
    {
        var session = CreateSession(@"C:\Videos", "http://example.com/1.ts");

        await Assert.That(ChannelListCoordinator.CreateRecord(session)).IsNull();
    }
}
