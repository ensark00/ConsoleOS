namespace ConsoleOS.Core.Services;

public sealed class LocalizationService
{
    private string _language = "tr-TR";
    public event EventHandler? LanguageChanged;

    public string CurrentLanguage
    {
        get => _language;
        set
        {
            var normalized = value.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "en-US" : "tr-TR";
            if (_language != normalized)
            {
                _language = normalized;
                LanguageChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public string T(string key)
    {
        var isEn = _language.StartsWith("en", StringComparison.OrdinalIgnoreCase);
        if (Strings.TryGetValue(key, out var pair))
            return isEn ? pair.En : pair.Tr;
        return key;
    }

    private static readonly Dictionary<string, (string Tr, string En)> Strings = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Nav.Home"] = ("Ana Ekran", "Home"),
        ["Nav.Games"] = ("Oyunlar", "Games"),
        ["Nav.Apps"] = ("Uygulamalar", "Apps"),
        ["Nav.Files"] = ("Dosyalar", "Files"),
        ["Nav.Media"] = ("Medya", "Media"),
        ["Nav.Settings"] = ("Ayarlar", "Settings"),
        ["Nav.Search"] = ("Ara", "Search"),
        ["Nav.QuickPanel"] = ("Kontrol Merkezi", "Control Center"),

        ["Home.Continue"] = ("Devam Et & Son Kullanılanlar", "Continue & Recent"),
        ["Home.Pinned"] = ("Sabitlenenler", "Pinned"),
        ["Home.Favorites"] = ("Favoriler", "Favorites"),
        ["Home.New"] = ("Yeni Yüklenenler", "Newly Discovered"),
        ["Home.All"] = ("Tüm Kütüphane", "All Library"),
        ["Home.NoRecent"] = ("Henüz başlatılmış bir oyun veya uygulama yok. Aşağıdaki kütüphaneden başlatın.", "No recently launched games or apps yet. Launch one from your library below."),
        ["Home.Launch"] = ("Başlat", "Launch"),
        ["Home.ReturnToApp"] = ("Uygulamaya Dön", "Return to App"),
        ["Home.Pin"] = ("Sabitle", "Pin"),
        ["Home.Unpin"] = ("Sabitlemeyi Kaldır", "Unpin"),
        ["Home.Favorite"] = ("Favori", "Favorite"),
        ["Home.Details"] = ("Ayrıntılar", "Details"),
        ["Home.OpenThisScreen"] = ("Bu Ekranda Aç", "Open on This Screen"),
        ["Home.OpenOtherScreen"] = ("Diğer Ekranda Aç", "Open on Other Screen"),
        ["Home.SetDefaultScreen"] = ("Varsayılan Ekranı Ayarla", "Set Default Screen"),
        ["Home.LastUsed"] = ("Son kullanım", "Last used"),
        ["Home.NeverUsed"] = ("Henüz başlatılmadı", "Not launched yet"),

        ["Profile.SelectTitle"] = ("Profil Seç", "Select Profile"),
        ["Profile.CreateTitle"] = ("ConsoleOS Profili Oluştur", "Create ConsoleOS Profile"),
        ["Profile.CreateNew"] = ("Yeni Profil", "New Profile"),
        ["Profile.Username"] = ("Kullanıcı Adı", "Username"),
        ["Profile.Avatar"] = ("Avatar Seçimi", "Choose Avatar"),
        ["Profile.Accent"] = ("Tema Rengi", "Theme Accent"),
        ["Profile.PinOptional"] = ("İsteğe Bağlı Profil PIN'i", "Optional Profile PIN"),
        ["Profile.PinNotice"] = ("Not: Profil PIN'i yalnızca ConsoleOS profil geçişini korur; Windows oturum güvenliğinin yerine geçmez.", "Note: Profile PIN only guards ConsoleOS profile switching and does not replace Windows sign-in security."),
        ["Profile.EnterPin"] = ("PIN Girin", "Enter PIN"),
        ["Profile.WrongPin"] = ("Hatalı PIN. Tekrar deneyin.", "Incorrect PIN. Try again."),
        ["Profile.Continue"] = ("Devam Et", "Continue"),

        ["Boot.Initializing"] = ("Sistem hazırlanıyor...", "Preparing console environment..."),
        ["Boot.SkipHint"] = ("Atlamak için A / Cross / Space tuşuna basın", "Press A / Cross / Space to skip"),

        ["Quick.Title"] = ("Konsol Kontrol Merkezi", "Console Control Center"),
        ["Quick.Home"] = ("Ana Ekrana Dön", "Return Home"),
        ["Quick.SwitchProfile"] = ("Profil Değiştir", "Switch Profile"),
        ["Quick.RunningApps"] = ("Açık Uygulamalar", "Running Apps"),
        ["Quick.Recent"] = ("Son Kullanılanlar", "Recent"),
        ["Quick.Volume"] = ("Ses Seviyesi", "Master Volume"),
        ["Quick.OutputDevice"] = ("Ses Çıkış Aygıtı", "Audio Output Device"),
        ["Quick.Mic"] = ("Mikrofon", "Microphone"),
        ["Quick.Network"] = ("Ağ Durumu", "Network"),
        ["Quick.Controller"] = ("Kontrolcü", "Controller"),
        ["Quick.VirtualMouse"] = ("Sanal Fare Modu", "Virtual Mouse Mode"),
        ["Quick.ScreenSelect"] = ("Konsol Ekranı", "Console Display"),
        ["Quick.CompanionToggle"] = ("İkinci Ekran Paneli", "Companion Panel"),
        ["Quick.Screenshot"] = ("Ekran Görüntüsü Al", "Take Screenshot"),
        ["Quick.Dnd"] = ("Rahatsız Etme", "Do Not Disturb"),
        ["Quick.Desktop"] = ("Masaüstüne Geç", "Switch to Desktop"),
        ["Quick.Power"] = ("Güç Seçenekleri", "Power Options"),
        ["Quick.Sleep"] = ("Uyku", "Sleep"),
        ["Quick.Restart"] = ("Yeniden Başlat", "Restart"),
        ["Quick.Shutdown"] = ("Bilgisayarı Kapat", "Shut Down"),
        ["Quick.OverlayNote"] = ("Not: Özel tam ekran (Exclusive Fullscreen) oyunlarda Windows güvenlik ve grafik sürücüsü nedeniyle üst katman görünmeyebilir; çerçevesiz tam ekran (Borderless) önerilir.", "Note: Exclusive Fullscreen games may prevent non-system overlays from appearing on top; Borderless Windowed mode is recommended."),

        ["Files.Empty"] = ("Bu klasör boş.", "This folder is empty."),
        ["Files.SearchPlaceholder"] = ("Klasörde ara...", "Search in folder..."),
        ["Files.NewFolder"] = ("Yeni Klasör", "New Folder"),
        ["Files.Copy"] = ("Kopyala", "Copy"),
        ["Files.Move"] = ("Taşı", "Move"),
        ["Files.PasteHere"] = ("Buraya Yapıştır", "Paste Here"),
        ["Files.Rename"] = ("Yeniden Adlandır", "Rename"),
        ["Files.Delete"] = ("Geri Dönüşüm Kutusuna Taşı", "Move to Recycle Bin"),
        ["Files.Open"] = ("Aç", "Open"),
        ["Files.PinFolder"] = ("Klasörü Sabitle", "Pin Folder"),

        ["Media.SupportedFormats"] = ("Desteklenen formatlar: Fotoğraf (.png, .jpg, .jpeg, .bmp, .webp, .gif) • Video (.mp4, .mkv, .wmv, .avi, .mov) • Müzik (.mp3, .wav, .flac, .aac, .m4a, .ogg, .wma)", "Supported formats: Photos (.png, .jpg, .jpeg, .bmp, .webp, .gif) • Video (.mp4, .mkv, .wmv, .avi, .mov) • Audio (.mp3, .wav, .flac, .aac, .m4a, .ogg, .wma)"),
        ["Media.Empty"] = ("Medya klasörlerinde dosya bulunamadı. Klasör ekleyin.", "No media files found in configured folders. Add a folder."),

        ["Controller.Disconnected"] = ("Kontrolcü bağlantısı kesildi", "Controller disconnected"),
        ["Controller.Connected"] = ("Kontrolcü bağlandı", "Controller connected"),

        ["Common.Confirm"] = ("Onayla", "Confirm"),
        ["Common.Cancel"] = ("İptal", "Cancel"),
        ["Common.Close"] = ("Kapat", "Close"),
        ["Common.Save"] = ("Kaydet", "Save"),
        ["Common.Rescan"] = ("Yeniden Tara", "Rescan"),
        ["Common.Loading"] = ("Yükleniyor...", "Loading...")
    };
}
