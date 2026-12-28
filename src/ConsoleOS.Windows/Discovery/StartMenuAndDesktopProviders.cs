using ConsoleOS.Core.Interfaces;
using ConsoleOS.Core.Models;

namespace ConsoleOS.Windows.Discovery;

public static class DiscoveryFilter
{
    private static readonly string[] IgnoredNameKeywords =
    {
        "uninstall", "kaldır", "kaldir", "readme", "benioku", "license", "lisans",
        "documentation", "manual", "help", "yardım", "updater", "crash", "redistributable",
        "vcredist", "directx", "debug", "command prompt"
    };

    private static readonly string[] GameHints =
    {
        "steam", "epic", "gog", "game", "oyun", "play", "minecraft", "valorant",
        "fortnite", "cyberpunk", "witcher", "elden", "halo", "forza", "counter-strike"
    };

    public static bool ShouldIgnoreTitle(string title)
    {
        if (string.IsNullOrWhiteSpace(title)) return true;
        foreach (var kw in IgnoredNameKeywords)
        {
            if (title.Contains(kw, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static AppCategory GuessCategory(string title, string path, string? uri = null)
    {
        var combined = $"{title} {path} {uri}".ToLowerInvariant();
        if (combined.StartsWith("steam://") || combined.Contains("steamapps") ||
            combined.Contains("epic games") || combined.Contains("gog galaxy") ||
            combined.Contains("xboxgames"))
            return AppCategory.Game;

        foreach (var hint in GameHints)
        {
            if (combined.Contains(hint, StringComparison.Ordinal))
                return AppCategory.Game;
        }
        return AppCategory.Application;
    }
}

public sealed class StartMenuDiscoveryProvider : IAppDiscoveryProvider
{
    public string ProviderName => "StartMenu";

    public Task<IReadOnlyList<AppEntry>> DiscoverAsync(CancellationToken cancellationToken)
    {
        return Task.Run(() =>
        {
            var results = new List<AppEntry>();
            var roots = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)
            };

            foreach (var root in roots.Where(r => !string.IsNullOrWhiteSpace(r) && Directory.Exists(r)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (cancellationToken.IsCancellationRequested) break;
                try
                {
                    foreach (var file in Directory.EnumerateFiles(root, "*.*", new EnumerationOptions
                    {
                        IgnoreInaccessible = true,
                        RecurseSubdirectories = true,
                        MaxRecursionDepth = 4
                    }))
                    {
                        if (cancellationToken.IsCancellationRequested) break;
                        var ext = Path.GetExtension(file);
                        if (!ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase) &&
                            !ext.Equals(".url", StringComparison.OrdinalIgnoreCase))
                            continue;

                        var title = Path.GetFileNameWithoutExtension(file);
                        if (DiscoveryFilter.ShouldIgnoreTitle(title))
                            continue;

                        var resolved = ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase)
                            ? ShortcutResolver.ResolveLnk(file)
                            : ShortcutResolver.ResolveUrl(file);

                        if (resolved is null || string.IsNullOrWhiteSpace(resolved.TargetPath))
                            continue;

                        var isUri = resolved.TargetPath.Contains("://", StringComparison.Ordinal);
                        if (!isUri && !File.Exists(resolved.TargetPath))
                            continue;

                        if (!isUri && !resolved.TargetPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                            continue;

                        results.Add(new AppEntry
                        {
                            Title = title,
                            ExecutablePath = isUri ? string.Empty : resolved.TargetPath,
                            LaunchUri = isUri ? resolved.TargetPath : null,
                            Arguments = resolved.Arguments,
                            WorkingDirectory = resolved.WorkingDirectory,
                            IconSourcePath = string.IsNullOrWhiteSpace(resolved.IconLocation) ? resolved.TargetPath : resolved.IconLocation,
                            IconIndex = resolved.IconIndex,
                            Source = AppSource.StartMenu,
                            Category = DiscoveryFilter.GuessCategory(title, resolved.TargetPath, isUri ? resolved.TargetPath : null)
                        });
                    }
                }
                catch
                {
                    // Skip unreadable folders safely.
                }
            }

            return (IReadOnlyList<AppEntry>)results;
        }, cancellationToken);
    }
}

public sealed class DesktopDiscoveryProvider : IAppDiscoveryProvider
{
    public string ProviderName => "Desktop";

    public Task<IReadOnlyList<AppEntry>> DiscoverAsync(CancellationToken cancellationToken)
    {
        return Task.Run(() =>
        {
            var results = new List<AppEntry>();
            var roots = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
            };

            foreach (var root in roots.Where(r => !string.IsNullOrWhiteSpace(r) && Directory.Exists(r)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (cancellationToken.IsCancellationRequested) break;
                try
                {
                    foreach (var file in Directory.EnumerateFiles(root))
                    {
                        if (cancellationToken.IsCancellationRequested) break;
                        var ext = Path.GetExtension(file);
                        var title = Path.GetFileNameWithoutExtension(file);
                        if (DiscoveryFilter.ShouldIgnoreTitle(title)) continue;

                        if (ext.Equals(".exe", StringComparison.OrdinalIgnoreCase))
                        {
                            results.Add(new AppEntry
                            {
                                Title = title,
                                ExecutablePath = file,
                                WorkingDirectory = Path.GetDirectoryName(file) ?? string.Empty,
                                IconSourcePath = file,
                                Source = AppSource.Desktop,
                                Category = DiscoveryFilter.GuessCategory(title, file)
                            });
                        }
                        else if (ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase) || ext.Equals(".url", StringComparison.OrdinalIgnoreCase))
                        {
                            var resolved = ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase)
                                ? ShortcutResolver.ResolveLnk(file)
                                : ShortcutResolver.ResolveUrl(file);
                            if (resolved is null || string.IsNullOrWhiteSpace(resolved.TargetPath)) continue;

                            var isUri = resolved.TargetPath.Contains("://", StringComparison.Ordinal);
                            if (!isUri && (!File.Exists(resolved.TargetPath) || !resolved.TargetPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)))
                                continue;

                            results.Add(new AppEntry
                            {
                                Title = title,
                                ExecutablePath = isUri ? string.Empty : resolved.TargetPath,
                                LaunchUri = isUri ? resolved.TargetPath : null,
                                Arguments = resolved.Arguments,
                                WorkingDirectory = resolved.WorkingDirectory,
                                IconSourcePath = string.IsNullOrWhiteSpace(resolved.IconLocation) ? resolved.TargetPath : resolved.IconLocation,
                                IconIndex = resolved.IconIndex,
                                Source = AppSource.Desktop,
                                Category = DiscoveryFilter.GuessCategory(title, resolved.TargetPath, isUri ? resolved.TargetPath : null)
                            });
                        }
                    }
                }
                catch
                {
                    // Ignore desktop read errors safely.
                }
            }

            return (IReadOnlyList<AppEntry>)results;
        }, cancellationToken);
    }
}
