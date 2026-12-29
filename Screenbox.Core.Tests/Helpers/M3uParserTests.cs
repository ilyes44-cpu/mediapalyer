using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Screenbox.Core.Helpers;

namespace Screenbox.Core.Tests.Helpers;

public class M3uParserTests
{
    [Test]
    public async Task Parse_AttributeWithComma_KeepsTheWholeChannelName()
    {
        const string content = "#EXTM3U\r\n#EXTINF:-1 group-title=\"News, Sport\",Channel One\r\nhttp://example.com/1.ts\r\n";

        var entries = M3uParser.Parse(content, null);

        await Assert.That(entries.Count).IsEqualTo(1);
        await Assert.That(entries[0].Title).IsEqualTo("Channel One");
        await Assert.That(entries[0].Target).IsEqualTo("http://example.com/1.ts");
        await Assert.That(entries[0].Duration).IsNull();
    }

    [Test]
    public async Task Parse_RelativeLine_ResolvesAgainstBaseUri()
    {
        var entries = M3uParser.Parse("#EXTINF:12,Clip\nvideos/a.mp4", new Uri("http://example.com/lists/main.m3u"));

        await Assert.That(entries[0].Target).IsEqualTo("http://example.com/lists/videos/a.mp4");
        await Assert.That(entries[0].Duration).IsEqualTo(TimeSpan.FromSeconds(12));
    }

    [Test]
    public async Task Parse_HlsManifest_ReturnsNoEntries()
    {
        var entries = M3uParser.Parse("#EXTM3U\n#EXT-X-TARGETDURATION:6\n#EXTINF:6,\nseg0.ts", new Uri("http://example.com/a.m3u8"));

        await Assert.That(entries).IsEmpty();
    }

    [Test]
    [Arguments("#EXTM3U\n#EXTINF:-1,A\nhttp://example.com/a", true)]
    [Arguments("\uFEFF\r\n#EXTM3U\n", true)]
    [Arguments("<html><body>Not found</body></html>", false)]
    public async Task ReadPlaylistTextAsync_AcceptsOnlyPlaylists(string content, bool isPlaylist)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(content));

        string? text = await M3uParser.ReadPlaylistTextAsync(stream, 1024);

        await Assert.That(text is not null).IsEqualTo(isPlaylist);
    }

    [Test]
    public async Task ReadPlaylistTextAsync_TooLarge_ReturnsNull()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("#EXTM3U\n" + new string('a', 100)));

        string? text = await M3uParser.ReadPlaylistTextAsync(stream, 50);

        await Assert.That(text).IsNull();
    }
}
