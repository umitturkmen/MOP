# MOP — Ortak çalışma dosyası

Bu dosya MOP üzerinde çalışan her yapay zekâ ajanı (Claude Code, Antigravity…) ve geliştirici için ortak başlangıç noktasıdır.
**Yeni bir oturuma başlamadan önce baştan sona oku.** İşini bitirince "Yapılanlar" ve "Kalan işler" bölümlerini güncelle.

---

## 1. Proje nedir

**MOP (Master of PC)**: açık kaynaklı (GPL-3.0), hızlı ve sade bir Windows bilgisayar temizleme, onarma ve bakım programı.
BleachBit, WinDirStat, winutil, Win11Debloat, BCUninstaller, UniGetUI, Sophia Script, Optimizer, czkawka, RepairBadTweaks,
CrystalDiskInfo, LibreHardwareMonitor gibi beğenilen projelerin en iyi özelliklerini tek uygulamada toplar.

- Depo: `github.com/umitturkmen/MOP` (özel), dal: `main`. Yerel klasör: `C:\Project\MOP`
- Proje sahibi Türkçe konuşur ("brom" diye hitap eder). Açıklamalar ve commit mesajları **Türkçe**.
- Hedef: önce Windows 10/11'in tüm sürümleri; Windows tamamen bitince Linux ve macOS'a port.
- Ayrıntılı geçmiş kararlar: `docs/01-arastirma-ve-kararlar.md`. Özellik listesi ve durumları: `docs/02-ozellik-envanteri.md`
  (✅ bitti, 📅 sonra, ⛔ bilerek yok). **Bu envanter, kalan işlerin tek doğru kaynağıdır.**
- `research/` klasörü (git'e girmez) incelenen 19 açık kaynak projenin kaynak kodunu içerir; özellik eklerken önce oraya bak.

## 2. Teknoloji ve mimari

- **C# .NET 10** (SDK 10.0.405, `C:\Program Files\dotnet`), **Avalonia 12** (Fluent, compiled bindings), CommunityToolkit.Mvvm 8.4
  (`[ObservableProperty] public partial ...` biçimi), xUnit v3 + Microsoft.Testing.Platform.
- Projeler (`Mop.slnx`):
  - `src/Mop.Core` — platformdan bağımsız çekirdek (CA1416 hata sayılır; Windows'a özgü kod girmez). Temizlik motoru (CleanerML),
    disk analizi, onarım modeli, ayar (tweak) motoru, yerelleştirme, ayarlar, kayıt.
  - `src/Mop.Platform.Windows` — Windows uygulaması: registry, P/Invoke (`LibraryImport`), PowerShell/CIM, DISM, winget, Restart Manager…
  - `src/Mop.App` — Avalonia arayüzü. Çıktı adı `MOP.exe`, `requireAdministrator` (yönetici izniyle açılır; zaten yöneticiyse `--elevated` alt süreçleri UAC sormadan doğrudan çalışır).
  - `tests/Mop.Tests` — 200+ test.
- **Yönetici yetkisi**: arayüz asla yönetici olarak çalışmaz. Yetki gereken iş aynı EXE'nin `--elevated <komut> <istek.json>` moduyla
  (UAC onayı) yapılır. İstek dosyasında **sadece kimlik/anahtar** gider; yetkili süreç işi kendi kataloğundan yeniden bulur ve
  doğrular (komut ya da yol kabul edilmez). Komutlar `ElevatedHost.cs` içinde: clean, repair, leftovers, startup, tweaks, smart, dns,
  hosts, path, mft-scan, mft-deleted, mft-recover, edge-remove, contextmenu.
- **Yerelleştirme**: `src/Mop.Core/Localization/Strings/tr.json` ve `en.json`. İki dosyada anahtar kümesi birebir aynı olmalı (test var).
  XAML'de `{l:T anahtar}`, kodda `Loc.T("anahtar", args)`.
- **Tasarım**: F3 (Telemetry Rail + Sağ Halka Sahnesi) tasarım sistemi (`App.axaml`), yazı tipi Schibsted Grotesk (gömülü). Sol 58px ince ikon rayı (altta tek tıkla Karanlık/Aydınlık tema geçişi), üstte 48px canlı CPU/RAM/Disk sparkline telemetri şeridi, Ana Sayfa ve Tarama Raporu'nda sağda çok katmanlı yuvarlak depolama halkaları (`StorageRingsControl`). Renk paleti yüksek kontrastlı karbon/buz beyazı + Braun turuncusu (`#FF5C28` / `#E04412`); güvenlik damgaları `MopSafe` / `MopWarn` / `MopDanger`. Simgeler Segoe Fluent Icons; C# içinde **`\uXXXX` kaçışıyla** yazılır.
  Sınıflar: hero, title, section, lead, muted, small, icon, rule, group, page, primary, accent.
- **Tweak (ayar) motoru**: Win11Debloat .reg dosyaları + MOP'un kendi ayarları (`src/Mop.Platform.Windows/Data/Mop/Tweaks.json`).
  Uygulamadan önce yedek alınır, geri alma yedekten birebir yapılır.
- Veri klasörü: `%LocalAppData%\MOP` (EXE yanında `portable` dosyası varsa `Data\`). Ayarlar `settings.json`, günlükler `logs\`.

## 3. Derleme, test, çalıştırma

```powershell
dotnet build Mop.slnx
dotnet test --solution Mop.slnx
```

- Bu makinede kullanıcı ortam değişkeni `DOTNET_ROOT` sadece .NET 8 içeren klasörü gösteriyor. MOP.exe'yi ya da test EXE'sini doğrudan
  çalıştırırken `DOTNET_ROOT=C:\Program Files\dotnet` verilmeli. (`dotnet test` etkilenmez.)
- MOP açıkken derleme DLL kilidine takılır: önce kapat.
- Tek test sınıfı: `tests\Mop.Tests\bin\Debug\net10.0-windows\Mop.Tests.exe -class "Tam.Sınıf.Adı" -showLiveOutput`

## 4. Çalışma kuralları (önemli)

1. **Kullanıcının bilgisayarında gerçek temizlik/silme, sistem değişikliği, ayar uygulama, kurulum/kaldırma, DNS değişikliği yapma.**
   Doğrulama: salt okunur analiz + test sandbox'ları (`Sandbox` sınıfı, geçici klasörler). Gerçek registry testleri sadece kendi test
   anahtarlarında (`HKCU\Software\MOP-Tests`, `\MOP-Tests\` görev klasörü) ve test sonunda temizlenir.
2. UAC istemi tetikleme; dosya indirme ya da dışarıya veri gönderme gerekiyorsa önce kullanıcıya sor.
3. Her özellik: Core'da test edilebilir mantık → Windows uygulaması → arayüz (tr + en metinler) → test → `dotnet test` yeşil →
   gerekirse uygulamayı açıp ekranı kontrol et → envanteri güncelle → **ayrı commit + push** (Türkçe mesaj).
4. Silme işlemleri: varsayılan Geri Dönüşüm Kutusu; kalıcı silme yalnızca açık uyarı + onayla. Tehlikeli işlemler "tehlikeli bölge"
   biçiminde, risk listesi ve "anladım" onay kutusuyla (örnek: Windows özellikleri sayfasındaki Edge kaldırma).
5. Güvenlik kapısı `PathGuard` her silmede yeniden sorulur; bağlantılara (junction/symlink) girilmez; kullanıcı hariç tutmaları geçerlidir.
6. Sade kod: istenmeyen özellik ekleme, gereksiz soyutlama yapma, çevredeki kodu "iyileştirme".
7. Lisanslar: Winhance (PolyForm Shield) ve WindowsCleaner (CC BY-NC-SA) kodu **kullanılamaz**. privacy.sexy (AGPL) yalnızca fikir.
   Win11Debloat ve winutil MIT, BleachBit GPL, Winapp2 CC BY-SA 4.0 (kaynak belirtilerek).
8. Kod düzenlerken dikkat: Python/heredoc ile C# yazarken ters eğik çizgi ve tırnak kaçışları bozuluyor; parçaları dosyaya yazıp ekle,
   her değiştirmenin gerçekten uygulandığını doğrula.

## 5. Yapılanlar (baştan sona)

Sürüm: **0.6.0** (`Directory.Build.props`). 266 test (265 başarılı, 1 açık filtreli atlandı). Envanterdeki **tüm Windows özellikleri (%100)** tamamlandı.

**Başlangıç ve kararlar**
- 19 açık kaynak proje araştırıldı, `research/` altına indirildi; özellik envanteri ve lisans analizi çıkarıldı.
- Teknoloji kararı: C# .NET 10 + Avalonia (Rust değerlendirildi, gerek görülmedi). İsim: MOP — Master of PC. GitHub deposu kuruldu.
- Arayüz, "AI slop" görünmeyen sade ve özgün bir tasarımla yeniden yapıldı (kullanıcı beğendi: "sade olması iyi").

**Sayfalar ve özellikler**
- **Ana sayfa ve Kapsamlı Sistem Taraması**: sistem özeti, dönen dairesel radar animasyonlu kapsamlı sistem taraması (7 modül: Temizlik, Onarım/Zararlı Ayarlar/Çökmeler, Disk/Kırık Kısayollar, Programlar/Bloatware, Başlangıç, Gizlilik & Riskli Özellikler, Donanım/SMART), kapsamlarına ayrılmış detaylı Sonuç Ekranı ve modül listesi.
- **Güvenlik damgaları (tüm uygulamada)**: her seçilebilir maddede Yeşil (güvenli) / Sarı (tercih meselesi) / Kırmızı (güvenilir değil) damga; hover ve tıklamayla o maddeye özgü spesifik açıklama.
- **Temizlik**: BleachBit'in 107 CleanerML tanımı + MOP'un Windows ve geliştirici önbellek tanımları (npm, yarn, pnpm, NuGet, pip,
  Gradle, Maven, Cargo, Go…); json/ini düzenleme; Geri Dönüşüm Kutusu, pano; tarayıcı veritabanları (geçmiş — yer imleri korunur,
  çerez — korunan siteler listesi, otomatik doldurma, arama motorları, simgeler, SQLite VACUUM); Winapp2 desteği (Ayarlar'dan
  indirilir, sadece kurulu uygulamalar); yönetici gereken kısımlar tek UAC ile; hariç tutma listesi; komut satırı (`MOP clean
  --dry-run`, `repair`, `schedule`) ve zamanlanmış otomatik temizlik; taşınabilir mod.
- **Onarım**: SFC, DISM, chkdsk, WMI, ağ sıfırlama, Windows Update ve Store sıfırlama, winget onarımı, simge/yazı tipi önbelleği,
  yazdırma biriktiricisi, Disk Temizleme, hazırda bekletme, ayrılmış depolama, CompactOS, .NET ngen, Defender taraması, güç planları
  (Dengeli/Yüksek/Nihai), boş alan silme (cipher /w), dosya ilişkilendirme onarımı, **belirtiye göre onarım** (internet, ses, yazıcı,
  Windows Update, Store, simgeler, programlar açılmıyor), RepairBadTweaks'in 16 zararlı ayar kontrolü, çökme (BSOD/uygulama) geçmişi,
  geri yükleme noktası.
- **Disk analizi**: paralel tarama (C: 2,3 milyon dosya ~20-40 sn) ve NTFS MFT ile hızlı tarama (salt okunur, yetkili komut), treemap ve baloncuk haritası (tüm öğelerde sağ tık menüsü: Klasörü aç, Gezgin'de göster, Yolu kopyala, Kim kullanıyor?, Taşı, Sil), en büyük dosyalar (CSV), dosya türleri, kopya dosyalar
  (Geri Dönüşüm Kutusu ya da hardlink), boş klasör/dosyalar, kırık kısayollar, arama (joker, regex, boyut, tür), taramayı
  kaydet/aç (.mopscan), NTFS sıkıştırma, güvenli silme, klasörü başka diske taşıma (junction, geri taşınabilir),
  "Kim kullanıyor?" (Restart Manager), dosya sağlığı (bozuk dosyalar, yanlış uzantılar, sorunlu dosya adları, kayıpsız JPEG EXIF/GPS temizleme),
  benzer medya (yerleşik dHash ile benzer resimler, aynı müzikler, czkawka_cli ile benzer videolar),
  silinmiş dosya kurtarma (MFT'den salt okunur tarama, yalnızca başka sürücüye yazma).
- **Programlar (BCU tarzı)**: Bulk Crap Uninstaller görünümü ve işlevselliği — sol arama/karşılaştırma/hedef özellik/ters çevirme + Süz filtreleri (Microsoft gizle, kayıtsızlar, sistem bileşenleri, korunanlar, güncellemeler, Store, Steam, paket yöneticileri, bloatware) + liste görünümü ayarları (gruplama, sertifikalı/eksik/özel satır vurgulama), dijital sertifika doğrulama, başlangıç çapraz kontrolü, alt boyut treemap şeridi, sağ tık menüsü, özellikler paneli, normal & sessiz toplu kaldırma ve derin artık tarama/temizleme (Program Files, AppData/LocalLow, HKCU/HKLM kayıt defteri, yetim başlangıç, servis, zamanlanmış görev, kırık kısayol).
- **Uygulama yükle**: winutil kataloğundan toplu sessiz kurulum (winget).
- **Windows özellikleri**: WSL, Sandbox, Hyper-V, .NET 3.5 ve diğer 14 bileşen (DISM); kullanıcı klasörlerini başka sürücüye taşıma (Known Folders) ve varsayılan uygulamalar; temiz kurulum `autounattend.xml` oluşturucu; **tehlikeli bölge**: Edge kaldırma
  (Win11Debloat yöntemi, risk listesi + onay kutusu, winget ile geri yükleme).
- **Başlangıç**: açılış programları (Görev Yöneticisi yöntemi), zamanlanmış görevler (aç/kapat, çalıştır, sil — önce XML yedeği),
  sağ tık menüsü yöneticisi (üçüncü parti öğeler, silmeden kapatma), Win+R komutları ve masaüstü sağ tık kısayolları.
- **Gizlilik**: Win11Debloat'ın ~86 ayarı + MOP ayarları (Office/NVIDIA telemetrisi, Edge sadeleştirme, HAGS, MPO, UAC her zaman bildir,
  9 servis profili); önerilenleri seç; yedekli ve birebir geri alınabilir.
- **Ağ**: DNS seçici (Cloudflare, Google, Quad9, AdGuard, OpenDNS) + Windows 11 DNS-over-HTTPS ve gecikme ölçümü, ping, hosts dosyası düzenleyici (yedekli).
- **Donanım**: sistem özeti, disk SMART sağlığı (CrystalDiskInfo değerleri), pil raporu, Windows 11 uyumluluk kontrolü, sistem raporu, canlı sensörler (sıcaklık/fan/voltaj), canlı disk etkinliği izleme, kullanıcı/sistem PATH düzenleyici (eksik ve yineleyen işaretleme, yedekli).
- **Ayarlar**: dil (TR/EN), tema, profiller ve ön ayarlar (Minimal/Standart/Gelişmiş + JSON dışa/içe aktar), otomatik temizlik zamanlaması, hariç tutmalar, çerezleri korunan siteler, Winapp2, günlükler, destek paketi (zip).

## 6. Kalan işler (sırayla yapılması istenenler)

Her biri için envanterdeki satırı ✅ yap. Kolaydan zora:

1. ~~**Destek paketi (zip)**~~ ✅ (Ayarlar → Hakkında → Destek paketi oluştur; günlükler, `settings.json` ve sistem raporu tek zip'te, kullanıcı yolları maskelenir)
2. ~~**hosts dosyası düzenleyici ve PATH düzenleyici**~~ ✅ (Ağ sayfasında hosts düzenleyici, Donanım sayfasında Kullanıcı/Sistem PATH düzenleyici; yedekli ve yetkili komutlarla)
3. ~~**Profil / ön ayar dosyası**~~ ✅ (Ayarlar'da Minimal / Standart / Gelişmiş hazır profilleri ve JSON dışa/içe aktarma)
4. ~~**DNS-over-HTTPS**~~ ✅ (Ağ sayfasında Windows 11 DoH şablonu desteği, Otomatik'e dönünce geri alınır)
5. ~~**Scoop / Chocolatey / pip / npm global paketleri**~~ ✅ (Programlar'da ek kaynak olarak listeleme, güncelleme ve kaldırma)
6. ~~**Disk etkinliği izleme**~~ ✅ (Donanım sayfasında GetProcessIoCounters ile canlı süreç bazlı okuma/yazma izleme)
7. ~~**Bozuk dosyalar, yanlış uzantılar, sorunlu dosya adları, EXIF silme**~~ ✅ (Disk analizi → Dosya sağlığı sekmesi; kayıpsız JPEG EXIF/GPS temizleyici dahil)
8. ~~**Benzer resim/video ve aynı müzik**~~ ✅ (Disk analizi → Benzer medya sekmesi; yerleşik dHash + aynı müzik + czkawka_cli yan süreç)
9. ~~**Kullanıcı klasörlerinin yerini değiştirme ve varsayılan uygulama atama**~~ ✅ (Windows özellikleri sayfasında: SHSetKnownFolderPath ile klasör taşıma/geri alma + varsayılan uygulamalar)
10. ~~**autounattend.xml oluşturucu**~~ ✅ (Windows özellikleri sayfasında: yerel hesap, BypassNRO, gizlilik, bloat kaldırma, BitLocker, Win11 kontrol atlama)
11. ~~**NTFS MFT ile hızlı tarama**~~ ✅ (Disk analizi araç çubuğunda; salt okunur MFT okuma + yetkili `mft-scan` komutu)
12. ~~**Silinmiş dosya kurtarma**~~ ✅ (Disk analizi → Silinmiş dosyalar sekmesi; MFT'den salt okunur tarama, yalnızca farklı sürücüye kurtarma)
13. ~~**Otomatik güncelleme kontrolü**~~ ✅ (Ayarlar → Hakkında → GitHub Releases denetleyici, isteğe bağlı açılış kontrolü)

**Kullanıcının kararını bekleyenler (sormadan yapma):**
- ~~**hosts ile telemetri engelleme**~~ ✅ (Ağ sayfasında: Windows Update/Store'a dokunmayan 30 telemetri alan adı, yedekli ve tek tıkla geri alınabilir)
- ~~**Canlı CPU sıcaklığı/fan/voltaj**~~ ✅ (Donanım sayfasında: sürücü kurmadan Windows termal bölgeler, CPU yük/saat/voltaj, NVIDIA GPU ve varsa LibreHardwareMonitor WMI köprüsü)

**Ayrıca:**
- ~~Son eklenen ekranlar görsel olarak kontrol edilmedi~~ ✅ (tüm ana sayfaların ekran görüntüleri `docs/screenshots/` altına çekilip doğrulandı)
- ~~Sürümü 0.6.0 yap, README ve ekran görüntülerini güncelle~~ ✅
- **Sıradaki aşama:** Linux ve macOS portunu planla (`Mop.Platform.Linux`, `Mop.Platform.MacOS`).

## 7. Bu dosyayı okuyan ajana görev

1. Bu dosyayı ve `docs/02-ozellik-envanteri.md`'yi oku, projeyi derle ve testleri çalıştır (`dotnet test --solution Mop.slnx`).
2. "Kalan işler" listesini sırayla yap; 4. bölümdeki kurallara uy (özellikle kullanıcının bilgisayarında gerçek değişiklik yapmama).
3. Her özelliği ayrı commit'le ve `main`'e push'la; bu dosyadaki listeleri güncel tut.
4. Kullanıcının kararını bekleyen işlere dokunma; sorularını kısa ve Türkçe sor.
