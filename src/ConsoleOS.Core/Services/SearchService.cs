using ConsoleOS.Core.Models;

namespace ConsoleOS.Core.Services;

public sealed class SearchService
{
    public sealed record SettingSearchItem(string Key, string TitleTr, string TitleEn, string Section);

    private static readonly List<SettingSearchItem> BuiltInSettings = new()
    {
        new("Appearance.Theme", "Tema ve Vurgu Rengi", "Theme and Accent Color", "Appearance"),
        new("Appearance.Scale", "Arayüz Ölçeği ve Kart Boyutu", "UI Scale and Card Size", "Appearance"),
        new("Appearance.Motion", "Animasyon Yoğunluğu ve Hareket Azaltma", "Animation Intensity & Reduced Motion", "Appearance"),
        new("Display.Mode", "Çoklu Monitör Çalışma Modu", "Multi-Monitor Mode", "Display"),
        new("Controller.Mapping", "Kontrolcü Tuş Eşleştirme", "Controller Button Mapping", "Controller"),
        new("Controller.Deadzone", "Analog Deadzone ve Titreşim", "Analog Deadzone & Vibration", "Controller"),
        new("Controller.Test", "Kontrolcü Test Aracı", "Controller Input Tester", "Controller"),
        new("Startup.Mode", "Açılış Animasyonu ve Otomatik Başlatma", "Boot Animation & Auto-Start", "Startup"),
        new("Startup.Profile", "Profil Başlangıç Davranışı", "Profile Startup Behavior", "Startup"),
        new("Library.Scan", "Kütüphane Tarama ve Klasörler", "Library Scan & Folders", "Library"),
        new("Library.Hidden", "Gizlenen Uygulamalar", "Hidden Applications", "Library"),
        new("System.Audio", "Ses Çıkış Aygıtı ve Seviyesi", "Audio Output Device & Volume", "System"),
        new("System.Network", "Ağ Durumu", "Network Status", "System"),
        new("System.Logs", "Hata ve Sistem Kayıtları", "Error & System Logs", "System")
    };

    public async Task<IReadOnlyList<SearchResultItem>> SearchAsync(
        string query,
        IReadOnlyList<AppEntry> apps,
        IReadOnlyList<string> indexedFolders,
        string language,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
            return Array.Empty<SearchResultItem>();

        var q = query.Trim();
        var results = new List<SearchResultItem>();

        foreach (var app in apps)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (app.IsHidden) continue;

            var score = ScoreMatch(app.DisplayTitle, q);
            if (score <= 0)
                score = ScoreMatch(app.Source.ToString(), q) * 0.5;

            if (score > 0)
            {
                var cat = app.IsPinned ? SearchCategory.Pinned :
                          app.Category == AppCategory.Game ? SearchCategory.Game :
                          SearchCategory.Application;
                results.Add(new SearchResultItem
                {
                    Category = cat,
                    Title = app.DisplayTitle,
                    Subtitle = $"{app.Source} • {(app.LastLaunchedUtc.HasValue ? app.LastLaunchedUtc.Value.ToLocalTime().ToString("g") : app.ExecutablePath)}",
                    TargetId = app.Id,
                    IconPath = app.EffectiveCoverPath,
                    Score = score + (app.IsPinned ? 15 : 0)
                });
            }
        }

        var isTr = language.StartsWith("tr", StringComparison.OrdinalIgnoreCase);
        foreach (var setting in BuiltInSettings)
        {
            var title = isTr ? setting.TitleTr : setting.TitleEn;
            var score = Math.Max(ScoreMatch(title, q), ScoreMatch(setting.Section, q) * 0.6);
            if (score > 0)
            {
                results.Add(new SearchResultItem
                {
                    Category = SearchCategory.Setting,
                    Title = title,
                    Subtitle = setting.Section,
                    TargetId = setting.Key,
                    Score = score
                });
            }
        }

        if (q.Length >= 2 && indexedFolders.Count > 0)
        {
            var fileResults = await Task.Run(() => SearchFiles(q, indexedFolders, cancellationToken), cancellationToken);
            results.AddRange(fileResults);
        }

        return results
            .OrderByDescending(r => r.Score)
            .ThenBy(r => r.Title, StringComparer.OrdinalIgnoreCase)
            .Take(80)
            .ToList();
    }

    private static List<SearchResultItem> SearchFiles(string query, IReadOnlyList<string> folders, CancellationToken ct)
    {
        var list = new List<SearchResultItem>();
        const int maxTotal = 30;

        foreach (var folder in folders)
        {
            if (ct.IsCancellationRequested || list.Count >= maxTotal) break;
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) continue;

            try
            {
                var options = new EnumerationOptions
                {
                    IgnoreInaccessible = true,
                    RecurseSubdirectories = true,
                    MaxRecursionDepth = 3
                };

                foreach (var path in Directory.EnumerateFileSystemEntries(folder, "*", options))
                {
                    if (ct.IsCancellationRequested || list.Count >= maxTotal) break;
                    var name = Path.GetFileName(path);
                    var score = ScoreMatch(name, query);
                    if (score > 0)
                    {
                        list.Add(new SearchResultItem
                        {
                            Category = SearchCategory.File,
                            Title = name,
                            Subtitle = path,
                            TargetId = path,
                            Score = score * 0.85
                        });
                    }
                }
            }
            catch
            {
                // Ignore inaccessible roots safely during background indexing.
            }
        }
        return list;
    }

    public static double ScoreMatch(string candidate, string query)
    {
        if (string.IsNullOrWhiteSpace(candidate) || string.IsNullOrWhiteSpace(query))
            return 0;

        if (candidate.Equals(query, StringComparison.OrdinalIgnoreCase))
            return 100;
        if (candidate.StartsWith(query, StringComparison.OrdinalIgnoreCase))
            return 85;
        if (candidate.Contains(query, StringComparison.OrdinalIgnoreCase))
            return 65;

        // Simple subsequence fuzzy match for controller typing speed
        int qi = 0;
        for (int ci = 0; ci < candidate.Length && qi < query.Length; ci++)
        {
            if (char.ToLowerInvariant(candidate[ci]) == char.ToLowerInvariant(query[qi]))
                qi++;
        }
        return qi == query.Length ? 35 : 0;
    }
}
