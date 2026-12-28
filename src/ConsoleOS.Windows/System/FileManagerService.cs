using System.Diagnostics;
using System.Runtime.InteropServices;
using ConsoleOS.Core.Interfaces;
using ConsoleOS.Core.Models;

namespace ConsoleOS.Windows.Platform;

public sealed class FileManagerService : IFileManagerService
{
    public IReadOnlyList<KnownFolderInfo> GetKnownFolders()
    {
        var list = new List<KnownFolderInfo>();
        AddKnown(list, "Desktop", "Masaüstü / Desktop", Environment.SpecialFolder.DesktopDirectory, "Desktop");
        AddKnown(list, "Documents", "Belgeler / Documents", Environment.SpecialFolder.MyDocuments, "Documents");
        AddKnown(list, "Downloads", "İndirilenler / Downloads", GetDownloadsPath(), "Downloads");
        AddKnown(list, "Pictures", "Resimler / Pictures", Environment.SpecialFolder.MyPictures, "Pictures");
        AddKnown(list, "Videos", "Videolar / Videos", Environment.SpecialFolder.MyVideos, "Videos");
        AddKnown(list, "Music", "Müzik / Music", Environment.SpecialFolder.MyMusic, "Music");

        foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady))
        {
            var label = string.IsNullOrWhiteSpace(drive.VolumeLabel) ? drive.Name : $"{drive.VolumeLabel} ({drive.Name.TrimEnd('\\')})";
            list.Add(new KnownFolderInfo
            {
                Key = $"Drive_{drive.Name}",
                DisplayName = label,
                Path = drive.RootDirectory.FullName,
                IconGlyph = "Drive",
                IsDrive = true
            });
        }
        return list;
    }

    public Task<(IReadOnlyList<FileItemInfo> Items, string? Error)> ListDirectoryAsync(string path, CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            var items = new List<FileItemInfo>();
            try
            {
                if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
                    return ((IReadOnlyList<FileItemInfo>)items, $"Directory not found: {path}");

                var dirInfo = new DirectoryInfo(path);
                foreach (var dir in dirInfo.EnumerateDirectories())
                {
                    if (cancellationToken.IsCancellationRequested) break;
                    items.Add(new FileItemInfo
                    {
                        Name = dir.Name,
                        FullPath = dir.FullName,
                        IsDirectory = true,
                        ModifiedUtc = dir.LastWriteTimeUtc,
                        IsHidden = (dir.Attributes & FileAttributes.Hidden) != 0
                    });
                }

                foreach (var file in dirInfo.EnumerateFiles())
                {
                    if (cancellationToken.IsCancellationRequested) break;
                    items.Add(new FileItemInfo
                    {
                        Name = file.Name,
                        FullPath = file.FullName,
                        IsDirectory = false,
                        SizeBytes = file.Length,
                        ModifiedUtc = file.LastWriteTimeUtc,
                        Extension = file.Extension,
                        ThumbnailPath = IsPreviewableImage(file.Extension) ? file.FullName : null,
                        IsHidden = (file.Attributes & FileAttributes.Hidden) != 0,
                        IsReadOnly = file.IsReadOnly
                    });
                }

                return ((IReadOnlyList<FileItemInfo>)items, (string?)null);
            }
            catch (UnauthorizedAccessException ex)
            {
                return ((IReadOnlyList<FileItemInfo>)items, $"Permission denied: {ex.Message}");
            }
            catch (Exception ex)
            {
                return ((IReadOnlyList<FileItemInfo>)items, ex.Message);
            }
        }, cancellationToken);
    }

    public Task<IReadOnlyList<FileItemInfo>> SearchDirectoryAsync(string rootPath, string query, int maxResults = 200, CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            var results = new List<FileItemInfo>();
            if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath) || string.IsNullOrWhiteSpace(query))
                return (IReadOnlyList<FileItemInfo>)results;

            try
            {
                var opts = new EnumerationOptions
                {
                    IgnoreInaccessible = true,
                    RecurseSubdirectories = true,
                    MaxRecursionDepth = 5
                };

                foreach (var path in Directory.EnumerateFileSystemEntries(rootPath, "*", opts))
                {
                    if (cancellationToken.IsCancellationRequested || results.Count >= maxResults) break;
                    var name = Path.GetFileName(path);
                    if (!name.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase)) continue;

                    bool isDir = Directory.Exists(path);
                    long size = 0;
                    DateTime mod = DateTime.UtcNow;
                    try
                    {
                        if (isDir) mod = Directory.GetLastWriteTimeUtc(path);
                        else
                        {
                            var fi = new FileInfo(path);
                            size = fi.Length;
                            mod = fi.LastWriteTimeUtc;
                        }
                    }
                    catch { }

                    var ext = isDir ? string.Empty : Path.GetExtension(path);
                    results.Add(new FileItemInfo
                    {
                        Name = name,
                        FullPath = path,
                        IsDirectory = isDir,
                        SizeBytes = size,
                        ModifiedUtc = mod,
                        Extension = ext,
                        ThumbnailPath = !isDir && IsPreviewableImage(ext) ? path : null
                    });
                }
            }
            catch { }
            return (IReadOnlyList<FileItemInfo>)results;
        }, cancellationToken);
    }

    public Task<(bool Success, string? Error)> CopyItemsAsync(IEnumerable<string> sourcePaths, string destinationDirectory, CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            try
            {
                if (!Directory.Exists(destinationDirectory))
                    return (false, "Destination folder does not exist.");

                foreach (var src in sourcePaths)
                {
                    if (cancellationToken.IsCancellationRequested) return (false, "Operation cancelled.");
                    var name = Path.GetFileName(src.TrimEnd('\\'));
                    var dest = GetUniqueDestinationPath(Path.Combine(destinationDirectory, name));

                    if (Directory.Exists(src))
                        CopyDirectoryRecursive(src, dest, cancellationToken);
                    else if (File.Exists(src))
                        File.Copy(src, dest, false);
                }
                return (true, (string?)null);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }, cancellationToken);
    }

    public Task<(bool Success, string? Error)> MoveItemsAsync(IEnumerable<string> sourcePaths, string destinationDirectory, CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            try
            {
                if (!Directory.Exists(destinationDirectory))
                    return (false, "Destination folder does not exist.");

                foreach (var src in sourcePaths)
                {
                    if (cancellationToken.IsCancellationRequested) return (false, "Operation cancelled.");
                    var name = Path.GetFileName(src.TrimEnd('\\'));
                    var dest = GetUniqueDestinationPath(Path.Combine(destinationDirectory, name));

                    if (Directory.Exists(src))
                        Directory.Move(src, dest);
                    else if (File.Exists(src))
                        File.Move(src, dest);
                }
                return (true, (string?)null);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }, cancellationToken);
    }

    public (bool Success, string? Error) RenameItem(string path, string newName)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(newName) || newName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                return (false, "Invalid file or folder name.");

            var parent = Path.GetDirectoryName(path.TrimEnd('\\'));
            if (string.IsNullOrWhiteSpace(parent)) return (false, "Invalid parent directory.");
            var dest = Path.Combine(parent, newName.Trim());
            if (Directory.Exists(path))
                Directory.Move(path, dest);
            else if (File.Exists(path))
                File.Move(path, dest);
            else
                return (false, "Item not found.");

            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public (bool Success, string? Error) CreateDirectory(string parentPath, string folderName)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(folderName) || folderName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                return (false, "Invalid folder name.");
            var full = Path.Combine(parentPath, folderName.Trim());
            Directory.CreateDirectory(full);
            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public (bool Success, string? Error) DeleteToRecycleBin(IEnumerable<string> paths)
    {
        try
        {
            var valid = paths.Where(p => File.Exists(p) || Directory.Exists(p)).ToList();
            if (valid.Count == 0) return (false, "No valid items selected.");

            // SHFileOperation requires double-null-terminated string
            var joined = string.Join('\0', valid) + "\0\0";
            var op = new SHFILEOPSTRUCT
            {
                wFunc = 0x0003 /* FO_DELETE */,
                pFrom = joined,
                fFlags = 0x0040 /* FOF_ALLOWUNDO */ | 0x0010 /* FOF_NOCONFIRMATION */ | 0x0400 /* FOF_NOERRORUI */
            };
            int res = SHFileOperation(ref op);
            return res == 0 ? (true, null) : (false, $"Recycle Bin operation failed (code {res}).");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public (bool Success, string? Error) OpenWithDefaultApp(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    private static void CopyDirectoryRecursive(string sourceDir, string destDir, CancellationToken ct)
    {
        Directory.CreateDirectory(destDir);
        foreach (var file in Directory.GetFiles(sourceDir))
        {
            ct.ThrowIfCancellationRequested();
            File.Copy(file, Path.Combine(destDir, Path.GetFileName(file)), false);
        }
        foreach (var dir in Directory.GetDirectories(sourceDir))
        {
            ct.ThrowIfCancellationRequested();
            CopyDirectoryRecursive(dir, Path.Combine(destDir, Path.GetFileName(dir)), ct);
        }
    }

    private static string GetUniqueDestinationPath(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path)) return path;
        var dir = Path.GetDirectoryName(path) ?? string.Empty;
        var stem = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        for (int i = 1; i < 1000; i++)
        {
            var candidate = Path.Combine(dir, $"{stem} ({i}){ext}");
            if (!File.Exists(candidate) && !Directory.Exists(candidate))
                return candidate;
        }
        return path;
    }

    private static bool IsPreviewableImage(string ext) =>
        ext.Equals(".png", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".bmp", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".webp", StringComparison.OrdinalIgnoreCase);

    private static void AddKnown(List<KnownFolderInfo> list, string key, string label, Environment.SpecialFolder sf, string glyph)
        => AddKnown(list, key, label, Environment.GetFolderPath(sf), glyph);

    private static void AddKnown(List<KnownFolderInfo> list, string key, string label, string path, string glyph)
    {
        if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
            list.Add(new KnownFolderInfo { Key = key, DisplayName = label, Path = path, IconGlyph = glyph });
    }

    private static string GetDownloadsPath()
    {
        try
        {
            var guid = new Guid("374DE290-123F-4565-9164-39C4925E467B");
            if (SHGetKnownFolderPath(ref guid, 0, nint.Zero, out var ptr) == 0 && ptr != nint.Zero)
            {
                try { return Marshal.PtrToStringUni(ptr) ?? string.Empty; }
                finally { Marshal.FreeCoTaskMem(ptr); }
            }
        }
        catch { }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    }

    [DllImport("shell32.dll")]
    private static extern int SHGetKnownFolderPath(ref Guid rfid, uint dwFlags, nint hToken, out nint ppszPath);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref SHFILEOPSTRUCT lpFileOp);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCT
    {
        public nint hwnd;
        public uint wFunc;
        [MarshalAs(UnmanagedType.LPWStr)] public string pFrom;
        [MarshalAs(UnmanagedType.LPWStr)] public string? pTo;
        public ushort fFlags;
        [MarshalAs(UnmanagedType.Bool)] public bool fAnyOperationsAborted;
        public nint hNameMappings;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpszProgressTitle;
    }
}
