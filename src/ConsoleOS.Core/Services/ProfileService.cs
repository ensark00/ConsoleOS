using ConsoleOS.Core.Models;

namespace ConsoleOS.Core.Services;

public sealed class ProfileService
{
    private readonly SettingsService _settingsService;
    private readonly List<UserProfile> _profiles;

    public event EventHandler<UserProfile>? ActiveProfileChanged;

    public ProfileService(SettingsService settingsService)
    {
        _settingsService = settingsService;
        _profiles = _settingsService.LoadProfiles();
    }

    public IReadOnlyList<UserProfile> Profiles => _profiles;
    public UserProfile? ActiveProfile { get; private set; }

    public bool HasAnyProfile => _profiles.Count > 0;

    public UserProfile CreateProfile(string username, string avatarId, string accentColorHex, string? pin = null)
    {
        var profile = new UserProfile
        {
            Username = string.IsNullOrWhiteSpace(username) ? $"Player {_profiles.Count + 1}" : username.Trim(),
            AvatarId = string.IsNullOrWhiteSpace(avatarId) ? "orbit" : avatarId,
            AccentColorHex = string.IsNullOrWhiteSpace(accentColorHex) ? "#2F80FF" : accentColorHex,
            CreatedUtc = DateTime.UtcNow,
            LastUsedUtc = DateTime.UtcNow
        };
        profile.Ui.AccentColorHex = profile.AccentColorHex;

        if (!string.IsNullOrWhiteSpace(pin))
        {
            var (hash, salt) = SecurityHelper.HashPin(pin);
            profile.PinHash = hash;
            profile.PinSalt = salt;
        }

        _profiles.Add(profile);
        _settingsService.SaveProfiles(_profiles);
        return profile;
    }

    public bool ActivateProfile(string profileId, string? pinAttempt = null)
    {
        var profile = _profiles.FirstOrDefault(p => p.Id == profileId);
        if (profile is null)
            return false;

        if (profile.HasPin && !SecurityHelper.VerifyPin(pinAttempt ?? string.Empty, profile.PinHash, profile.PinSalt))
            return false;

        profile.LastUsedUtc = DateTime.UtcNow;
        ActiveProfile = profile;
        _settingsService.SaveProfiles(_profiles);
        ActiveProfileChanged?.Invoke(this, profile);
        return true;
    }

    public void UpdateProfile(UserProfile profile)
    {
        var index = _profiles.FindIndex(p => p.Id == profile.Id);
        if (index >= 0)
        {
            _profiles[index] = profile;
            _settingsService.SaveProfiles(_profiles);
            if (ActiveProfile?.Id == profile.Id)
                ActiveProfile = profile;
        }
    }

    public bool DeleteProfile(string profileId)
    {
        if (_profiles.Count <= 1)
            return false;

        var removed = _profiles.RemoveAll(p => p.Id == profileId) > 0;
        if (removed)
        {
            _settingsService.SaveProfiles(_profiles);
            if (ActiveProfile?.Id == profileId)
            {
                ActiveProfile = _profiles[0];
                ActiveProfileChanged?.Invoke(this, ActiveProfile);
            }
        }
        return removed;
    }

    public void SetProfilePin(UserProfile profile, string? newPin)
    {
        if (string.IsNullOrWhiteSpace(newPin))
        {
            profile.PinHash = null;
            profile.PinSalt = null;
        }
        else
        {
            var (hash, salt) = SecurityHelper.HashPin(newPin);
            profile.PinHash = hash;
            profile.PinSalt = salt;
        }
        UpdateProfile(profile);
    }

    public void RecordLaunch(string appId)
    {
        if (ActiveProfile is null) return;
        ActiveProfile.RecentAppIds.RemoveAll(id => string.Equals(id, appId, StringComparison.OrdinalIgnoreCase));
        ActiveProfile.RecentAppIds.Insert(0, appId);
        if (ActiveProfile.RecentAppIds.Count > 24)
            ActiveProfile.RecentAppIds.RemoveRange(24, ActiveProfile.RecentAppIds.Count - 24);
        UpdateProfile(ActiveProfile);
    }

    public bool TogglePinned(string appId)
    {
        if (ActiveProfile is null) return false;
        if (ActiveProfile.PinnedAppIds.RemoveAll(id => string.Equals(id, appId, StringComparison.OrdinalIgnoreCase)) > 0)
        {
            UpdateProfile(ActiveProfile);
            return false;
        }
        ActiveProfile.PinnedAppIds.Insert(0, appId);
        UpdateProfile(ActiveProfile);
        return true;
    }

    public bool ToggleFavorite(string appId)
    {
        if (ActiveProfile is null) return false;
        if (ActiveProfile.FavoriteAppIds.RemoveAll(id => string.Equals(id, appId, StringComparison.OrdinalIgnoreCase)) > 0)
        {
            UpdateProfile(ActiveProfile);
            return false;
        }
        ActiveProfile.FavoriteAppIds.Insert(0, appId);
        UpdateProfile(ActiveProfile);
        return true;
    }
}
