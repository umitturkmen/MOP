# PcUtility — Araştırma ve Karar Taslağı

Tarih: 2026-12-14 · Durum: **tartışma taslağı** (kararlar henüz kesin değil)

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

### Değişen durum: hedef artık üç platform
Hedef sistem Windows 10 ve 11'in tüm sürümleri, **Linux ve macOS** olarak belirlendi. Bu karar WPF'yi eledi, çünkü WPF yalnızca Windows'ta çalışıyor. Rust sorusunun cevabı da bununla değişti.

### Platformlar arasında ortak olan ve olmayan işler
| Modül | Windows | Linux | macOS | Ortak çekirdek mi? |
|---|---|---|---|---|
| Temizlik motoru (CleanerML) | ✅ | ✅ | ✅ | **Evet.** BleachBit'in 109 temizleyicisinin 73'ü Linux'ta da çalışıyor |
| Disk analizi, kopya dosya | ✅ | ✅ | ✅ | **Evet.** En çok hız isteyen kısım |
| Programlar | Win32, AppX, winget | apt, dnf, pacman, flatpak, snap | .app, Homebrew | Arayüz ortak, arka uç platforma özel |
| Başlangıç | Registry, Görevler | systemd, autostart | launchd, Login Items | Arayüz ortak, arka uç platforma özel |
| Onarım | SFC, DISM, chkdsk… | paket yöneticisi onarımı, fsck | diskutil, Spotlight yeniden indeksleme | Platforma özel |

### Seçenekler
| Seçenek | Artı | Eksi |
|---|---|---|
| **Rust çekirdek + Tauri 2 arayüz (React/TS)** ✅ **öneri** | Tek dil (Rust) her platformda çalışır. Runtime gerektirmez, uygulama yaklaşık 10–15 MB. czkawka_core (MIT, crates.io'da) kopya dosya, boş klasör ve büyük dosya bulmayı **hazır kütüphane** olarak verir. Microsoft'un resmi `windows` crate'i tüm Win32/COM/WMI API'lerini kapsıyor. Aynı kategorideki WindowsCleaner (5.5k ⭐) bu yapıyla çalışıyor, yani yöntem kanıtlanmış. Tauri 113k ⭐, Apache-2.0 | Rust öğrenme eğrisi dik, derleme süresi uzun. Windows'ta WebView2 gerekir: Win11'de ve güncel Win10'da hazır var, eski Win10 LTSC'ye kurulumla birlikte gelir. C# kütüphaneleri (BCU, LibreHardwareMonitor) kullanılamaz |
| C# .NET 10 + Avalonia | Avalonia üç platformda çalışıyor (UniGetUI bunu kullanıyor). C# kodu kullanılabilir. Hızlı geliştirme | .NET runtime gömülürse her platformda 40–80 MB. Kopya dosya motorunu sıfırdan yazmak gerekir. C# kütüphanelerimizin çoğu zaten yalnızca Windows'ta çalışıyor, bu yüzden çoklu platformda avantajı azalıyor |
| C# + Rust hibrit | İki dünyanın en iyisi | **İki derleme zinciri × üç platform.** En ağır bakım yükü bu, elendi |
| Rust + Slint (yerel arayüz, czkawka'nın Krokiet'i gibi) | Web görünümü yok, çok hafif | Arayüz bileşenleri az. Treemap ve tablo gibi karmaşık ekranları yapmak zor |

### Karar: Rust + Tauri 2
**Rust burada yük değil, işe yarıyor.** Gerekçeler:
1. **Üç platformda ortak olan kısım tam olarak Rust'ın güçlü olduğu kısım.** Dosya tarama, hash'leme, toplu silme ve disk analizi milyonlarca dosyayla çalışıyor.
2. **czkawka_core'u yeniden yazmıyoruz, kütüphane olarak ekliyoruz.** Kopya dosya, büyük dosya, boş klasör ve kırık link bulma hazır geliyor.
3. **Kodun büyük kısmı veri, kod değil.** BCU, LibreHardwareMonitor ve optimizer'dan almak istediğimiz şey çoğunlukla listeler ve yöntemler (tweak listeleri, onarım adımları). Bunlar dilden bağımsız.
4. **Tek dosya, küçük boyut, runtime yok.** "Hızlı ve basit" hedefine uyuyor.
5. **Arayüz web teknolojisiyle yazılıyor.** Treemap, grafikler ve iki dil desteği web ekosisteminde hazır.

**Yükü azaltmak için alınan önlemler:**
- Cargo workspace: `core` (platformdan bağımsız) + `platform/windows|linux|macos` (trait'lerle ayrılmış) + `app` (Tauri).
- **Yetki ayrımı:** Arayüz normal kullanıcı olarak çalışır. Yönetici/root gerektiren işler ayrı bir yardımcı süreçte yapılır (Windows'ta UAC, Linux'ta pkexec, macOS'ta yetkilendirme). Böylece arayüz tarafında güvenlik açığı olsa bile sistem korunur.
- **Ertelenen kısım:** Donanım sensörleri (sıcaklık) Windows'ta kernel sürücüsü gerektiriyor ve v0.1'de yok. Zamanı gelince LibreHardwareMonitor küçük bir yan süreç olarak, SMART bilgisi için ise smartmontools (GPL-2+, üç platform) kullanılacak.

### Platform sırası
Mimari ilk günden üç platforma göre kurulur, ama **v0.1 Windows için yayınlanır.** Linux ve macOS, ortak çekirdek oturduktan sonra platform katmanları yazılarak eklenir. Windows'un tüm sürümleri desteklenir: Windows 10 (1507'den itibaren) ve 11, x64 ve ARM64. Rust'ın Windows hedefi de Windows 10 ve üstünü kapsıyor.

**Hız için:**
- Windows'ta disk taraması NTFS MFT'yi doğrudan okuyarak yapılır (WinDirStat ve WizTree yöntemi). Diğer platformlarda paralel dizin taraması kullanılır.
- Temizlik taramaları paralel çalışır (rayon).
- Arayüz asla donmaz. Rust tarafındaki işler ilerlemeyi olaylarla arayüze bildirir.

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
| **v0.1 (Windows)** | Ara adımlar: **0.1.0** iskelet (Tauri, yetki ayrımı, i18n, log, rapor) → **0.1.1** Temizlik + Ana sayfa → **0.1.2** Onarım → **0.1.3** Disk Analizi → **0.1.4** Programlar + Başlangıç |
| **v0.2** | Linux platform katmanı (temizlik, disk, programlar, başlangıç) |
| **v0.3** | macOS platform katmanı |
| **v0.4** | Gizlilik/Sadeleştirme (tweak veritabanı + geri alma + profiller) |
| **v0.5+** | Donanım/SMART, otomasyon/CLI, J bölümündeki ek fikirler |

---

## 7. Kararlar

| Konu | Karar | Durum |
|---|---|---|
| Lisans | GPL-3.0 | ✅ |
| Arayüz dili | Türkçe + İngilizce, baştan | ✅ |
| Hedef sistem | Windows 10 ve 11'in tüm sürümleri (x64 + ARM64), Linux, macOS. İlk yayın Windows | ✅ |
| Teknoloji | Rust çekirdek + Tauri 2 + React/TypeScript arayüz. C# yok | 🟡 öneri, onay bekliyor |
| v0.1 kapsamı | Temizlik + Ana sayfa, Onarım, Disk Analizi, Programlar + Başlangıç. Ek fikirler (J) sonraya | ✅ |
| Kaynak kontrol | Git + GitHub (private), `main` dalı | ✅ |

## 8. Program adı (tartışılıyor)

| # | İsim | Anlamı / gerekçe | Not |
|---|---|---|---|
| 1 | **Usta** | Türkçede bir şeyi tamir eden kişi. "Bilgisayarının ustası." Yabancılar da kolayca okur | GitHub'da bu alanda çakışma yok |
| 2 | **Arı** | Çift anlam: *arı* = temiz, saf (arı su) ve çalışkan böcek. Logosu hazır: arı | Kısa, akılda kalıcı |
| 3 | **Broom** | İngilizcede süpürge. Sürekli söylediğin "brom"la kelime oyunu | Genel bir kelime, R'da "broom" paketi var ama alan farklı |
| 4 | **Kâhya** | Evin bakımını üstlenen kişi. Bilgisayarın kâhyası | Yabancılar için "Kahya" |
| 5 | **Onar** | "Onar!" emir kipi, aynı zamanda bir Türk ismi | Kısa ve net |
| 6 | **Ferah** | Hem boş alan hem rahatlama hissi | "ferahla" adlı 1 ⭐'lık küçük bir disk temizleyici var |
| 7 | **Derli** | "Derli toplu"dan geliyor | Sevimli ama yabancılara anlamı geçmez |
| 8 | **Pırıl** | "Pırıl pırıl" temizlik | ı harfi URL ve paket adında sorun çıkarır, "Piril" yazılır |
| 9 | **Pakla** | *Pak* = temiz, "paklamak" = temizlemek | Az bilinen bir kelime |
| 10 | **Nefes** | "Bilgisayarına nefes aldır" | Duygusal bir isim, ama tamir çağrışımı zayıf |

**Öneri:** 1. Usta, 2. Arı, 3. Broom. İsim seçildikten sonra GitHub, crates.io, winget ve alan adı uygunluğu kontrol edilecek.

## 9. Hâlâ açık sorular
1. Dağıtım: tek portable EXE mi, kurulum paketi mi, ikisi birden mi? İmzalama (SignPath ücretsiz OSS imzası) düşünülüyor mu?
