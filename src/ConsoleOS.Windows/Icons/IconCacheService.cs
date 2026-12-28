using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Net.Http;
using System.Runtime.InteropServices;
using ConsoleOS.Core.Interfaces;
using ConsoleOS.Core.Models;
using ConsoleOS.Core.Services;

namespace ConsoleOS.Windows.Icons;

public sealed class IconCacheService : IIconCacheService
{
    private readonly SettingsService _settings;
    private readonly LoggingService _logger;
    private static readonly HttpClient SharedHttp = new() { Timeout = TimeSpan.FromSeconds(5) };

    public IconCacheService(SettingsService settings, LoggingService logger)
    {
        _settings = settings;
        _logger = logger;
    }

    public Task<string?> EnsureIconCachedAsync(AppEntry app, CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            var sources = new[] { app.IconSourcePath, app.ExecutablePath }.Where(p => !string.IsNullOrWhiteSpace(p) && File.Exists(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var stamp = string.Join("|", sources.Select(p => $"{p}:{File.GetLastWriteTimeUtc(p!).Ticks}"));
            var key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes($"{app.Id}|{app.IconIndex}|{stamp}")))[..24];
            var destPath = Path.Combine(_settings.IconCacheDirectory, $"v2_{key}.png");
            if (File.Exists(destPath) && new FileInfo(destPath).Length > 0)
            {
                app.IconCachePath = destPath;
                return (string?)destPath;
            }

            foreach (var source in sources)
            {
                try
                {
                    var ext = Path.GetExtension(source!).ToLowerInvariant();
                    using var bitmap = ext is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".webp"
                        ? LoadImageSafe(source!)
                        : ExtractBestIconBitmap(source!, string.Equals(source, app.IconSourcePath, StringComparison.OrdinalIgnoreCase) ? app.IconIndex : 0);
                    if (bitmap is null) continue;
                    bitmap.Save(destPath, ImageFormat.Png);
                    app.IconCachePath = destPath;
                    return destPath;
                }
                catch (Exception ex)
                {
                    _logger.Warn("IconCache", $"Icon extraction failed for {app.Title}: {ex.Message}");
                }
            }

            // Generate consistent original app icon badge if no OS icon was found.
            try
            {
                using var fallback = GenerateConsistentIconBadge(app);
                fallback.Save(destPath, ImageFormat.Png);
                app.IconCachePath = destPath;
                return destPath;
            }
            catch
            {
                return null;
            }
        }, cancellationToken);
    }

    public async Task<string?> EnsureCoverOrGeneratedCardAsync(AppEntry app, bool allowOnlineArtwork, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(app.CustomCoverPath) && File.Exists(app.CustomCoverPath))
            return app.CustomCoverPath;

        var iconPath = await EnsureIconCachedAsync(app, cancellationToken);

        if (allowOnlineArtwork && app.Source == AppSource.Steam && !string.IsNullOrWhiteSpace(app.ExternalAppId))
        {
            try
            {
                var jpgPath = Path.Combine(_settings.CoverCacheDirectory, $"{app.Id}_steam.jpg");
                if (File.Exists(jpgPath) && new FileInfo(jpgPath).Length > 2048) { app.CoverCachePath = jpgPath; return jpgPath; }
                var url = $"https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/{app.ExternalAppId}/library_600x900.jpg";
                using var resp = await SharedHttp.GetAsync(url, cancellationToken);
                if (resp.IsSuccessStatusCode)
                {
                    var bytes = await resp.Content.ReadAsByteArrayAsync(cancellationToken);
                    if (bytes.Length > 2048)
                    {
                        await File.WriteAllBytesAsync(jpgPath, bytes, cancellationToken);
                        app.CoverCachePath = jpgPath;
                        return jpgPath;
                    }
                }
            }
            catch
            {
                // Online artwork is best-effort and optional.
            }
        }

        var coverDest = Path.Combine(_settings.CoverCacheDirectory, $"{Path.GetFileNameWithoutExtension(iconPath) ?? app.Id}_cover.png");
        if (File.Exists(coverDest) && new FileInfo(coverDest).Length > 0)
        {
            app.CoverCachePath = coverDest;
            return coverDest;
        }

        await Task.Run(() =>
        {
            try
            {
                using var card = GenerateConsistentCoverCard(app, iconPath);
                card.Save(coverDest, ImageFormat.Png);
                app.CoverCachePath = coverDest;
            }
            catch { }
        }, cancellationToken);

        return app.CoverCachePath ?? iconPath;
    }

    public Task<string?> ExtractWindowIconAsync(string? executablePath, string key, CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
                return null;

            var safeKey = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(executablePath.ToLowerInvariant()))[..8]).ToLowerInvariant();
            var dest = Path.Combine(_settings.IconCacheDirectory, $"win_{safeKey}.png");
            if (File.Exists(dest)) return dest;

            try
            {
                using var bmp = ExtractBestIconBitmap(executablePath, 0);
                if (bmp is not null)
                {
                    bmp.Save(dest, ImageFormat.Png);
                    return dest;
                }
            }
            catch { }
            return null;
        }, cancellationToken);
    }

    private static Bitmap? LoadImageSafe(string path)
    {
        using var fs = File.OpenRead(path);
        using var img = Image.FromStream(fs);
        return new Bitmap(img);
    }

    private static Bitmap? ExtractBestIconBitmap(string filePath, int iconIndex)
    {
        if (filePath.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
        {
            using var iconFile = new Icon(filePath, 256, 256);
            return iconFile.ToBitmap();
        }
        // Try Jumbo shell image list for an executable default icon.
        if (iconIndex == 0 && filePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            var jumbo = ExtractJumboShellIcon(filePath);
            if (jumbo is not null) return jumbo;
        }

        var large = new nint[1];
        var small = new nint[1];
        var extracted = ExtractIconEx(filePath, iconIndex, large, small, 1);
        if (extracted > 0 && large[0] != nint.Zero)
        {
            try
            {
                using var icon = Icon.FromHandle(large[0]);
                return new Bitmap(icon.ToBitmap(), new Size(128, 128));
            }
            finally
            {
                DestroyIcon(large[0]);
                if (small[0] != nint.Zero) DestroyIcon(small[0]);
            }
        }

        if (filePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            using var assoc = Icon.ExtractAssociatedIcon(filePath);
            if (assoc is not null)
                return new Bitmap(assoc.ToBitmap(), new Size(128, 128));
        }
        return null;
    }

    private static Bitmap? ExtractJumboShellIcon(string filePath)
    {
        try
        {
            var shfi = new SHFILEINFO();
            var res = SHGetFileInfo(filePath, 0, ref shfi, (uint)Marshal.SizeOf<SHFILEINFO>(), SHGFI_SYSICONINDEX);
            if (res == nint.Zero) return null;

            var iid = new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950"); // IImageList
            if (SHGetImageList(SHIL_JUMBO, ref iid, out IImageList? imageList) != 0 || imageList is null)
                return null;

            try
            {
                if (imageList.GetIcon(shfi.iIcon, ILD_TRANSPARENT, out var hIcon) == 0 && hIcon != nint.Zero)
                {
                    try
                    {
                        using var icon = Icon.FromHandle(hIcon);
                        return new Bitmap(icon.ToBitmap());
                    }
                    finally
                    {
                        DestroyIcon(hIcon);
                    }
                }
            }
            finally
            {
                if (Marshal.IsComObject(imageList))
                    Marshal.ReleaseComObject(imageList);
            }
        }
        catch
        {
            // Fall back to ExtractIconEx.
        }
        return null;
    }

    private static Bitmap GenerateConsistentIconBadge(AppEntry app)
    {
        var bmp = new Bitmap(256, 256);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var palette = PickPalette(app.Id + app.Title);
        using var bgBrush = new LinearGradientBrush(new Rectangle(0, 0, 256, 256), palette.Primary, palette.Secondary, 45f);
        g.FillRectangle(bgBrush, 0, 0, 256, 256);

        var initials = GetInitials(app.DisplayTitle);
        using var font = new Font("Segoe UI", 86, FontStyle.Bold, GraphicsUnit.Pixel);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var textBrush = new SolidBrush(Color.FromArgb(245, 255, 255, 255));
        g.DrawString(initials, font, textBrush, new RectangleF(0, 0, 256, 256), sf);
        return bmp;
    }

    private static Bitmap GenerateConsistentCoverCard(AppEntry app, string? iconPath)
    {
        const int w = 420;
        const int h = 560;
        var bmp = new Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.HighQuality;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;

        var palette = PickPalette(app.Id + app.Title);
        using var bg = new LinearGradientBrush(new Rectangle(0, 0, w, h), palette.Primary, palette.Secondary, 130f);
        g.FillRectangle(bg, 0, 0, w, h);

        // Subtle geometric diagonal accent
        using (var accentBrush = new SolidBrush(Color.FromArgb(28, 255, 255, 255)))
        {
            g.FillEllipse(accentBrush, -80, -60, 360, 360);
            g.FillEllipse(accentBrush, 180, 300, 320, 320);
        }

        // Center real app icon
        if (!string.IsNullOrWhiteSpace(iconPath) && File.Exists(iconPath))
        {
            try
            {
                using var iconBmp = LoadImageSafe(iconPath);
                if (iconBmp is not null)
                {
                    using var glowBrush = new SolidBrush(Color.FromArgb(42, 0, 0, 0));
                    g.FillEllipse(glowBrush, (w - 190) / 2, 145, 190, 190);
                    g.DrawImage(iconBmp, (w - 156) / 2, 160, 156, 156);
                }
            }
            catch { }
        }

        // Bottom gradient scrim + source tag
        using (var scrim = new LinearGradientBrush(new Rectangle(0, 340, w, 220), Color.FromArgb(0, 6, 10, 20), Color.FromArgb(225, 6, 10, 20), 90f))
        {
            g.FillRectangle(scrim, 0, 340, w, 220);
        }

        using var badgeFont = new Font("Segoe UI", 16, FontStyle.Bold, GraphicsUnit.Pixel);
        using var badgeBrush = new SolidBrush(Color.FromArgb(190, 160, 210, 255));
        g.DrawString(app.Source.ToString().ToUpperInvariant(), badgeFont, badgeBrush, new PointF(28, 420));

        using var titleFont = new Font("Segoe UI", 26, FontStyle.Bold, GraphicsUnit.Pixel);
        using var titleBrush = new SolidBrush(Color.White);
        g.DrawString(app.DisplayTitle, titleFont, titleBrush, new RectangleF(28, 448, w - 56, 92));

        return bmp;
    }

    private static (Color Primary, Color Secondary) PickPalette(string seed)
    {
        var hash = (int)(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(seed))[0]);
        var palettes = new (Color, Color)[]
        {
            (Color.FromArgb(16, 36, 78), Color.FromArgb(9, 14, 28)),
            (Color.FromArgb(20, 56, 98), Color.FromArgb(10, 18, 36)),
            (Color.FromArgb(30, 44, 86), Color.FromArgb(11, 16, 30)),
            (Color.FromArgb(15, 58, 82), Color.FromArgb(8, 16, 28)),
            (Color.FromArgb(42, 36, 84), Color.FromArgb(12, 13, 28))
        };
        return palettes[hash % palettes.Length];
    }

    private static string GetInitials(string title)
    {
        var parts = title.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2)
            return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[1][0])}";
        return parts.Length == 1 && parts[0].Length >= 2
            ? parts[0][..2].ToUpperInvariant()
            : (title.Length > 0 ? title[..1].ToUpperInvariant() : "OS");
    }

    private const uint SHGFI_SYSICONINDEX = 0x00004000;
    private const int SHIL_JUMBO = 0x4;
    private const int ILD_TRANSPARENT = 0x00000001;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern nint SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

    [DllImport("shell32.dll", EntryPoint = "#727")]
    private static extern int SHGetImageList(int iImageList, ref Guid riid, out IImageList? ppv);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint ExtractIconEx(string lpszFile, int nIconIndex, nint[] phiconLarge, nint[] phiconSmall, uint nIcons);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(nint hIcon);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEINFO
    {
        public nint hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    [ComImport]
    [Guid("46EB5926-582E-4017-9FDF-E8998DAA0950")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IImageList
    {
        [PreserveSig] int Add(nint hbmImage, nint hbmMask, ref int pi);
        [PreserveSig] int ReplaceIcon(int i, nint hicon, ref int pi);
        [PreserveSig] int SetOverlayImage(int iImage, int iOverlay);
        [PreserveSig] int Replace(int i, nint hbmImage, nint hbmMask);
        [PreserveSig] int AddMasked(nint hbmImage, int crMask, ref int pi);
        [PreserveSig] int Draw(nint pimldp);
        [PreserveSig] int Remove(int i);
        [PreserveSig] int GetIcon(int i, int flags, out nint picon);
    }
}


