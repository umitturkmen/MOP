# MOP (Master of PC) — Araştırma ve Karar Taslağı

Tarih: 2026-12-14 · Durum: **teknoloji ve isim kesinleşti**, dağıtım açık

İncelenen kaynak kodlar `research/` klasöründe (19 repo, sığ klon, hiçbiri çalıştırılmadı).
Başlangıç noktası: klasördeki **BleachBit 6.0.6** (temizlik) ve **WinDirStat 2.9.3** (disk analizi).

---

## 1. İncelenen projeler

| Proje | ⭐ | Dil | Lisans | Bizim için ne değeri var |
|---|---|---|---|---|
| ChrisTitusTech/winutil | 67.7k | PowerShell | MIT | 63 tweak + 33 özellik/onarım + 241 uygulama, hepsi JSON'da. Preset mantığı (Minimal/Standard/Advanced) |
| Raphire/Win11Debloat | 65.5k | PowerShell | MIT | En güncel debloat listesi: Copilot/Recall, reklamlar, AppX kaldırma |
| qarmin/czkawka | 36.1k | Rust | MIT | Kopya dosya, benzer resim/video, boş klasör, bozuk dosya, yanlış uzantı |
| Devolutions/UniGetUI | 27.7k | C# | MIT | winget/scoop/choco için GUI, "hepsini güncelle" |
| BCUninstaller (BCU) | 23.3k | C# | Apache-2.0 | Toplu ve sessiz kaldırma, kaldırma sonrası artık tarama (Steam, Store, Scoop, Choco desteği) |
| hellzerg/optimizer | 18.7k | C# | GPL-3.0 | Tweak, DNS değiştirme, hosts düzenleme, başlangıç, dosya kilidi bulma, 24 dil (Türkçe var) |
| memstechtips/Winhance | 15.7k | C# WinUI3 | ⚠️ PolyForm Shield | Sadece fikir alınabilir. Lisans rakip ürünü yasaklıyor, **kod kullanılamaz** |
| itsfatduck/optimizerDuck | 14.3k | C# WPF | GPL-3.0 | Risk etiketi (Safe/Caution/Expert), her tweak için yedek/geri al, RAM'e göre ayar |
| farag2/Sophia-Script | 10.0k | PowerShell | MIT | 150+ fonksiyon, her birinin "varsayılana dön" karşılığı var. Zamanlanmış temizlik görevleri |
| LibreHardwareMonitor | 9.6k | C# | MPL-2.0 | Sıcaklık, fan, voltaj, SMART. NuGet kütüphanesi olarak hazır |
| bleachbit/bleachbit | 7.8k | Python | GPL-3.0 | CleanerML motoru (109 temizleyici), Winapp2 okuyucu, güvenli silme, boş alan silme |
| bmrf/tron | 6.6k | Batch | MIT | Onarım sırası: WMI, DISM, SFC, chkdsk, ağ, WU önbelleği, sayfa dosyası, güç ayarları |
| privacy.sexy | 6.2k | TS | AGPL-3.0 | Yüzlerce gizlilik betiği, her biri geri alınabilir. Referans olarak kullanılır |
| darkmatter2048/WindowsCleaner | 5.5k | Rust/Tauri | ⚠️ CC BY-NC-SA | "Programı başka diske taşı" fikri. **Kod kullanılamaz** |
| Sophia-Community/SophiApp | 5.3k | C# | MIT | Sophia'nın GUI'si |
| Bloatynosy | 6.0k | C# | MIT | **Veriye dayalı tweak formatı**: kontrol et, uygula, geri al, OS filtresi, yeniden başlatma gereği |
| windirstat/windirstat | 4.8k | C++ | GPL-3.0 | Treemap, NTFS MFT ile hızlı tarama, kopya dosya, silinmiş dosya kurtarma |
| CrystalDiskInfo | 3.6k | C++ | MIT | SMART sağlık puanı mantığı |
| MoscaDotTo/Winapp2 | 1.1k | INI | CC BY-SA 4.0 | **4068 uygulama** için temizlik tanımı |
| zoicware/RepairBadTweaks | 311 | PowerShell | MIT | Diğer "optimizer"ların bozduğu ayarları tespit edip düzeltiyor |

**Elenenler:** Aramada çıkan "Revo Uninstaller Full Setup", "Geek Uninstaller Professional", "SpaceSniffer" (redtrillix), "master-uninstaller" gibi repolar korsan/repack tuzağı (büyük olasılıkla zararlı yazılım). Hiçbiri indirilmedi.

### Dil ve arayüz dağılımı
Kaynak: GitHub'ın dil istatistikleri ve proje dosyaları (.csproj) incelenerek.

| Proje | ⭐ | Gerçek dil dağılımı | Arayüz teknolojisi |
|---|---|---|---|
| winutil | 67.7k | PowerShell %97 | PowerShell içinde WPF XAML |
| Win11Debloat | 65.5k | PowerShell %99 | Konsol + basit arayüz |
| czkawka | 36.1k | Rust %44, Fluent %42 (çeviri dosyaları), Slint %10 | Slint |
| UniGetUI | 27.7k | C# %94 | **Avalonia + NativeAOT**, ayrı yetkili yardımcı süreç |
| Bulk Crap Uninstaller | 23.3k | C# %95 | WinForms (.NET 8) |
| optimizer | 18.7k | C# %98 | WinForms (.NET Framework 4.8) |
| Winhance | 15.7k | C# %90, PowerShell %9 | WinUI 3 (.NET 10) |
| optimizerDuck | 14.3k | C# %97 | WPF (.NET 10) |
| Sophia Script | 10.0k | PowerShell %99 | Konsol |
| LibreHardwareMonitor | 9.6k | C# %97 | WinForms + Avalonia |
| BleachBit | 7.8k | Python %78 | GTK 3 |
| Tron | 6.6k | Batch %44, C %44 (paketlenen araçlar) | Konsol |
| privacy.sexy | 6.2k | TypeScript %91, Vue %6 | Electron + Vue |
| Bloatynosy | 6.0k | C# %84 | WinForms + WebView2 |
| WindowsCleaner | 5.5k | Rust %53, TypeScript %45 | Tauri + React |
| SophiApp | 5.3k | C# %99 | WinUI 3 (.NET 11) |
| WinDirStat | 4.8k | C++ %74 | MFC |
| CrystalDiskInfo | 3.6k | C++ %89 | MFC |
| Winapp2 | 1.1k | VB.NET %98 (araç) + INI (veri) | WinForms/konsol |
| RepairBadTweaks | 0.3k | PowerShell %100 | Konsol |

**Gruplar (proje sayısı / toplam yıldız):**
- C#: 8 proje, yaklaşık 121k ⭐
- PowerShell: 4 proje, yaklaşık 144k ⭐
- Rust: 2 proje, yaklaşık 42k ⭐
- Batch, C++, Python ve TypeScript: her biri 1–2 proje, 6–8k ⭐

**Çıkarımlar:**
1. **En popüler araçlar PowerShell betikleri, ama değerleri koddan değil veriden geliyor.** winutil ve Win11Debloat'ın gücü, hangi registry ayarının ve hangi uygulamanın neden değiştirildiğini anlatan listelerinde. Bu listeleri dilden bağımsız olarak alıp kendi veri formatımıza çevireceğiz. PowerShell'i çalışma zamanında kullanmayacağız, çünkü yavaş ve antivirüsler işaretliyor. Aynı işler doğrudan C# ve yerel araçlarla (`reg`, `sc`, `netsh`, `DISM`) yapılacak.
2. **Arayüzlü yeni nesil araçların neredeyse hepsi C# .NET 10.** optimizerDuck WPF, Winhance ve SophiApp WinUI 3, UniGetUI Avalonia kullanıyor. Seçtiğimiz yol ekosistemin ana akımı.
3. **Bizim planımızı daha önce uygulayan tek proje UniGetUI.** Önce Windows için yazılmış, sonra macOS ve Linux'a port edilmiş. Kullandığı yapı bizim önerdiğimizle aynı:
   - C# + Avalonia + NativeAOT
   - Ayrı bir yetkili yardımcı süreç (`ElevatedHelper`)
   - Her platform için ayrı bir paket yöneticisi projesi (`Managers.WinGet`, `Managers.Homebrew`, `Managers.Pacman`…)

   Bu kararımızın gerçek dünyada kanıtı. Proje yapısını (MIT) şablon olarak kullanabiliriz.
4. **Rust iki yerde seçilmiş, ikisinde de amaç farklı.** czkawka baştan çoklu platform için yazılmış. WindowsCleaner'ın amacı küçük boyut, ve kapsamı dar (yaklaşık 4.700 satır Rust). Derin Windows entegrasyonu isteyen hiçbir araç Rust'ı seçmemiş.
5. **Eski kuşak araçlar C++ ve MFC kullanıyor** (WinDirStat, CrystalDiskInfo). Arayüzlerini değil, algoritmalarını alacağız: MFT tarama, treemap yerleşimi, SMART yorumlama. Bunları C#'a çevireceğiz.
6. **BleachBit'in Python + GTK yapısı ağır.** Klasördeki portable sürümde 100'den fazla DLL var. Bu, ağır bir yan teknoloji yığınının bedelini gösteriyor. CleanerML ise XML olduğu için C#'ta okuyabiliriz.

### Öne çıkan dersler
1. **En iyi araçlar mantığı koda gömmüyor, veriye yazıyor:** BleachBit'te CleanerML XML, Winapp2'de INI, winutil'de JSON, Bloatynosy'de tweak tablosu. Bizim çekirdeğimiz de *motor + veri dosyaları* olmalı.
2. **Güveni kazandıran şey geri alınabilirlik:** Sophia, privacy.sexy, optimizerDuck ve Bloatynosy her değişikliği geri alabiliyor. Winutil ve Tron bunu yapamıyor, şikâyetlerin çoğu da buradan geliyor.
3. **"Optimizer" tweak'lerinin bir kısmı zararlı:** HPET kapatma, Spectre korumasını kapatma, SvcHostSplit, timer resolution gibi ayarlar sorun çıkarıyor. RepairBadTweaks bu yüzden var. Biz bunları **hiç sunmayacağız**, ayrıca bozulmuşsa onaracağız.
4. **Tron'un yaklaşımı (MBAM, KVRT gibi araçları paketlemek) kırılgan.** Biz sadece Windows'un kendi araçlarını kullanalım: SFC, DISM, chkdsk, Defender (MpCmdRun), winget.

---

## 2. Lisans kararı (önemli)

Kodlarını doğrudan alabileceğimiz projeler:
- GPL-3: BleachBit, WinDirStat, optimizer, optimizerDuck
- MIT/Apache/MPL: diğerlerinin çoğu

GPL-3 kod alırsak **programımız da GPL-3 olmak zorunda**. MIT, Apache ve MPL kodlar GPL-3 ile birleştirilebiliyor.

- **Öneri: GPL-3.0.** Böylece BleachBit'in 109 temizleyicisini ve WinDirStat'ın algoritmalarını serbestçe alabiliriz.
- **Kullanılamayanlar:**
  - Winhance (PolyForm Shield)
  - WindowsCleaner (NonCommercial)
- **Sadece referans:** privacy.sexy (AGPL). Kodunu kopyalamayız, ayarların ne yaptığını öğrenmek için okuruz.
- **Winapp2.ini (CC BY-SA):** Pakete gömmeyiz. BleachBit gibi çalışma anında GitHub'dan indirip okuruz (isteğe bağlı).

---

## 3. Teknoloji kararı

### Çerçeve: önce Windows, sonra port
Tek kod tabanından üç platforma çıkmayı hedeflemiyoruz. **Önce her şeyi Windows için en iyi şekilde yapıyoruz.** Linux ve macOS, Windows sürümü oturduktan sonra ayrı bir port projesi olarak ele alınacak. Bu çerçevede Rust ve C# yeniden karşılaştırıldı.

### Windows'ta asıl iş nerede?
Programın büyük kısmı Windows API'leriyle konuşuyor:
- WMI ve registry
- COM ve WinRT (AppX kaldırma, Windows Update, Defender, geri yükleme noktası)
- Görev Zamanlayıcı, servisler
- winget COM API
- SFC/DISM çıktısını okuma

Sadece disk tarama ve kopya dosya bulma ham hız istiyor. Bu işler de I/O'ya bağlı, yani darboğaz işlemci değil disk. Hangi dili seçersek seçelim hızı disk belirleyecek.

| Kriter | C# .NET 10 | Rust |
|---|---|---|
| Windows API'leri | WMI, COM, WinRT, Görev Zamanlayıcı için olgun ve doğrudan kütüphaneler var | `windows` crate her şeyi kapsıyor ama kod uzun, `unsafe` ağırlıklı ve COM tarafı zahmetli |
| Hazır kod | **BCU UninstallTools** (Apache-2.0, 128 dosya, sadece 7'si WinForms'a bağlı, ayıklanabilir): kaldırıcı tespiti ve artık bulma. **LibreHardwareMonitorLib** (MPL-2.0, NuGet, .NET 10): sensörler ve SMART. optimizer/optimizerDuck (GPL-3) | czkawka_core (kopya dosya) |
| Arayüz | Aynı dilde XAML (Avalonia veya WPF) | Tauri: arayüz için ayrıca TypeScript/React gerekir, yani **iki dil** |
| Disk tarama hızı | MFT/USN okuma ve paralel hash'leme (XxHash128) yeterince hızlı, darboğaz disk | Biraz daha az bellek kullanır, hız farkı küçük |
| Boyut | Gömülü runtime ile yaklaşık 30–70 MB | Yaklaşık 10–15 MB |
| Desteklenen Windows sürümleri | Windows 10 1607 ve sonrası, Windows 11 (x64, x86, ARM64) | Windows 10'un tüm sürümleri |
| Geliştirme hızı | Yüksek | Orta. Rust ve TS birlikte, derleme yavaş |

### Karar: C# .NET 10. Rust kullanılmıyor.
- **Windows önceliğinde Rust'ın avantajları neredeyse tamamen kayboldu.** Rust'ın asıl gücü üç platformda ortak hızlı bir çekirdek kurmaktı. Windows'ta ise asıl iş API derinliği, ve bunu C# hem daha hızlı hem daha az kodla yapıyor.
- **BCU ve LibreHardwareMonitor kodları aylar kazandırır.** Programlar modülü ve donanım modülü hazır bir temele oturur.
- **Tek dil.** Arayüz de çekirdek de C#.
- **Bedeli:**
  - Dosya boyutu daha büyük.
  - Windows 10'un 1507 ve 1511 sürümleri (2015, artık neredeyse hiç kullanılmıyor) desteklenmiyor.
- **Rust'a kapı kapalı değil.** Benzer resim/video bulma gibi bir özelliğe ileride ihtiyaç olursa czkawka'nın komut satırı aracı (Rust, MIT) yan süreç olarak çağrılır. Bunun için FFI gerekmez.

### Arayüz: Avalonia 12 (WPF yerine)
İkisi de XAML ve MVVM kullanıyor, yazımları neredeyse aynı. Windows'ta ikisiyle de aynı ürün çıkar. Avalonia'yı seçmemizin iki nedeni var:
1. **Windows'ta bile daha hızlı ve küçük:** Avalonia NativeAOT ve trimming destekliyor, WPF desteklemiyor. Sonuç daha hızlı açılış ve daha küçük EXE. (Hedef: NativeAOT. WMI gibi uyumsuz bir parça çıkarsa ReadyToRun + trimmed single-file kullanılır.)
2. **Port günü arayüz baştan yazılmaz:** Avalonia Linux ve macOS'ta da çalışıyor (UniGetUI bunu kullanıyor). Bunun için şimdi ek bir iş yapmıyoruz, sadece kapıyı kapatmıyoruz.

### Proje yapısı (port düşünülerek, ama Windows için yazılarak)
```
Mop.Core                    net10.0          Modeller, CleanerML motoru, tarama hattı, kopya dosya bulucu,
                                             rapor, ayarlar, servis arayüzleri (IAppInventory, IStartupManager...)
Mop.Platform.Windows        net10.0-windows  WMI, registry, AppX, SFC/DISM, winget, BCU kodları, MFT tarama
Mop.App                     Avalonia         Görünümler + ViewModel'ler. Aynı EXE "--elevated <komut>" ile UAC
                                             üzerinden açılınca arayüzsüz yetkili süreç olarak çalışır (UniGetUI yöntemi)
Mop.Tests                   xUnit
```
- **Tek kural:** Windows'a özgü kod sadece `Platform.Windows` projesinde durur.
- **Bunu derleyici denetler:** `Core` düz `net10.0` hedefliyor ve CA1416 uyarısı (platforma özgü API kullanımı) hata olarak ayarlı.
- Arayüz sadece Core'daki arayüzleri tanıyor, bu yüzden port sırasında ViewModel'ler olduğu gibi kalır.

### Port planı (Windows sürümü oturduktan sonra)
1. **Linux:**
   - Mevcut arayüzleri uygulayan yeni bir `Mop.Platform.Linux` projesi yazılır:
     - BleachBit'in Linux temizleyicileri
     - apt/dnf/pacman/flatpak/snap
     - systemd ve autostart
     - smartctl
   - Windows'a özgü modüller (SFC/DISM, AppX) bu platformda gizlenir.
   - Çıktı: AppImage, .deb, .rpm.
2. **macOS:**
   - `Mop.Platform.MacOS` projesi yazılır: Homebrew, .app kaldırma, launchd, Library/Caches temizliği.
   - Çıktı: imzalı ve notarize edilmiş .dmg.
3. **Değişmeden kalanlar:** Core (temizlik motoru, disk analizi, kopya dosya), arayüz ve ViewModel'ler, çeviriler.

**Hız için:**
- Disk taraması NTFS MFT/USN üzerinden yapılır (WinDirStat ve WizTree yöntemi).
- Taramalar paralel çalışır (Parallel/Channels).
- Arayüz asla donmaz, ilerleme `IProgress` ile bildirilir.

---

## 4. Ürün ilkeleri

1. **Basit yüz, derin motor:** Ana ekranda tek büyük "Tara" butonu var. Gelişmiş mod açılmadan karmaşık ayarlar görünmez (BleachBit'in "expert mode" mantığı).
2. **Önce göster, sonra yap:** Her işlem önce önizleme (dry-run) gösterir: "şu 1.240 dosya silinecek, 3.4 GB".
3. **Her şey geri alınabilir:**
   - Tweak'ten önce eski değer yedeklenir.
   - İlk kez sistem ayarı değiştirilmeden önce geri yükleme noktası oluşturulur.
   - Silinen dosyalar isteğe bağlı olarak Geri Dönüşüm Kutusu'na gider.
4. **Risk etiketi:**
   - 🟢 Güvenli: varsayılan olarak seçili gelebilir.
   - 🟡 Dikkat: kullanıcı kendisi seçer.
   - 🔴 Uzman: sadece gelişmiş modda görünür.
5. **Yılan yağı yok:** Şunlar programda yer almayacak:
   - "Kayıt defteri temizleyici" (performansa etkisi yok, risk çok)
   - "RAM booster"
   - HPET/Spectre gibi zararlı tweak'ler
6. **İnternetsiz çalışır, telemetri yok.** Güncelleme kontrolü ve Winapp2 indirmesi isteğe bağlıdır.
7. **Her işlemin raporu tutulur:** ne yapıldı, ne başarısız oldu, ne için yeniden başlatma gerekiyor.

---

## 5. Özellik haritası (modüller)

### A. Ana sayfa — "Sağlık Kontrolü"
Tek tıkla tüm sistem taranır ve kartlar halinde gösterilir:
- Temizlenebilir alan
- Disk sağlığı (SMART)
- Boş alan
- Başlangıç programı sayısı
- Defender durumu
- Bekleyen güncellemeler
- Sıcaklıklar
- Bozuk tweak tespiti

"Önerilenleri uygula" butonu sadece 🟢 güvenli işleri yapar.

### B. Temizlik (BleachBit + Winapp2 + WindowsCleaner/optimizerDuck fikirleri)
- **Sistem:**
  - Temp, Windows Update önbelleği, Delivery Optimization
  - Küçük resim önbelleği, crash dump, hata raporları (WER), log'lar
  - Windows.old, `$WinREAgent`, `$Windows.~WS`
  - Geri Dönüşüm Kutusu, DNS önbelleği
- **Bileşen deposu:** `DISM /StartComponentCleanup`
- **Tarayıcılar:** Chrome, Edge, Firefox, Brave, Opera, Vivaldi. Önbellek, geçmiş ve çerezler ayrı ayrı seçilir. Çerezlerde "giriş yaptığım siteleri koru" beyaz listesi olur (Tron'un fikri).
- **Uygulamalar:** BleachBit'in 109 CleanerML tanımı ve isteğe bağlı Winapp2'nin 4068 girdisi. Sadece bilgisayarda *kurulu olanlar* listelenir.
- **Geliştirici önbellekleri:** npm, pnpm, yarn, NuGet, pip, Gradle, Maven, Cargo, Go, Android Studio, VS Code, Docker (dangling image), Claude/IDE logları. (Senin BleachBit ayarlarında Android Studio ve Claude seçili, bu yüzden ekledim.)
- **Güvenli silme ve boş alan silme:** BleachBit'teki gibi, gelişmiş modda.
- **Hariç tutma listesi** ve **korumalı yollar** (BleachBit'in `protected_path.xml` dosyası).

### C. Disk Analizi (WinDirStat + czkawka)
- MFT ile çok hızlı tarama, treemap, klasör ağacı, dosya türü dağılımı
- En büyük dosyalar ve en büyük klasörler
- **Kopya dosyalar:** önce boyut, sonra kısmi hash, sonra tam hash (czkawka yöntemi). Hardlink'e çevirme seçeneği de var.
- Boş klasörler, boş dosyalar, kırık kısayol ve linkler
- (Sonraki sürüm) benzer resimler

### D. Programlar (BCU + UniGetUI)
- Kurulu programlar listesi:
  - Win32, Store (AppX), winget, Steam
  - Her biri için boyut, kurulum tarihi, yayıncı
  - "Sistem bileşeni" ve "muhtemel bloatware" etiketleri
- **Toplu ve sessiz kaldırma**
- **Kaldırma sonrası artık tarama:** kalan klasörler, registry anahtarları, başlangıç girdileri, servisler
- **Güncellemeler:** winget ile güncellenebilir programlar listelenir, "hepsini güncelle" butonu
- **Kurulum:** küratörlü uygulama kataloğu (winutil'in 241 uygulamalık listesi)

### E. Başlangıç ve Arka Plan
- Başlangıç programları: Run anahtarları, Startup klasörü, zamanlanmış görevler. Etkisi ve yayıncısı gösterilir.
- Zamanlanmış görevler: çalıştır, durdur, devre dışı bırak
- Servisler: hazır güvenli profiller (winutil'in "Manual" listesi). Her değişiklik geri alınabilir.

### F. Gizlilik ve Sadeleştirme (Win11Debloat + winutil + Sophia + optimizerDuck)
- **Tek bir tweak veritabanı (JSON).** Her kayıtta şunlar bulunur:
  - kategori, açıklama (TR/EN), risk seviyesi, OS filtresi
  - kontrol, uygula ve geri al adımları
  - yeniden başlatma gereği
- **Kategoriler:**
  - Telemetri, reklam ve öneriler
  - Copilot, Recall ve AI
  - Edge ve OneDrive
  - Arama (Bing kapatma)
  - Görev çubuğu, Başlat menüsü ve Gezgin
  - Windows Update davranışı
  - Oyun
  - Güç
- **Önceden yüklü uygulamaları (AppX) kaldırma**
- **Hazır profiller:**
  - Minimal
  - Önerilen
  - Gelişmiş
  - Profilini kaydet ve başka PC'ye aktar

### G. Onarım (Tron + winutil + RepairBadTweaks)
- **Sistem dosyaları:** sırayla `DISM /RestoreHealth` ve `SFC /scannow` çalıştırılır, çıktı canlı izlenir
- **Disk:** `chkdsk /scan` (çevrimiçi). Sorun bulunursa sonraki açılışa zamanlanır.
- **Windows Update sıfırlama:** servisler, SoftwareDistribution, catroot2
- **Ağ sıfırlama:** winsock, TCP/IP, DNS flush, proxy temizleme
- **Microsoft Store sıfırlama, winget onarma**
- **Simge ve küçük resim önbelleğini yeniden oluşturma**
- **Yazdırma kuyruğunu temizleme**
- **WMI deposunu doğrulama ve onarma**
- **Dosya ilişkilendirme onarımı:** .exe, .lnk, .bat
- **Bozuk tweak onarımı:**
  - Timer, HPET, Spectre, bcdedit
  - SvcHostSplit, Win32PrioritySeparation
  - Prefetch/SysMain, WER
- **Defender hızlı tarama** ve imza güncelleme
- **Geri yükleme noktası** oluşturma ve listeleme

### H. Donanım ve Sağlık (LibreHardwareMonitor + CrystalDiskInfo)
- CPU, GPU, disk sıcaklıkları ve fanlar (canlı)
- Disk SMART: sağlık puanı, yeniden ayrılmış sektörler, SSD ömrü (TBW)
- Batarya raporu: kapasite kaybı
- Sistem özeti: CPU, RAM, GPU, anakart, OS. Paylaşılabilir rapor olarak dışa aktarılabilir.

### I. Otomasyon
- Zamanlanmış otomatik temizlik: haftalık, sessiz, bildirimle (Sophia'nın görev fikri)
- **Komut satırı (CLI):** `pcutility clean --preset safe`, `pcutility repair --sfc`
- Profil dosyası ile sessiz çalıştırma

### J. Ek fikirler (v0.1 sonrasına ertelendi)

**Tamir tarafı:**
- **"Neden çöktü?" analizi:** Olay günlüğündeki BugCheck/Kernel-Power kayıtları, Güvenilirlik İzleyicisi verileri ve `C:\Windows\Minidump` dosyaları okunur. Çökmeye yol açan sürücü veya program sade dille özetlenir.
- **Sorun çözme sihirbazları:** "İnternet yok", "Ses yok", "Yazıcı çalışmıyor", "Başlat menüsü açılmıyor", "Windows Update hata veriyor" gibi durumlar için adım adım kontrol ve otomatik düzeltme. Windows'un eski `msdt` sorun gidericileri kaldırıldığı için bu boşluk değerli.
- **Destek paketi:** Tek tıkla sistem özeti, son hatalar, SMART bilgisi, dump listesi ve loglar zip'lenir. Teknik birinden yardım isterken gönderilir.
- **Kırık kısayol onarımı:** Masaüstü ve Başlat menüsünde hedefi olmayan kısayollar bulunur.
- **Font önbelleğini yeniden oluşturma.**

**Alan kazanma tarafı:**
- **Sürücü deposu temizliği:** `pnputil` ile eski sürücü paketleri silinir, kullanılan sürüm korunur. Çoğu zaman 1–10 GB kazandırır. (Fikir DriverStoreExplorer'dan alındı, 12k ⭐. GPL-2.0 olduğu için kod değil, yöntem alınacak.)
- **Hazırda bekletme dosyası ve sayfa dosyası ayarı:** `hiberfil.sys` küçültülür veya kapatılır, Reserved Storage kapatılır.
- **CompactOS ve NTFS sıkıştırma:** Az alanlı dizüstüler için.
- **Program taşıma:** Kurulu bir programı junction ile başka diske taşıma. (Fikir WindowsCleaner'dan, kodu kendimiz yazacağız.)
- **Windows Update temizliği:** Yüklü güncellemeleri listeleme, bileşen deposu analizi (`DISM /AnalyzeComponentStore`).

**Kontrol tarafı:**
- **Sağ tık menüsü yöneticisi:** Programların eklediği menü öğeleri listelenir, kapatılıp açılabilir. (Fikir ContextMenuManager'dan, 20.6k ⭐, GPL-3.)
- **Tarayıcı eklentileri denetimi:** Tüm tarayıcılardaki eklentiler tek listede görünür, şüpheli izinli olanlar işaretlenir.
- **Windows Update kontrolü:** Bekleyen güncellemeler, güncelleme geçmişi, belirli bir güncellemeyi gizleme veya kaldırma, duraklatma.
- **DNS seçici + hız ölçümü:** Cloudflare, Quad9, Google ve AdGuard arasında gecikme ölçülerek en hızlısı önerilir.
- **hosts dosyası ile telemetri engelleme:** WindowsSpyBlocker listesi (MIT), geri alınabilir şekilde.
- **"Önce/sonra" anlık görüntü:** Büyük bir işlemden önce kurulu programlar, servisler, başlangıç öğeleri ve tweak durumu kaydedilir, sonra farkı gösterilir.

**Bilinçli olarak eklemeyeceklerimiz:**
- RAM temizleyici (memreduct tarzı): Windows belleği zaten kendisi yönetir, boşaltmak yavaşlatır.
- Kayıt defteri temizleyici
- Sürücü güncelleyici: yanlış sürücü kurma riski var, bu iş Windows Update ve üretici araçlarına bırakılır.

### Sonraya bırakılabilecekler
- DNS değiştirme
- hosts düzenleyici
- Dosya kilidini bulma ("bu dosyayı kim kullanıyor")
- Programı başka diske taşıma
- Silinmiş dosya kurtarma
- Benzer resim/video bulma
- autounattend.xml oluşturucu

---

## 6. Yol haritası

| Sürüm | İçerik |
|---|---|
| **v0.1 (Windows)** | Ara adımlar: **0.1.0** iskelet (Avalonia, yetki ayrımı, i18n, log, rapor) → **0.1.1** Temizlik + Ana sayfa → **0.1.2** Onarım → **0.1.3** Disk Analizi → **0.1.4** Programlar + Başlangıç |
| **v0.2** | Gizlilik/Sadeleştirme (tweak veritabanı + geri alma + profiller) |
| **v0.3** | Donanım/SMART, otomasyon/CLI |
| **v0.4+** | J bölümündeki ek fikirler |
| **Port** | Windows sürümü olgunlaşınca: önce Linux, sonra macOS (bkz. bölüm 3) |

---

## 7. Kararlar

| Konu | Karar | Durum |
|---|---|---|
| Lisans | GPL-3.0 | ✅ |
| Arayüz dili | Türkçe + İngilizce, baştan | ✅ |
| Hedef sistem | Önce Windows 10 (1607+) ve 11 (x64, x86, ARM64). Linux ve macOS sonra port olarak | ✅ |
| Teknoloji | C# .NET 10 + Avalonia 12 (MVVM). Rust yok, gerekirse sadece yan süreç. Şablon olarak UniGetUI yapısı | ✅ |
| v0.1 kapsamı | Temizlik + Ana sayfa, Onarım, Disk Analizi, Programlar + Başlangıç. Ek fikirler (J) sonraya | ✅ |
| Kaynak kontrol | Git + GitHub (`umitturkmen/MOP`, private), `main` dalı | ✅ |
| İsim | MOP — Master of PC (CLI: `mop`) | ✅ |

## 8. Program adı ✅ MOP — Master of PC

- **Adı:** MOP, açılımı **Master of PC** ("bilgisayarın ustası").
- **Neden:** "Mop" İngilizcede paspas demek. Yani isim hem temizliği (paspas) hem tamiri (usta) aynı anda anlatıyor. İlk turdaki Türkçe favori "Usta" ile de bağı var.
- **Kullanım:**
  - Ürün adı: `MOP`
  - Komut satırı: `mop clean`, `mop repair`
  - .NET isim alanı: `Mop.*`
  - GitHub reposu: `umitturkmen/MOP`
- **Çakışma:** GitHub'da `mop` adlı bir CLI aracı var (borsa takipçisi, 2.2k ⭐, Linux/macOS). Windows'ta sorun çıkarmaz. Port aşamasında Linux ve macOS'ta komut adı çakışırsa yedek olarak `mopc` kullanılacak.
- **Kalan kontroller:** winget, NuGet, alan adı ve marka uygunluğu ilk yayından önce yapılacak.

<details><summary>Değerlendirilen diğer isimler</summary>

İlk turda Türkçe isimler önerildi (Usta, Arı, Kâhya, Onar…). Sonra İngilizce bir isimde karar kılındı.

| # | İsim | Anlamı / gerekçe | GitHub'da çakışma |
|---|---|---|---|
| 1 | **Spruce** | "Spruce up" = çekidüzen vermek, toparlamak. Ladin ağacı logo olarak kullanılabilir. Slogan: *"Spruce up your PC"* | spruce-ios (animasyon kütüphanesi, farklı alan) |
| 2 | **Kempt** | "Unkempt"in (dağınık) tersi: derli toplu, bakımlı. Kısa ve benzersiz | Linux'ta 7 ⭐'lık bir güncelleme aracı var, küçük |
| 3 | **Broom** | Süpürge. "Brom"la kelime oyunu | R paketi (farklı alan) |
| 4 | **Caretaker** | Bakıcı, kâhya. Temizlik + bakım + onarım | Yok |
| 5 | **Overhaul** | Elden geçirmek, revizyon. Tamir vurgusu güçlü | Genel bir kelime |
| 6 | **Brushup** | Fırçalayıp tazelemek | Yok |
| 7 | **Steward** | Kâhya, sorumlu bakıcı | scala-steward (geliştirici botu, 1.2k ⭐) |
| 8 | **Keepwell** | "Sistemini iyi tut" | omarchy-keepwell (Linux, 4 ⭐, benzer fikir) |
| 9 | **Housekeep** | Ev işleri, bakım | HA-Housekeeper (Home Assistant) |
| 10 | **Tidywise** | Düzenli + akıllı | macOS dosya sıralayıcı (13 ⭐) |

**Elenenler:**
- Gleam: büyük bir programlama dili.
- Upkeep: bakım yazılımı satan bir şirketin markası.
- Mender: OTA güncelleme yazılımı.
- CleanSlate: ticari bir Windows ürünü.
- Scour: bir SVG temizleyici.
- Dustpan: küçük bir Windows disk temizleyici.
- Sparkle: macOS güncelleme kütüphanesi.
- TuneUp: eski bir ticari ürün.

</details>

## 9. Hâlâ açık sorular
1. Dağıtım: tek portable EXE mi, kurulum paketi mi, ikisi birden mi? İmzalama (SignPath ücretsiz OSS imzası) düşünülüyor mu?
