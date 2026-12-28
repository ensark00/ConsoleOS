# ConsoleOS

[English Documentation (README.md)](README.md)

**ConsoleOS**, **C# / .NET 8 ve WPF** ile geliştirilmiş açık kaynaklı, kontrolcü odaklı, çift monitör destekli bir Windows konsol arayüzü ve çalışma ortamıdır. Windows sistem kabuğunu (`explorer.exe`) veya güvenlik mekanizmalarını değiştirmeden, bilgisayarınızı büyük ekranda ve günlük kullanımda akıcı bir konsol deneyimine dönüştürür.

---

## Temel Özellikler

- **Özgün Görsel ve Ses Kimliği**: Özgün geometrik ConsoleOS amblemi, GPU hızlandırmalı ~3.4 saniyelik parçacık açılış animasyonu (`Full`, `Fast`, `None` ve atlanabilir) ve sentezlenmiş özgün PCM açılış sesi.
- **Yerel Profil Sistemi**: Büyük avatar kartları, profile özel vurgu rengi, sabitlenenler, favoriler, son kullanılanlar, kontrolcü/arayüz tercihleri, isteğe bağlı PBKDF2-SHA256 Profil PIN'i (Windows oturum güvenliğinin yerine geçmediği açıkça belirtilir).
- **Çift ve Çoklu Monitör Modları**:
  - **Konsol Modu**: Seçili monitör tam ekran ConsoleOS olur; diğer monitörler normal masaüstü olarak kalır.
  - **Genişletilmiş Konsol Modu**: İkinci monitörde canlı CPU/RAM/Pil/Ağ telemetrisi, medya kontrolleri, açık uygulamalar, erişilebilir Steam indirme durumları ve sabitlenen içerikleri gösteren **Companion Paneli** açılır.
  - **Çok Ekranlı Çalışma Modu**: Her kart menüsünde *Bu Ekranda Aç*, *Diğer Ekranda Aç* ve *Varsayılan Ekranı Ayarla* seçenekleri; monitör çıkarıldığında görünür ekrana otomatik taşınma ve PerMonitorV2 DPI ölçeklendirme.
- **Otomatik Uygulama ve Oyun Keşfi**: Steam (`libraryfolders.vdf` / `appmanifest_*.acf`), Epic Games (`Manifests\*.item`), GOG, Xbox (`MicrosoftGame.Config`), Microsoft Store / MSIX (`PackageManager`), Başlat Menüsü ve Masaüstü `.lnk`/`.url`, kurulu Win32 uygulamaları, özel klasörler ve manuel `.exe` desteği; yinelenen kayıt birleştirme ve yüksek çözünürlüklü ikon/kapak önbellekleme.
- **Tam Kontrolcü Desteği ve Sanal Fare**: XInput (Xbox) + Raw Input/HID (Sony DualSense / DualShock 4) algılama, dinamik tuş simgeleri (`A/B/X/Y` veya `Cross/Circle/Square/Triangle`), deadzone/titreşim ayarları, oyun açıkken giriş çakışmasını önleme, **Sanal Fare Modu** ve **Sanal Ekran Klavyesi**.
- **Hızlı Kontrol Merkezi (`F12` / global `Ctrl+Shift+Space` / `LB+RB+Start`)**: Açık uygulamalar görev yöneticisi (Geç, Simge Durumuna Küçült, Büyüt, Kapat), Core Audio ses seviyesi ve çıkış aygıtı seçimi, mikrofon kapatma, medya kontrolleri, ekran seçimi, ekran görüntüsü alma, Rahatsız Etme modu, Masaüstüne Geçiş ve onaylı Uyku/Yeniden Başlat/Kapat seçenekleri.
- **Dosya Yöneticisi, Medya Merkezi ve Küresel Arama**: Bilinen klasörler, diskler, sabitlenen klasörler, arayüzü kilitlemeyen arama, kopyala/taşı/adlandır/yeni klasör, onaylı Geri Dönüşüm Kutusu silme, çoklu seçim, fotoğraf galerisi, video/müzik oynatıcı ve kategorize edilmiş hızlı arama.
- **Çift Dil Desteği**: Canlı **Türkçe (`tr-TR`)** ve **İngilizce (`en-US`)** dil geçişi.

---

## Bilinen Windows Sınırlamaları

- **Özel Tam Ekran (Exclusive Fullscreen) Oyunlar**: DXGI özel tam ekran modunda Windows sistem dışı üst katmanların görünmesini engelleyebilir. Hızlı Kontrol Merkezi'nin oyun üzerinde görünmesi için oyunlarda **Çerçevesiz Tam Ekran (Borderless Windowed)** önerilir.
- **Ses Çıkış Aygıtı Değiştirme**: Varsayılan çıkış aygıtını programatik değiştirmek COM `IPolicyConfig` arayüzüne dayanır; belirli Windows yapılarında engellenirse ConsoleOS güvenli biçimde `ms-settings:sound` penceresini açar.
- **DualSense / DualShock 4**: Standart USB ve Bluetooth giriş raporları doğrudan işlenir. Fiziksel kontrolcülerle doğrulama gereklidir. Titreşim XInput üzerinden desteklenir.

---

## Kurulum, Derleme ve Test

```powershell
# Çözümü derle
dotnet build ConsoleOS.sln -c Release

# Otomatik testleri çalıştır
dotnet run --project tests\ConsoleOS.Tests\ConsoleOS.Tests.csproj -c Release
```

- **Taşınabilir Sürüm**: `ConsoleOS.exe` dosyasını doğrudan çalıştırabilirsiniz.
- **Kurulum (`ConsoleOS.Setup.exe`)**: Yönetici izni gerektirmeden `%LocalAppData%\Programs\ConsoleOS` konumuna kurulur, Başlat Menüsü kısayolu oluşturur, isteğe bağlı oturum açılışında başlatmayı sunar ve kaldırırken kişisel dosyalarınıza kesinlikle dokunmaz.

---

## Üçüncü Taraf Lisansları

- **ConsoleOS**: [MIT Lisansı](LICENSE)
- **.NET 8 Runtime, WPF ve Windows SDK (`Microsoft.Windows.SDK.NET.Ref`)**: MIT Lisansı (Microsoft Corporation)
- Projede harici üçüncü taraf NuGet bağımlılığı yoktur.


## İndir
Windows x64 taşınabilir uygulamasını [GitHub Releases](https://github.com/ensark00/ConsoleOS/releases) üzerinden indirebilirsiniz. En son taşınabilir sürüm, test sonuçları ve donanım sınırlamaları için [iki dilli sürüm notlarına](RELEASE_NOTES.md) bakın. XInput, desteklenen kablosuz aygıtların bildirdiği pil seviyesini tahmini yüzde olarak gösterir. Sony kontrolcülerinin yerel pil telemetrisi mevcut değildir.