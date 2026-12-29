using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Screenbox.Core.Helpers;
using Screenbox.Core.Services;
using Windows.Storage;

namespace Screenbox.Core.MediaSources;

public class M3uPlaylistMediaSource : FileMediaSource, IExpandableMediaSource
{
    private readonly IMediaSourceFactory _sourceFactory;
    private readonly IFilesService _filesService;

    public M3uPlaylistMediaSource(StorageFile file, IMediaSourceFactory sourceFactory, IFilesService filesService)
        : base(file)
    {
        _sourceFactory = sourceFactory;
        _filesService = filesService;
    }

    public M3uPlaylistMediaSource(string path, IMediaSourceFactory sourceFactory, IFilesService filesService)
        : base(path)
    {
        _sourceFactory = sourceFactory;
        _filesService = filesService;
    }

    public async Task<IReadOnlyList<ExpandedMediaItem>> ExpandAsync(CancellationToken cancellationToken = default)
    {
        string content;
        try
        {
            StorageFile? storageFile = TryGetStorageFile(out StorageFile? cachedFile)
                ? cachedFile
                : await _filesService.ResolveFileAsync(this);
            var isM3u8 = (!string.IsNullOrEmpty(Path) && Path.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase)) ||
                         (storageFile != null && storageFile.FileType.Equals(".m3u8", StringComparison.OrdinalIgnoreCase));
            var encoding = isM3u8 ? System.Text.Encoding.UTF8 : System.Text.Encoding.Default;

            if (storageFile != null)
            {
                using var stream = await storageFile.OpenStreamForReadAsync();
                using var reader = new StreamReader(stream, encoding, detectEncodingFromByteOrderMarks: true);
                content = await reader.ReadToEndAsync(cancellationToken);
            }
            else if (!string.IsNullOrEmpty(Path) && File.Exists(Path))
            {
                using var stream = File.OpenRead(Path);
                using var reader = new StreamReader(stream, encoding, detectEncodingFromByteOrderMarks: true);
                content = await reader.ReadToEndAsync(cancellationToken);
            }
            else
            {
                return Array.Empty<ExpandedMediaItem>();
            }
        }
        catch (Exception)
        {
            return Array.Empty<ExpandedMediaItem>();
        }

        Uri? baseUri = null;
        try
        {
            if (!string.IsNullOrEmpty(Path) && System.IO.Path.GetDirectoryName(Path) is { } directoryName)
            {
                baseUri = new Uri(directoryName.EndsWith(System.IO.Path.DirectorySeparatorChar)
                    ? directoryName
                    : directoryName + System.IO.Path.DirectorySeparatorChar, UriKind.Absolute);
            }
        }
        catch (Exception)
        {
            // pass
        }

        var result = new List<ExpandedMediaItem>();

        // HLS manifests yield no entries, so the file plays directly.
        foreach (M3uEntry entry in M3uParser.Parse(content, baseUri, cancellationToken))
        {
            try
            {
                var source = _sourceFactory.Create(entry.Target);
                result.Add(new ExpandedMediaItem(source, entry.Title, entry.Duration));
            }
            catch (Exception)
            {
                continue;
            }
        }

        return result;
    }
}
