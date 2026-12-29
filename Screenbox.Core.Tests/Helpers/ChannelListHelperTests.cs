using System;
using System.Threading.Tasks;
using Screenbox.Core.Helpers;

namespace Screenbox.Core.Tests.Helpers;

public class ChannelListHelperTests
{
    [Test]
    [Arguments("http://example.com/list.m3u", true)]
    [Arguments("https://example.com/live.M3U8?token=1", true)]
    [Arguments("http://example.com:8080/get.php?username=u&password=p&type=m3u_plus", true)]
    [Arguments("http://example.com/video.mp4", false)]
    [Arguments("rtsp://example.com/list.m3u", false)]
    public async Task IsRemotePlaylist_MatchesWebChannelLists(string address, bool expected)
    {
        await Assert.That(ChannelListHelper.IsRemotePlaylist(new Uri(address))).IsEqualTo(expected);
    }

    [Test]
    [Arguments("udp://@239.0.0.1:1234", true)]
    [Arguments("rtmp://example.com/live/1", true)]
    [Arguments(@"C:\Videos\a.mp4", false)]
    [Arguments("file:///C:/Videos/a.mp4", false)]
    public async Task IsNetworkLocation_OnlyAcceptsStreamSchemes(string location, bool expected)
    {
        await Assert.That(ChannelListHelper.IsNetworkLocation(location)).IsEqualTo(expected);
    }

    [Test]
    public async Task GetListName_ProviderLink_DoesNotExposeCredentials()
    {
        string name = ChannelListHelper.GetListName("http://tv.example.com/get.php?username=user&password=secret&type=m3u");

        await Assert.That(name).IsEqualTo("tv.example.com");
    }

    [Test]
    public async Task GetListName_FileAndLink_UseTheFileName()
    {
        await Assert.That(ChannelListHelper.GetListName(@"C:\Lists\Sports.m3u")).IsEqualTo("Sports");
        await Assert.That(ChannelListHelper.GetListName("http://example.com/My%20List.m3u")).IsEqualTo("My List");
    }

    [Test]
    public async Task GetListId_SameSource_GivesSameId()
    {
        Guid first = ChannelListHelper.GetListId(@"C:\Lists\Sports.m3u");

        await Assert.That(ChannelListHelper.GetListId(@"c:\lists\SPORTS.m3u")).IsEqualTo(first);
        await Assert.That(ChannelListHelper.GetListId(@"C:\Lists\News.m3u")).IsNotEqualTo(first);
    }
}
