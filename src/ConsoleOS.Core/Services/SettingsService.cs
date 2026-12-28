using System.Text.Json;
using System.Text.Json.Serialization;
using ConsoleOS.Core.Models;

namespace ConsoleOS.Core.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        PropertyNameCaseInsensitive = true
    };

    private readonly string _dataRoot;
    private readonly string _settingsPath;
    private readonly string _profilesPath;
    private readonly string _libraryCachePath;
    private readonly LoggingService _logger;
    private readonly object _sync = new();

    public SettingsService(LoggingService logger, string? dataRoot = null)
    {
        _logger = logger;
        _dataRoot = dataRoot ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ConsoleOS");
        Directory.CreateDirectory(_dataRoot);
        Directory.CreateDirectory(Path.Combine(_dataRoot, "cache", "icons"));
        Directory.CreateDirectory(Path.Combine(_dataRoot, "cache", "covers"));
        Directory.CreateDirectory(Path.Combine(_dataRoot, "profiles"));

        _settingsPath = Path.Combine(_dataRoot, "settings.json");
        _profilesPath = Path.Combine(_dataRoot, "profiles", "profiles.json");
        _libraryCachePath = Path.Combine(_dataRoot, "cache", "library.json");
    }

    public string DataRoot => _dataRoot;
    public string IconCacheDirectory => Path.Combine(_dataRoot, "cache", "icons");
    public string CoverCacheDirectory => Path.Combine(_dataRoot, "cache", "covers");

    public ConsoleSettings LoadSettings()
    {
        lock (_sync)
        {
            try
            {
                if (!File.Exists(_settingsPath))
                {
                    var defaults = CreateDefaultSettings();
                    SaveSettings(defaults);
                    return defaults;
                }

                var json = File.ReadAllText(_settingsPath);
                return JsonSerializer.Deserialize<ConsoleSettings>(json, JsonOptions) ?? CreateDefaultSettings();
            }
            catch (Exception ex)
            {
                _logger.Error("SettingsService", "Failed to load settings. Using defaults.", ex);
                return CreateDefaultSettings();
            }
        }
    }

    public void SaveSettings(ConsoleSettings settings)
    {
        lock (_sync)
        {
            try
            {
                var json = JsonSerializer.Serialize(settings, JsonOptions);
                File.WriteAllText(_settingsPath, json);
            }
            catch (Exception ex)
            {
                _logger.Error("SettingsService", "Failed to save settings.", ex);
            }
        }
    }

    public List<UserProfile> LoadProfiles()
    {
        lock (_sync)
        {
            try
            {
                if (!File.Exists(_profilesPath))
                    return new List<UserProfile>();

                var json = File.ReadAllText(_profilesPath);
                return JsonSerializer.Deserialize<List<UserProfile>>(json, JsonOptions) ?? new List<UserProfile>();
            }
            catch (Exception ex)
            {
                _logger.Error("SettingsService", "Failed to load profiles.", ex);
                return new List<UserProfile>();
            }
        }
    }

    public void SaveProfiles(IReadOnlyList<UserProfile> profiles)
    {
        lock (_sync)
        {
            try
            {
                var json = JsonSerializer.Serialize(profiles, JsonOptions);
                File.WriteAllText(_profilesPath, json);
            }
            catch (Exception ex)
            {
                _logger.Error("SettingsService", "Failed to save profiles.", ex);
            }
        }
    }

    public List<AppEntry> LoadLibraryCache()
    {
        lock (_sync)
        {
            try
            {
                if (!File.Exists(_libraryCachePath))
                    return new List<AppEntry>();

                var json = File.ReadAllText(_libraryCachePath);
                return JsonSerializer.Deserialize<List<AppEntry>>(json, JsonOptions) ?? new List<AppEntry>();
            }
            catch (Exception ex)
            {
                _logger.Error("SettingsService", "Failed to load library cache.", ex);
                return new List<AppEntry>();
            }
        }
    }

    public void SaveLibraryCache(IReadOnlyList<AppEntry> apps)
    {
        lock (_sync)
        {
            try
            {
                var json = JsonSerializer.Serialize(apps, JsonOptions);
                File.WriteAllText(_libraryCachePath, json);
            }
            catch (Exception ex)
            {
                _logger.Error("SettingsService", "Failed to save library cache.", ex);
            }
        }
    }

    private static ConsoleSettings CreateDefaultSettings()
    {
        var settings = new ConsoleSettings();
        var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var pics = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        var vids = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
        var music = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
        foreach (var dir in new[] { pics, vids, music })
        {
            if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
                settings.MediaFolders.Add(dir);
        }
        if (!string.IsNullOrWhiteSpace(docs) && Directory.Exists(docs))
            settings.IndexedSearchFolders.Add(docs);

        return settings;
    }
}
