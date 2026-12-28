using System.Xml.Linq;
using ConsoleOS.Core.Interfaces;
using ConsoleOS.Core.Models;
using Windows.Management.Deployment;

namespace ConsoleOS.Windows.Discovery;

public sealed class MsixStoreDiscoveryProvider : IAppDiscoveryProvider
{
    public string ProviderName => "MicrosoftStore";

    public async Task<IReadOnlyList<AppEntry>> DiscoverAsync(CancellationToken cancellationToken)
    {
        var results = new List<AppEntry>();
        try
        {
            var pm = new PackageManager();
            var packages = pm.FindPackagesForUser(string.Empty);

            foreach (var pkg in packages)
            {
                if (cancellationToken.IsCancellationRequested) break;
                if (pkg.IsFramework || pkg.IsResourcePackage || pkg.SignatureKind == global::Windows.ApplicationModel.PackageSignatureKind.System)
                    continue;

                try
                {
                    var appEntries = await pkg.GetAppListEntriesAsync();
                    if (appEntries is null || appEntries.Count == 0) continue;

                    string? installPath = null;
                    try { installPath = pkg.EffectivePath; } catch { }

                    foreach (var entry in appEntries)
                    {
                        var title = entry.DisplayInfo?.DisplayName;
                        var aumid = entry.AppUserModelId;
                        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(aumid))
                            continue;
                        if (DiscoveryFilter.ShouldIgnoreTitle(title))
                            continue;

                        var logoPath = FindStoreLogoPath(installPath);
                        results.Add(new AppEntry
                        {
                            Title = title.Trim(),
                            AppUserModelId = aumid,
                            IconSourcePath = logoPath,
                            CoverCachePath = logoPath,
                            Source = AppSource.MicrosoftStore,
                            Category = DiscoveryFilter.GuessCategory(title, installPath ?? string.Empty, aumid)
                        });
                    }
                }
                catch
                {
                    // Skip packages that deny app-list enumeration.
                }
            }
        }
        catch
        {
            // PackageManager may not be available in restricted environments.
        }

        return results;
    }

    private static string? FindStoreLogoPath(string? installPath)
    {
        if (string.IsNullOrWhiteSpace(installPath) || !Directory.Exists(installPath))
            return null;

        try
        {
            var manifestPath = Path.Combine(installPath, "AppxManifest.xml");
            if (File.Exists(manifestPath))
            {
                var doc = XDocument.Load(manifestPath);
                var visual = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "VisualElements");
                var relLogo = visual?.Attribute("Square150x150Logo")?.Value
                           ?? visual?.Attribute("Square44x44Logo")?.Value
                           ?? doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "Logo")?.Value;

                if (!string.IsNullOrWhiteSpace(relLogo))
                {
                    var resolved = ResolveScaledAsset(installPath, relLogo);
                    if (resolved is not null) return resolved;
                }
            }
        }
        catch
        {
            // Ignore malformed manifest.
        }

        return null;
    }

    private static string? ResolveScaledAsset(string root, string relative)
    {
        var direct = Path.Combine(root, relative.Replace('/', '\\'));
        if (File.Exists(direct)) return direct;

        var dir = Path.GetDirectoryName(direct);
        var stem = Path.GetFileNameWithoutExtension(direct);
        var ext = Path.GetExtension(direct);
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return null;

        var match = Directory.EnumerateFiles(dir, $"{stem}*{ext}")
            .Where(f => !f.Contains("contrast-", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(f => new FileInfo(f).Length)
            .FirstOrDefault();
        return match;
    }
}
