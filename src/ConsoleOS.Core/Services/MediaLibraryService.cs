using ConsoleOS.Core.Models;

namespace ConsoleOS.Core.Services;

public sealed class MediaLibraryService
{
    public static readonly HashSet<string> PhotoExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".png", ".jpg", ".jpeg", ".bmp", ".webp", ".gif" };
    public static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".mp4", ".mkv", ".wmv", ".avi", ".mov", ".m4v" };
    public static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".mp3", ".wav", ".flac", ".aac", ".m4a", ".ogg", ".wma" };

    public async Task<IReadOnlyList<MediaItemInfo>> ScanFoldersAsync(
        IEnumerable<string> folders,
        CancellationToken cancellationToken = default)
    {
        var folderList = folders.Where(f => !string.IsNullOrWhiteSpace(f) && Directory.Exists(f)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return await Task.Run(() =>
        {
            var items = new List<MediaItemInfo>();
            foreach (var root in folderList)
            {
                if (cancellationToken.IsCancellationRequested) break;
                try
                {
                    var options = new EnumerationOptions
                    {
                        IgnoreInaccessible = true,
                        RecurseSubdirectories = true,
                        MaxRecursionDepth = 4
                    };

                    foreach (var file in Directory.EnumerateFiles(root, "*", options))
                    {
                        if (cancellationToken.IsCancellationRequested) break;
                        var ext = Path.GetExtension(file);
                        MediaKind? kind = PhotoExtensions.Contains(ext) ? MediaKind.Photo :
                                          VideoExtensions.Contains(ext) ? MediaKind.Video :
                                          AudioExtensions.Contains(ext) ? MediaKind.Audio : null;
                        if (kind is null) continue;

                        var fi = new FileInfo(file);
                        var folderCover = FindFolderCover(fi.DirectoryName);
                        items.Add(new MediaItemInfo
                        {
                            Id = file.ToLowerInvariant(),
                            Title = Path.GetFileNameWithoutExtension(file),
                            Album = fi.Directory?.Name,
                            FilePath = file,
                            Kind = kind.Value,
                            SizeBytes = fi.Exists ? fi.Length : 0,
                            ThumbnailPath = kind == MediaKind.Photo ? file : folderCover,
                            LastOpenedUtc = fi.LastWriteTimeUtc
                        });

                        if (items.Count >= 1200) break;
                    }
                }
                catch
                {
                    // Skip unreadable folders gracefully.
                }
            }

            return (IReadOnlyList<MediaItemInfo>)items
                .OrderByDescending(m => m.LastOpenedUtc)
                .ToList();
        }, cancellationToken);
    }

    private static string? FindFolderCover(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory)) return null;
        foreach (var candidate in new[] { "cover.jpg", "cover.png", "folder.jpg", "folder.png", "album.jpg" })
        {
            var full = Path.Combine(directory, candidate);
            if (File.Exists(full)) return full;
        }
        return null;
    }
}
