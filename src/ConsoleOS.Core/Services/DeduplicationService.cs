using ConsoleOS.Core.Models;

namespace ConsoleOS.Core.Services;

public static class DeduplicationService
{
    private static readonly Dictionary<AppSource, int> SourcePriority = new()
    {
        [AppSource.ManualExe] = 100,
        [AppSource.Steam] = 95,
        [AppSource.EpicGames] = 92,
        [AppSource.Gog] = 90,
        [AppSource.Xbox] = 88,
        [AppSource.MicrosoftStore] = 85,
        [AppSource.StartMenu] = 70,
        [AppSource.Desktop] = 65,
        [AppSource.CustomFolder] = 60,
        [AppSource.Win32Registry] = 50
    };

    public static List<AppEntry> MergeDuplicates(IEnumerable<AppEntry> candidates)
    {
        var merged = new List<AppEntry>();
        var byKey = new Dictionary<string, AppEntry>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in candidates)
        {
            if (string.IsNullOrWhiteSpace(item.Title))
                continue;

            var keys = GetMatchKeys(item);
            AppEntry? existing = null;
            foreach (var key in keys)
            {
                if (byKey.TryGetValue(key, out existing))
                    break;
            }

            if (existing is null)
            {
                var clone = CloneEntry(item);
                if (string.IsNullOrWhiteSpace(clone.Id))
                    clone.Id = ComputeStableId(clone);
                merged.Add(clone);
                foreach (var key in keys)
                    byKey[key] = clone;
            }
            else
            {
                MergeInto(existing, item);
                foreach (var key in keys)
                    byKey[key] = existing;
            }
        }

        return merged;
    }

    public static string ComputeStableId(AppEntry app)
    {
        var raw = !string.IsNullOrWhiteSpace(app.AppUserModelId) ? $"aumid:{app.AppUserModelId}" :
                  !string.IsNullOrWhiteSpace(app.LaunchUri) ? $"uri:{app.LaunchUri}" :
                  !string.IsNullOrWhiteSpace(app.ExecutablePath) ? $"exe:{NormalizePath(app.ExecutablePath)}|{app.Arguments.Trim()}" :
                  $"title:{NormalizeTitle(app.Title)}";

        var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(raw.ToLowerInvariant()));
        return Convert.ToHexString(bytes[..10]).ToLowerInvariant();
    }

    private static List<string> GetMatchKeys(AppEntry app)
    {
        var keys = new List<string>();
        if (!string.IsNullOrWhiteSpace(app.AppUserModelId))
            keys.Add($"aumid:{app.AppUserModelId.Trim()}");
        if (!string.IsNullOrWhiteSpace(app.LaunchUri))
            keys.Add($"uri:{app.LaunchUri.Trim()}");
        if (!string.IsNullOrWhiteSpace(app.ExecutablePath))
        {
            var normPath = NormalizePath(app.ExecutablePath);
            if (!string.IsNullOrWhiteSpace(normPath))
                keys.Add($"exe:{normPath}|{app.Arguments.Trim()}");
            if (string.IsNullOrWhiteSpace(app.Arguments))
                keys.Add($"exe-base:{normPath}");
        }
        var normTitle = NormalizeTitle(app.Title);
        if (!string.IsNullOrWhiteSpace(normTitle))
            keys.Add($"title:{app.Category}:{normTitle}");
        return keys;
    }

    private static void MergeInto(AppEntry target, AppEntry incoming)
    {
        var targetPrio = SourcePriority.GetValueOrDefault(target.Source, 0);
        var incomingPrio = SourcePriority.GetValueOrDefault(incoming.Source, 0);

        if (incomingPrio > targetPrio)
        {
            target.Source = incoming.Source;
            if (!string.IsNullOrWhiteSpace(incoming.Title)) target.Title = incoming.Title;
            if (!string.IsNullOrWhiteSpace(incoming.LaunchUri)) target.LaunchUri = incoming.LaunchUri;
            if (!string.IsNullOrWhiteSpace(incoming.AppUserModelId)) target.AppUserModelId = incoming.AppUserModelId;
            if (!string.IsNullOrWhiteSpace(incoming.ExternalAppId)) target.ExternalAppId = incoming.ExternalAppId;
            if (incoming.Category == AppCategory.Game) target.Category = AppCategory.Game;
        }

        if (string.IsNullOrWhiteSpace(target.ExecutablePath) && !string.IsNullOrWhiteSpace(incoming.ExecutablePath))
            target.ExecutablePath = incoming.ExecutablePath;
        if (string.IsNullOrWhiteSpace(target.Arguments) && !string.IsNullOrWhiteSpace(incoming.Arguments))
            target.Arguments = incoming.Arguments;
        if (string.IsNullOrWhiteSpace(target.WorkingDirectory) && !string.IsNullOrWhiteSpace(incoming.WorkingDirectory))
            target.WorkingDirectory = incoming.WorkingDirectory;
        if (string.IsNullOrWhiteSpace(target.IconSourcePath) && !string.IsNullOrWhiteSpace(incoming.IconSourcePath))
        {
            target.IconSourcePath = incoming.IconSourcePath;
            target.IconIndex = incoming.IconIndex;
        }
        if (string.IsNullOrWhiteSpace(target.CoverCachePath) && !string.IsNullOrWhiteSpace(incoming.CoverCachePath))
            target.CoverCachePath = incoming.CoverCachePath;
        if (string.IsNullOrWhiteSpace(target.HeroCachePath) && !string.IsNullOrWhiteSpace(incoming.HeroCachePath))
            target.HeroCachePath = incoming.HeroCachePath;
    }

    private static string NormalizePath(string path)
    {
        try
        {
            return Environment.ExpandEnvironmentVariables(path).Trim().Trim('"').Replace('/', '\\').ToLowerInvariant();
        }
        catch
        {
            return path.Trim().ToLowerInvariant();
        }
    }

    private static string NormalizeTitle(string title)
    {
        var chars = title.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray();
        return new string(chars);
    }

    private static AppEntry CloneEntry(AppEntry s) => new()
    {
        Id = s.Id,
        Title = s.Title,
        CustomTitle = s.CustomTitle,
        ExecutablePath = s.ExecutablePath,
        Arguments = s.Arguments,
        WorkingDirectory = s.WorkingDirectory,
        IconSourcePath = s.IconSourcePath,
        IconIndex = s.IconIndex,
        IconCachePath = s.IconCachePath,
        CoverCachePath = s.CoverCachePath,
        CustomCoverPath = s.CustomCoverPath,
        HeroCachePath = s.HeroCachePath,
        AppUserModelId = s.AppUserModelId,
        LaunchUri = s.LaunchUri,
        ExternalAppId = s.ExternalAppId,
        Category = s.Category,
        Source = s.Source,
        IsPinned = s.IsPinned,
        IsFavorite = s.IsFavorite,
        IsHidden = s.IsHidden,
        SortOrder = s.SortOrder,
        LastLaunchedUtc = s.LastLaunchedUtc,
        DiscoveredUtc = s.DiscoveredUtc,
        LaunchCount = s.LaunchCount,
        PreferredMonitorDeviceName = s.PreferredMonitorDeviceName
    };
}
