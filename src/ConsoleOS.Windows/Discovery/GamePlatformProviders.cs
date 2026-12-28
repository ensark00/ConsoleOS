using System.Text.RegularExpressions;
using ConsoleOS.Core.Interfaces;
using ConsoleOS.Core.Models;
using Microsoft.Win32;

namespace ConsoleOS.Windows.Discovery;

public sealed class SteamDiscoveryProvider : IAppDiscoveryProvider
{
    public string ProviderName => "Steam";

    public Task<IReadOnlyList<AppEntry>> DiscoverAsync(CancellationToken cancellationToken)
    {
        return Task.Run(() =>
        {
            var results = new List<AppEntry>();
            var steamPath = FindSteamInstallPath();
            if (string.IsNullOrWhiteSpace(steamPath) || !Directory.Exists(steamPath))
                return (IReadOnlyList<AppEntry>)results;

            var libraryPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { steamPath };
            var vdfPath = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");
            if (File.Exists(vdfPath))
            {
                foreach (var lib in ParseLibraryFoldersVdf(File.ReadAllText(vdfPath)))
                    libraryPaths.Add(lib);
            }

            var libraryCacheDir = Path.Combine(steamPath, "appcache", "librarycache");

            foreach (var lib in libraryPaths)
            {
                if (cancellationToken.IsCancellationRequested) break;
                var steamAppsDir = Path.Combine(lib, "steamapps");
                if (!Directory.Exists(steamAppsDir)) continue;

                foreach (var acf in Directory.EnumerateFiles(steamAppsDir, "appmanifest_*.acf"))
                {
                    if (cancellationToken.IsCancellationRequested) break;
                    var parsed = ParseAppManifestAcf(File.ReadAllText(acf));
                    if (parsed is null) continue;

                    var (appId, name, installDir) = parsed.Value;
                    if (appId == "228980" || name.Contains("Steamworks Common Redistributables", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var gameFolder = Path.Combine(steamAppsDir, "common", installDir);
                    var mainExe = FindBestGameExe(gameFolder, name);
                    var (cover, hero, icon) = FindLocalSteamArtwork(libraryCacheDir, appId);

                    results.Add(new AppEntry
                    {
                        Title = name,
                        ExternalAppId = appId,
                        LaunchUri = $"steam://rungameid/{appId}",
                        ExecutablePath = mainExe ?? string.Empty,
                        WorkingDirectory = Directory.Exists(gameFolder) ? gameFolder : string.Empty,
                        IconSourcePath = icon ?? mainExe,
                        CoverCachePath = cover,
                        HeroCachePath = hero ?? cover,
                        Source = AppSource.Steam,
                        Category = AppCategory.Game
                    });
                }
            }

            return (IReadOnlyList<AppEntry>)results;
        }, cancellationToken);
    }

    public static List<string> ParseLibraryFoldersVdf(string content)
    {
        var paths = new List<string>();
        var matches = Regex.Matches(content, "\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase);
        foreach (Match m in matches)
        {
            var raw = m.Groups[1].Value.Replace("\\\\", "\\").Trim();
            if (!string.IsNullOrWhiteSpace(raw))
                paths.Add(raw);
        }
        return paths;
    }

    public static (string AppId, string Name, string InstallDir)? ParseAppManifestAcf(string content)
    {
        var appId = ExtractKey(content, "appid");
        var name = ExtractKey(content, "name");
        var installDir = ExtractKey(content, "installdir");
        if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(name))
            return null;
        return (appId, name, installDir ?? string.Empty);
    }

    private static string? ExtractKey(string content, string key)
    {
        var m = Regex.Match(content, $"\"{Regex.Escape(key)}\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value.Trim() : null;
    }

    private static string? FindSteamInstallPath()
    {
        try
        {
            using var cu = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            var path = cu?.GetValue("SteamPath") as string;
            if (!string.IsNullOrWhiteSpace(path))
                return path.Replace('/', '\\');

            using var lm = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam");
            return lm?.GetValue("InstallPath") as string;
        }
        catch
        {
            return null;
        }
    }

    private static (string? Cover, string? Hero, string? Icon) FindLocalSteamArtwork(string cacheDir, string appId)
    {
        if (!Directory.Exists(cacheDir)) return (null, null, null);

        string? cover = FirstExisting(
            Path.Combine(cacheDir, $"{appId}_library_600x900.jpg"),
            Path.Combine(cacheDir, appId, "library_600x900.jpg"),
            Path.Combine(cacheDir, $"{appId}_header.jpg"),
            Path.Combine(cacheDir, appId, "header.jpg"));

        string? hero = FirstExisting(
            Path.Combine(cacheDir, $"{appId}_library_hero.jpg"),
            Path.Combine(cacheDir, appId, "library_hero.jpg"),
            Path.Combine(cacheDir, $"{appId}_header.jpg"));

        string? icon = FirstExisting(
            Path.Combine(cacheDir, $"{appId}_icon.jpg"),
            Path.Combine(cacheDir, appId, "icon.jpg"));

        return (cover, hero, icon);
    }

    private static string? FirstExisting(params string[] paths) => paths.FirstOrDefault(File.Exists);

    private static string? FindBestGameExe(string gameFolder, string gameTitle)
    {
        if (!Directory.Exists(gameFolder)) return null;
        try
        {
            var exes = Directory.EnumerateFiles(gameFolder, "*.exe", SearchOption.TopDirectoryOnly)
                .Where(e => !e.Contains("unins", StringComparison.OrdinalIgnoreCase) &&
                            !e.Contains("crash", StringComparison.OrdinalIgnoreCase) &&
                            !e.Contains("redist", StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (exes.Count == 0) return null;
            var clean = new string(gameTitle.Where(char.IsLetterOrDigit).ToArray());
            return exes.FirstOrDefault(e => Path.GetFileNameWithoutExtension(e).Replace(" ", "").Contains(clean, StringComparison.OrdinalIgnoreCase))
                   ?? exes.OrderByDescending(e => new FileInfo(e).Length).FirstOrDefault();
        }
        catch
        {
            return null;
        }
    }
}

public sealed class EpicGamesDiscoveryProvider : IAppDiscoveryProvider
{
    public string ProviderName => "EpicGames";

    public Task<IReadOnlyList<AppEntry>> DiscoverAsync(CancellationToken cancellationToken)
    {
        return Task.Run(() =>
        {
            var results = new List<AppEntry>();
            var manifestDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Epic", "EpicGamesLauncher", "Data", "Manifests");

            if (!Directory.Exists(manifestDir))
                return (IReadOnlyList<AppEntry>)results;

            foreach (var file in Directory.EnumerateFiles(manifestDir, "*.item"))
            {
                if (cancellationToken.IsCancellationRequested) break;
                var entry = ParseManifestItem(File.ReadAllText(file));
                if (entry is not null)
                    results.Add(entry);
            }

            return (IReadOnlyList<AppEntry>)results;
        }, cancellationToken);
    }

    public static AppEntry? ParseManifestItem(string json)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            var root = doc.RootElement;
            var displayName = root.TryGetProperty("DisplayName", out var dn) ? dn.GetString() : null;
            var installLoc = root.TryGetProperty("InstallLocation", out var il) ? il.GetString() : null;
            var launchExe = root.TryGetProperty("LaunchExecutable", out var le) ? le.GetString() : null;
            var ns = root.TryGetProperty("CatalogNamespace", out var cns) ? cns.GetString() : null;
            var itemId = root.TryGetProperty("CatalogItemId", out var cid) ? cid.GetString() : null;
            var appName = root.TryGetProperty("AppName", out var an) ? an.GetString() : null;

            if (string.IsNullOrWhiteSpace(displayName) || string.IsNullOrWhiteSpace(installLoc))
                return null;

            var exePath = !string.IsNullOrWhiteSpace(launchExe)
                ? Path.Combine(installLoc, launchExe.Replace('/', '\\'))
                : string.Empty;

            var launchUri = (!string.IsNullOrWhiteSpace(ns) && !string.IsNullOrWhiteSpace(itemId) && !string.IsNullOrWhiteSpace(appName))
                ? $"com.epicgames.launcher://apps/{ns}%3A{itemId}%3A{appName}?action=launch&silent=true"
                : null;

            return new AppEntry
            {
                Title = displayName.Trim(),
                ExecutablePath = File.Exists(exePath) ? exePath : string.Empty,
                WorkingDirectory = Directory.Exists(installLoc) ? installLoc : string.Empty,
                IconSourcePath = File.Exists(exePath) ? exePath : null,
                LaunchUri = launchUri,
                ExternalAppId = appName,
                Source = AppSource.EpicGames,
                Category = AppCategory.Game
            };
        }
        catch
        {
            return null;
        }
    }
}

public sealed class GogDiscoveryProvider : IAppDiscoveryProvider
{
    public string ProviderName => "GOG";

    public Task<IReadOnlyList<AppEntry>> DiscoverAsync(CancellationToken cancellationToken)
    {
        return Task.Run(() =>
        {
            var results = new List<AppEntry>();
            foreach (var regPath in new[] { @"SOFTWARE\WOW6432Node\GOG.com\Games", @"SOFTWARE\GOG.com\Games" })
            {
                if (cancellationToken.IsCancellationRequested) break;
                try
                {
                    using var root = Registry.LocalMachine.OpenSubKey(regPath);
                    if (root is null) continue;
                    foreach (var sub in root.GetSubKeyNames())
                    {
                        using var gameKey = root.OpenSubKey(sub);
                        if (gameKey is null) continue;
                        var name = gameKey.GetValue("gameName") as string;
                        var exe = gameKey.GetValue("exe") as string;
                        var work = gameKey.GetValue("workingDir") as string;
                        var gameId = gameKey.GetValue("gameID") as string ?? sub;
                        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(exe) || !File.Exists(exe))
                            continue;

                        results.Add(new AppEntry
                        {
                            Title = name.Trim(),
                            ExecutablePath = exe,
                            WorkingDirectory = work ?? Path.GetDirectoryName(exe) ?? string.Empty,
                            IconSourcePath = exe,
                            ExternalAppId = gameId,
                            Source = AppSource.Gog,
                            Category = AppCategory.Game
                        });
                    }
                }
                catch
                {
                    // Skip inaccessible GOG registry key.
                }
            }
            return (IReadOnlyList<AppEntry>)results;
        }, cancellationToken);
    }
}

public sealed class XboxDiscoveryProvider : IAppDiscoveryProvider
{
    public string ProviderName => "Xbox";

    public Task<IReadOnlyList<AppEntry>> DiscoverAsync(CancellationToken cancellationToken)
    {
        return Task.Run(() =>
        {
            var results = new List<AppEntry>();
            var candidateRoots = new List<string>();

            foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType == DriveType.Fixed))
            {
                var xboxGames = Path.Combine(drive.RootDirectory.FullName, "XboxGames");
                if (Directory.Exists(xboxGames))
                    candidateRoots.Add(xboxGames);

                var gamingRoot = Path.Combine(drive.RootDirectory.FullName, ".GamingRoot");
                if (File.Exists(gamingRoot))
                {
                    try
                    {
                        var text = File.ReadAllText(gamingRoot, System.Text.Encoding.Unicode).Replace("\0", "");
                        var idx = text.IndexOf("RGBX", StringComparison.OrdinalIgnoreCase);
                        if (idx >= 0)
                        {
                            var folderName = new string(text[(idx + 4)..].Where(c => !char.IsControl(c)).ToArray()).Trim();
                            var resolved = Path.Combine(drive.RootDirectory.FullName, folderName);
                            if (Directory.Exists(resolved))
                                candidateRoots.Add(resolved);
                        }
                    }
                    catch { }
                }
            }

            foreach (var root in candidateRoots.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (cancellationToken.IsCancellationRequested) break;
                try
                {
                    foreach (var gameDir in Directory.EnumerateDirectories(root))
                    {
                        var contentDir = Directory.Exists(Path.Combine(gameDir, "Content"))
                            ? Path.Combine(gameDir, "Content")
                            : gameDir;

                        var configPath = Path.Combine(contentDir, "MicrosoftGame.Config");
                        if (!File.Exists(configPath)) continue;

                        try
                        {
                            var doc = System.Xml.Linq.XDocument.Load(configPath);
                            var shellVisual = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "ShellVisuals");
                            var title = shellVisual?.Attribute("DefaultDisplayName")?.Value ?? Path.GetFileName(gameDir);
                            var exeRel = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "Executable")?.Attribute("Name")?.Value;
                            var logoRel = shellVisual?.Attribute("Square150x150Logo")?.Value
                                       ?? shellVisual?.Attribute("SplashScreenImage")?.Value;

                            var exeFull = !string.IsNullOrWhiteSpace(exeRel) ? Path.Combine(contentDir, exeRel) : string.Empty;
                            var logoFull = !string.IsNullOrWhiteSpace(logoRel) ? Path.Combine(contentDir, logoRel) : null;

                            if (string.IsNullOrWhiteSpace(exeFull) || !File.Exists(exeFull)) continue;

                            results.Add(new AppEntry
                            {
                                Title = title.Trim(),
                                ExecutablePath = exeFull,
                                WorkingDirectory = contentDir,
                                IconSourcePath = File.Exists(logoFull) ? logoFull : exeFull,
                                CoverCachePath = File.Exists(logoFull) ? logoFull : null,
                                Source = AppSource.Xbox,
                                Category = AppCategory.Game
                            });
                        }
                        catch { }
                    }
                }
                catch { }
            }

            return (IReadOnlyList<AppEntry>)results;
        }, cancellationToken);
    }
}

public sealed class CustomFolderDiscoveryProvider : IAppDiscoveryProvider
{
    private readonly Func<IReadOnlyList<string>> _foldersAccessor;
    private readonly Func<IReadOnlyList<string>> _manualExesAccessor;

    public CustomFolderDiscoveryProvider(
        Func<IReadOnlyList<string>> foldersAccessor,
        Func<IReadOnlyList<string>> manualExesAccessor)
    {
        _foldersAccessor = foldersAccessor;
        _manualExesAccessor = manualExesAccessor;
    }

    public string ProviderName => "Custom";

    public Task<IReadOnlyList<AppEntry>> DiscoverAsync(CancellationToken cancellationToken)
    {
        return Task.Run(() =>
        {
            var results = new List<AppEntry>();

            foreach (var exe in _manualExesAccessor())
            {
                if (cancellationToken.IsCancellationRequested) break;
                if (string.IsNullOrWhiteSpace(exe) || !File.Exists(exe)) continue;
                var title = Path.GetFileNameWithoutExtension(exe);
                results.Add(new AppEntry
                {
                    Title = title,
                    ExecutablePath = exe,
                    WorkingDirectory = Path.GetDirectoryName(exe) ?? string.Empty,
                    IconSourcePath = exe,
                    Source = AppSource.ManualExe,
                    Category = DiscoveryFilter.GuessCategory(title, exe)
                });
            }

            foreach (var folder in _foldersAccessor())
            {
                if (cancellationToken.IsCancellationRequested) break;
                if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) continue;
                try
                {
                    foreach (var exe in Directory.EnumerateFiles(folder, "*.exe", new EnumerationOptions
                    {
                        IgnoreInaccessible = true,
                        RecurseSubdirectories = true,
                        MaxRecursionDepth = 2
                    }))
                    {
                        if (cancellationToken.IsCancellationRequested) break;
                        var title = Path.GetFileNameWithoutExtension(exe);
                        if (DiscoveryFilter.ShouldIgnoreTitle(title)) continue;
                        results.Add(new AppEntry
                        {
                            Title = title,
                            ExecutablePath = exe,
                            WorkingDirectory = Path.GetDirectoryName(exe) ?? string.Empty,
                            IconSourcePath = exe,
                            Source = AppSource.CustomFolder,
                            Category = DiscoveryFilter.GuessCategory(title, exe)
                        });
                    }
                }
                catch { }
            }

            return (IReadOnlyList<AppEntry>)results;
        }, cancellationToken);
    }
}
