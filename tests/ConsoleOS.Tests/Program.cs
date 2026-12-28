using System.Diagnostics;
using ConsoleOS.Core.Models;
using ConsoleOS.Core.Services;
using ConsoleOS.Windows.Discovery;
using ConsoleOS.Windows.Platform;
using ConsoleOS.Windows.Input;
using ConsoleOS.Windows.Icons;

namespace ConsoleOS.Tests;

internal static class Program
{
    private static int _passed;
    private static int _failed;

    public static async Task<int> Main()
    {
        Console.WriteLine("ConsoleOS Automated Test Suite");
        Console.WriteLine("==============================");

        await RunTest("Steam VDF & ACF Parsing", TestSteamParsing);
        await RunTest("Epic Manifest JSON Parsing", TestEpicParsing);
        await RunTest("Custom Folder Discovery", TestCustomFolderDiscovery);
        await RunTest("Duplicate App Merging", TestDeduplication);
        await RunTest("Settings & Profile Persistence + PBKDF2 PIN", TestSettingsAndProfiles);
        await RunTest("File Manager Operations & Error Reporting", TestFileOperations);
        await RunTest("Grid Navigation Boundaries", TestGridNavigation);
        await RunTest("Library & File Categorized Search", TestSearchService);
        await RunTest("Media Indexing & Localization", TestMediaAndLocalization);
        await RunTest("Sony USB and Bluetooth input reports", TestSonyReports);
        await RunTest("Real icon extraction and cache invalidation", TestIconCache);
        await RunTest("Live monitor discovery and fallback selection", TestDisplays);

        await RunTest("XInput battery level and unavailable state", TestBattery);
        Console.WriteLine();
        Console.WriteLine($"Summary: {_passed} passed, {_failed} failed.");
        return _failed == 0 ? 0 : 1;
    }

    private static Task TestBattery()
    {
        Assert(ControllerBattery.EstimatedPercent(1, 3) is null, "Wired Xbox must not report 100%");
        Assert(ControllerBattery.EstimatedPercent(0, 0) is null && ControllerBattery.EstimatedPercent(255, 3) is null, "Unknown/disconnected battery unavailable");
        Assert(ControllerBattery.EstimatedPercent(2, 0) == 0 && ControllerBattery.EstimatedPercent(3, 2) == 66 && ControllerBattery.EstimatedPercent(3, 3) == 100, "XInput battery estimate mapping");
        Assert(ControllerBattery.Format(new ControllerDeviceInfo { BatteryPercent = 66 }) == "~66%", "Estimate must be labelled");
        return Task.CompletedTask;
    }

    private static Task TestDisplays()
    {
        using var service = new DisplayService();
        var displays = service.GetMonitors();
        Assert(displays.Count > 0 && displays.Count(d => d.IsPrimary) == 1, "Expected one primary monitor");
        Assert(displays.All(d => d.BoundsWidth > 0 && d.BoundsHeight > 0 && d.DpiX > 0 && d.DpiY > 0), "Invalid monitor geometry or DPI");
        var primary = service.ResolveConsoleMonitor("__missing__");
        Assert(primary.IsPrimary, "Missing display must fall back to primary");
        var companion = service.ResolveCompanionMonitor(primary.DeviceName, primary);
        Assert(displays.Count == 1 ? companion is null : companion is not null && companion.DeviceName != primary.DeviceName, "Companion must use another display");
        foreach (var display in displays) Console.WriteLine($"  {display.DeviceName}: {display.BoundsWidth}x{display.BoundsHeight}, origin ({display.BoundsX},{display.BoundsY}), DPI {display.DpiX}x{display.DpiY}, primary={display.IsPrimary}");
        return Task.CompletedTask;
    }

    private static Task TestSonyReports()
    {
        var ds4 = new byte[64]; ds4[0] = 1; ds4[1] = 255; ds4[2] = 0; ds4[3] = ds4[4] = 128;
        ds4[5] = 0x21; ds4[6] = 0x21; ds4[7] = 1; ds4[8] = 255;
        var usb = SonyReportParser.Parse(ds4, ControllerKind.DualShock4, .2)!;
        Assert(usb.LeftStickX > .99 && usb.LeftStickY > .99, "DS4 axis conversion");
        Assert(usb.PressedButtons.IsSupersetOf(new[] { ControllerButton.South, ControllerButton.DPadUp, ControllerButton.DPadRight, ControllerButton.LeftShoulder, ControllerButton.Start, ControllerButton.Guide }), "DS4 button mapping");
        Assert(usb.LeftTrigger == 1, "DS4 trigger conversion");
        var bluetooth = new byte[78]; bluetooth[0] = 0x11; ds4.AsSpan(1, 9).CopyTo(bluetooth.AsSpan(3));
        Assert(SonyReportParser.Parse(bluetooth, ControllerKind.DualShock4, .2)!.PressedButtons.SetEquals(usb.PressedButtons), "DS4 Bluetooth mapping");
        var sense = new byte[64]; sense[0] = 1; sense[1] = sense[2] = sense[3] = sense[4] = 128;
        sense[6] = 255; sense[8] = 0x48; sense[9] = 0x82;
        var su = SonyReportParser.Parse(sense, ControllerKind.DualSense, .2)!;
        Assert(su.PressedButtons.SetEquals(new[] { ControllerButton.East, ControllerButton.RightShoulder, ControllerButton.RightStickClick }) && su.RightTrigger == 1, "DualSense USB mapping");
        var sb = new byte[78]; sb[0] = 0x31; sense.AsSpan(1, 10).CopyTo(sb.AsSpan(2));
        Assert(SonyReportParser.Parse(sb, ControllerKind.DualSense, .2)!.PressedButtons.SetEquals(su.PressedButtons), "DualSense Bluetooth mapping");
        Assert(SonyReportParser.Parse(new byte[] { 1, 0 }, ControllerKind.DualSense, .2) is null, "Reject truncated report");
        return Task.CompletedTask;
    }

    private static async Task TestIconCache()
    {
        var root = Path.Combine(Path.GetTempPath(), $"consoleos-icon-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            var source = Path.Combine(root, "source.ico");
            File.Copy(Path.Combine(AppContext.BaseDirectory, "ConsoleOS.ico"), source);
            var entry = new AppEntry { Id = "test_icon", Title = "Real icon", IconSourcePath = source };
            var log = new LoggingService(root);
            var cache = new IconCacheService(new SettingsService(log, root), log);
            var first = await cache.EnsureIconCachedAsync(entry);
            Assert(first is not null && File.Exists(first), "Extracted icon missing");
            using (var extracted = new System.Drawing.Bitmap(first!))
            using (var expected = new System.Drawing.Icon(source, 256, 256).ToBitmap())
            {
                Assert(extracted.Size == expected.Size && extracted.GetPixel(extracted.Width / 2, extracted.Height / 2).ToArgb() == expected.GetPixel(expected.Width / 2, expected.Height / 2).ToArgb(), "Real icon should match supplied resource");
            }
            File.SetLastWriteTimeUtc(source, DateTime.UtcNow.AddMinutes(1));
            var updated = await cache.EnsureIconCachedAsync(entry);
            Assert(updated != first && File.Exists(updated), "Changed icon source must invalidate cache");
        }
        finally { Directory.Delete(root, true); }
    }

    private static async Task RunTest(string name, Func<Task> body)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            await body();
            _passed++;
            Console.WriteLine($"[PASS] {name} ({sw.ElapsedMilliseconds} ms)");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine($"[FAIL] {name}: {ex.Message}");
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static Task TestSteamParsing()
    {
        const string vdf = """
        "libraryfolders"
        {
            "0" { "path" "C:\\Program Files (x86)\\Steam" }
            "1" { "path" "D:\\SteamLibrary" }
        }
        """;
        var libs = SteamDiscoveryProvider.ParseLibraryFoldersVdf(vdf);
        Assert(libs.Count == 2, $"Expected 2 library paths, got {libs.Count}");
        Assert(libs[1].Equals(@"D:\SteamLibrary", StringComparison.OrdinalIgnoreCase), "Second Steam path mismatch");

        const string acf = """
        "AppState"
        {
            "appid" "1245620"
            "name" "Sample Adventure"
            "installdir" "SampleAdventure"
        }
        """;
        var parsed = SteamDiscoveryProvider.ParseAppManifestAcf(acf);
        Assert(parsed is not null, "ACF parse returned null");
        Assert(parsed!.Value.AppId == "1245620", "AppId mismatch");
        Assert(parsed.Value.Name == "Sample Adventure", "Name mismatch");
        Assert(parsed.Value.InstallDir == "SampleAdventure", "InstallDir mismatch");
        return Task.CompletedTask;
    }

    private static Task TestEpicParsing()
    {
        const string json = """
        {
          "DisplayName": "Orbital Horizon",
          "InstallLocation": "C:\\NonExistentEpicTest\\Orbital",
          "LaunchExecutable": "Orbital.exe",
          "CatalogNamespace": "ns1",
          "CatalogItemId": "item2",
          "AppName": "OrbitalApp"
        }
        """;
        var app = EpicGamesDiscoveryProvider.ParseManifestItem(json);
        Assert(app is not null, "Epic manifest returned null");
        Assert(app!.Title == "Orbital Horizon", "Title mismatch");
        Assert(app.Source == AppSource.EpicGames, "Source mismatch");
        Assert(app.LaunchUri!.Contains("OrbitalApp"), "LaunchUri mismatch");
        return Task.CompletedTask;
    }

    private static async Task TestCustomFolderDiscovery()
    {
        var temp = Path.Combine(Path.GetTempPath(), $"consoleos-test-disc-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temp);
        try
        {
            var exe = Path.Combine(temp, "MyConsoleTool.exe");
            await File.WriteAllBytesAsync(exe, new byte[] { 0x4D, 0x5A });
            var provider = new CustomFolderDiscoveryProvider(() => new[] { temp }, Array.Empty<string>);
            var items = await provider.DiscoverAsync(CancellationToken.None);
            Assert(items.Count == 1, $"Expected 1 discovered exe, got {items.Count}");
            Assert(items[0].Title == "MyConsoleTool", "Discovered title mismatch");
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    private static Task TestDeduplication()
    {
        var candidates = new[]
        {
            new AppEntry
            {
                Title = "Starbound Demo",
                ExecutablePath = @"D:\Games\Starbound\starbound.exe",
                Source = AppSource.Desktop,
                Category = AppCategory.Application
            },
            new AppEntry
            {
                Title = "Starbound Demo",
                ExecutablePath = @"d:/Games/Starbound/starbound.exe",
                LaunchUri = "steam://rungameid/999001",
                WorkingDirectory = @"D:\Games\Starbound",
                Source = AppSource.Steam,
                Category = AppCategory.Game
            }
        };

        var merged = DeduplicationService.MergeDuplicates(candidates);
        Assert(merged.Count == 1, $"Expected 1 merged entry, got {merged.Count}");
        Assert(merged[0].Source == AppSource.Steam, "Higher priority Steam source should win");
        Assert(merged[0].Category == AppCategory.Game, "Game category should be preserved");
        Assert(merged[0].LaunchUri == "steam://rungameid/999001", "LaunchUri should be merged");
        return Task.CompletedTask;
    }

    private static Task TestSettingsAndProfiles()
    {
        var temp = Path.Combine(Path.GetTempPath(), $"consoleos-test-cfg-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temp);
        try
        {
            var logger = new LoggingService(temp);
            var settingsSvc = new SettingsService(logger, temp);
            var settings = settingsSvc.LoadSettings();
            settings.MonitorMode = MonitorMode.ExtendedCompanion;
            settings.CustomScanFolders.Add(@"D:\CustomGames");
            settingsSvc.SaveSettings(settings);

            var reloaded = settingsSvc.LoadSettings();
            Assert(reloaded.MonitorMode == MonitorMode.ExtendedCompanion, "MonitorMode did not persist");
            Assert(reloaded.CustomScanFolders.Contains(@"D:\CustomGames"), "CustomScanFolders did not persist");

            var profiles = new ProfileService(settingsSvc);
            var p1 = profiles.CreateProfile("Kerem", "orbit", "#2F80FF", "2468");
            var p2 = profiles.CreateProfile("Guest", "nova", "#00B4D8");
            Assert(profiles.Profiles.Count == 2, "Expected 2 profiles");
            Assert(!profiles.ActivateProfile(p1.Id, "0000"), "Wrong PIN must fail");
            Assert(profiles.ActivateProfile(p1.Id, "2468"), "Correct PIN must succeed");
            Assert(profiles.TogglePinned( "app_1"), "First pin toggle should return true");
            Assert(!profiles.TogglePinned("app_1"), "Second pin toggle should unpin");
            Assert(profiles.DeleteProfile(p2.Id), "Should delete second profile");
            Assert(!profiles.DeleteProfile(p1.Id), "Should refuse deleting last remaining profile");
        }
        finally
        {
            Directory.Delete(temp, true);
        }
        return Task.CompletedTask;
    }

    private static async Task TestFileOperations()
    {
        var temp = Path.Combine(Path.GetTempPath(), $"consoleos-test-files-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temp);
        try
        {
            var fm = new FileManagerService();
            var (okDir, errDir) = fm.CreateDirectory(temp, "SubA");
            Assert(okDir && errDir is null, $"CreateDirectory failed: {errDir}");

            var fileA = Path.Combine(temp, "SubA", "hello.txt");
            await File.WriteAllTextAsync(fileA, "ConsoleOS test payload");

            var (okDirB, _) = fm.CreateDirectory(temp, "SubB");
            Assert(okDirB, "CreateDirectory SubB failed");

            var (okCopy, errCopy) = await fm.CopyItemsAsync(new[] { fileA }, Path.Combine(temp, "SubB"));
            Assert(okCopy && errCopy is null, $"Copy failed: {errCopy}");
            Assert(File.Exists(Path.Combine(temp, "SubB", "hello.txt")), "Copied file missing");

            var (okRen, errRen) = fm.RenameItem(Path.Combine(temp, "SubB", "hello.txt"), "renamed.txt");
            Assert(okRen && errRen is null, $"Rename failed: {errRen}");
            Assert(File.Exists(Path.Combine(temp, "SubB", "renamed.txt")), "Renamed file missing");

            var found = await fm.SearchDirectoryAsync(temp, "renamed");
            Assert(found.Count == 1 && found[0].Name == "renamed.txt", "Async file search mismatch");

            var (_, missingErr) = await fm.ListDirectoryAsync(Path.Combine(temp, "DoesNotExist"));
            Assert(!string.IsNullOrWhiteSpace(missingErr), "Missing folder should report clear error");
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    private static Task TestGridNavigation()
    {
        Assert(GridNavigationHelper.MoveIndexInGrid(0, 10, 4, GridNavigationHelper.MoveDirection.Right) == 1, "Right failed");
        Assert(GridNavigationHelper.MoveIndexInGrid(0, 10, 4, GridNavigationHelper.MoveDirection.Left) == 0, "Left boundary failed");
        Assert(GridNavigationHelper.MoveIndexInGrid(1, 10, 4, GridNavigationHelper.MoveDirection.Down) == 5, "Down failed");
        Assert(GridNavigationHelper.MoveIndexInGrid(5, 10, 4, GridNavigationHelper.MoveDirection.Up) == 1, "Up failed");
        Assert(GridNavigationHelper.MoveIndexInGrid(8, 10, 4, GridNavigationHelper.MoveDirection.Down) == 8, "Bottom clamp failed");
        Assert(GridNavigationHelper.MoveIndexInGrid(0, 0, 4, GridNavigationHelper.MoveDirection.Down) == -1, "Empty grid failed");
        return Task.CompletedTask;
    }

    private static async Task TestSearchService()
    {
        var temp = Path.Combine(Path.GetTempPath(), $"consoleos-test-search-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temp);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(temp, "QuarterlyNotes.txt"), "notes");
            var apps = new List<AppEntry>
            {
                new() { Id = "1", Title = "Cyber Odyssey", Category = AppCategory.Game, Source = AppSource.Steam, IsPinned = true },
                new() { Id = "2", Title = "Audio Studio", Category = AppCategory.Application, Source = AppSource.StartMenu }
            };

            var search = new SearchService();
            var res = await search.SearchAsync("odyssey", apps, new[] { temp }, "tr-TR");
            Assert(res.Any(r => r.Category == SearchCategory.Pinned && r.Title == "Cyber Odyssey"), "Pinned game not found in search");

            var fileRes = await search.SearchAsync("Quarterly", apps, new[] { temp }, "en-US");
            Assert(fileRes.Any(r => r.Category == SearchCategory.File && r.Title == "QuarterlyNotes.txt"), "Indexed file not found in search");

            var setRes = await search.SearchAsync("Monitör", apps, Array.Empty<string>(), "tr-TR");
            Assert(setRes.Any(r => r.Category == SearchCategory.Setting), "Localized setting search failed");
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    private static async Task TestMediaAndLocalization()
    {
        var loc = new LocalizationService();
        Assert(loc.T("Nav.Home") == "Ana Ekran", "Default Turkish localization failed");
        loc.CurrentLanguage = "en-US";
        Assert(loc.T("Nav.Home") == "Home", "English localization switch failed");

        var temp = Path.Combine(Path.GetTempPath(), $"consoleos-test-media-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temp);
        try
        {
            await File.WriteAllBytesAsync(Path.Combine(temp, "cover.jpg"), new byte[] { 1, 2, 3 });
            await File.WriteAllBytesAsync(Path.Combine(temp, "track.mp3"), new byte[] { 1, 2, 3 });
            await File.WriteAllBytesAsync(Path.Combine(temp, "clip.mp4"), new byte[] { 1, 2, 3 });

            var media = new MediaLibraryService();
            var scanned = await media.ScanFoldersAsync(new[] { temp });
            Assert(scanned.Count == 3, $"Expected 3 media files, got {scanned.Count}");
            Assert(scanned.Any(m => m.Kind == MediaKind.Audio && m.ThumbnailPath!.EndsWith("cover.jpg")), "Folder cover art should attach to audio track");
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }
}



