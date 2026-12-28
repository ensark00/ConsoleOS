using ConsoleOS.Core.Interfaces;
using ConsoleOS.Core.Models;
using Microsoft.Win32;

namespace ConsoleOS.Windows.Discovery;

public sealed class InstalledWin32DiscoveryProvider : IAppDiscoveryProvider
{
    public string ProviderName => "Win32Registry";

    public Task<IReadOnlyList<AppEntry>> DiscoverAsync(CancellationToken cancellationToken)
    {
        return Task.Run(() =>
        {
            var results = new List<AppEntry>();
            var roots = new (RegistryKey Hive, string SubKey)[]
            {
                (Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
                (Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"),
                (Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")
            };

            foreach (var (hive, subKeyPath) in roots)
            {
                if (cancellationToken.IsCancellationRequested) break;
                try
                {
                    using var rootKey = hive.OpenSubKey(subKeyPath);
                    if (rootKey is null) continue;

                    foreach (var name in rootKey.GetSubKeyNames())
                    {
                        if (cancellationToken.IsCancellationRequested) break;
                        using var appKey = rootKey.OpenSubKey(name);
                        if (appKey is null) continue;

                        if (Equals(appKey.GetValue("SystemComponent"), 1))
                            continue;

                        var displayName = appKey.GetValue("DisplayName") as string;
                        if (string.IsNullOrWhiteSpace(displayName) || DiscoveryFilter.ShouldIgnoreTitle(displayName))
                            continue;

                        if (displayName.Contains("SDK", StringComparison.OrdinalIgnoreCase) ||
                            displayName.Contains("Runtime", StringComparison.OrdinalIgnoreCase) ||
                            displayName.Contains("Redistributable", StringComparison.OrdinalIgnoreCase) ||
                            displayName.Contains("Driver", StringComparison.OrdinalIgnoreCase))
                            continue;

                        var (iconPath, iconIndex) = ParseIconSpec(appKey.GetValue("DisplayIcon") as string);
                        var installLoc = appKey.GetValue("InstallLocation") as string;

                        var exePath = ResolveExecutable(iconPath, installLoc, displayName);
                        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
                            continue;

                        if (exePath.Contains("unins", StringComparison.OrdinalIgnoreCase) ||
                            exePath.Contains("setup", StringComparison.OrdinalIgnoreCase))
                            continue;

                        results.Add(new AppEntry
                        {
                            Title = displayName.Trim(),
                            ExecutablePath = exePath,
                            WorkingDirectory = Path.GetDirectoryName(exePath) ?? string.Empty,
                            IconSourcePath = File.Exists(iconPath) ? iconPath : exePath,
                            IconIndex = iconIndex,
                            Source = AppSource.Win32Registry,
                            Category = DiscoveryFilter.GuessCategory(displayName, exePath)
                        });
                    }
                }
                catch
                {
                    // Skip inaccessible registry branches.
                }
            }

            return (IReadOnlyList<AppEntry>)results;
        }, cancellationToken);
    }

    private static (string Path, int Index) ParseIconSpec(string? spec)
    {
        if (string.IsNullOrWhiteSpace(spec)) return (string.Empty, 0);
        var trimmed = spec.Trim().Trim('"');
        var comma = trimmed.LastIndexOf(',');
        if (comma > 1 && int.TryParse(trimmed[(comma + 1)..].Trim(), out var idx))
            return (trimmed[..comma].Trim().Trim('"'), idx);
        return (trimmed, 0);
    }

    private static string ResolveExecutable(string iconPath, string? installLoc, string displayName)
    {
        if (!string.IsNullOrWhiteSpace(iconPath) &&
            iconPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
            File.Exists(iconPath))
        {
            return iconPath;
        }

        if (!string.IsNullOrWhiteSpace(installLoc) && Directory.Exists(installLoc))
        {
            try
            {
                var exes = Directory.EnumerateFiles(installLoc, "*.exe", SearchOption.TopDirectoryOnly)
                    .Where(e => !e.Contains("unins", StringComparison.OrdinalIgnoreCase) &&
                                !e.Contains("crash", StringComparison.OrdinalIgnoreCase) &&
                                !e.Contains("update", StringComparison.OrdinalIgnoreCase))
                    .ToList();
                var cleanTitle = new string(displayName.Where(char.IsLetterOrDigit).ToArray());
                var best = exes.FirstOrDefault(e =>
                    Path.GetFileNameWithoutExtension(e).Replace(" ", "").Contains(cleanTitle, StringComparison.OrdinalIgnoreCase))
                    ?? (exes.Count == 1 ? exes[0] : null);
                if (!string.IsNullOrWhiteSpace(best))
                    return best;
            }
            catch
            {
                // Ignore directory errors.
            }
        }
        return string.Empty;
    }
}
