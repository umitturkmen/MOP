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

## 3. Teknoloji önerisi

| Seçenek | Artı | Eksi |
|---|---|---|
| **C# / .NET 10 + WPF (Fluent tema)** ✅ öneri | Ekosistemin yarısı C#: BCU, LibreHardwareMonitor, optimizer, optimizerDuck, Bloatynosy, UniGetUI kodları doğrudan kullanılabilir. Windows API'lerine (WMI, registry, COM, winget COM API) en kolay erişim. Tek dosya EXE | Self-contained EXE yaklaşık 70–100 MB. Framework-dependent seçilirse yaklaşık 5 MB ama .NET runtime gerekir |
| Rust + Tauri | Küçük (yaklaşık 10 MB), çok hızlı. czkawka çekirdeği Rust | C# kütüphanelerinin hiçbiri kullanılamaz, WMI/COM işleri zahmetli, web arayüzü |
| PowerShell + WPF (winutil gibi) | En hızlı prototip | Yavaş, antivirüsler sık işaretliyor, büyük projede bakımı zor |

### Hibrit: C# + WPF ve Rust çekirdek (önerilen yapı)

Kullanıcının sorusu üzerine değerlendirdim: hibrit yapı mantıklı, ama **Rust sadece gerçekten hız gereken yerde** kullanılmalı.

```
PcUtility.App      (C# WPF)      arayüz, ayarlar, raporlar
PcUtility.Core     (C#)          temizlik motoru, tweak'ler, onarım, programlar, WMI/registry/COM
pcu_native.dll     (Rust, cdylib) MFT tarama, kopya dosya hash'leme, benzer resim
        ▲  C ABI + P/Invoke (Cysharp/csbindgen ile C# bağları otomatik üretilir)
```

- **Rust'ın kazandırdığı:**
  - Disk analizi ve kopya dosya tarafında czkawka çekirdeğinin (MIT) algoritmaları doğrudan kullanılabilir.
  - Milyonlarca dosyada bellek kullanımı düşük kalır.
- **Bedeli:**
  - İki derleme zinciri gerekir (cargo + dotnet).
  - FFI sınırında hata ayıklamak zorlaşır.
  - Temizlik, registry ve WMI gibi işler zaten I/O ağırlıklı, Rust buralara hız katmaz.
- **Karar önerisi:**
  - v0.1 tamamen C# olsun.
  - Disk Analizi modülü baştan `IDiskScanner` arayüzünün arkasına yazılsın.
  - Rust DLL, disk analizine gelince ölçerek eklensin. Hedef: 1 milyon dosyalık C: diski 5 saniyenin altında taransın.
  - C# sürümü bu hedefi tutturursa Rust'a hiç gerek kalmayabilir. Tutturamazsa arayüz değişmeden Rust'a geçilir.

**Hız için:**
- Disk taraması NTFS MFT'yi doğrudan okuyarak yapılır (WinDirStat ve WizTree yöntemi, saniyeler sürer).
- Temizlik taramaları paralel çalışır.
- Arayüz asla donmaz, her iş arka planda çalışır.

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

### J. Ek fikirler (ikinci tur beyin fırtınası)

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

## 6. Önerilen yol haritası

| Sürüm | İçerik | Neden bu sırada |
|---|---|---|
| **v0.1** | Uygulama iskeleti (yönetici yetkisi, tema, log, rapor), Temizlik motoru (CleanerML + sistem/tarayıcı/geliştirici), Ana sayfa taraması | En çok kullanılan ve en görünür fayda |
| **v0.2** | Onarım modülü (SFC/DISM/ağ/WU/Store), geri yükleme noktası | Basit ama "tamir" vaadinin özü |
| **v0.3** | Disk analizi (MFT tarama + treemap + kopya dosya) | En zor teknik parça, motor oturduktan sonra |
| **v0.4** | Programlar (kaldırma + artık tarama + winget güncelleme), Başlangıç yöneticisi | |
| **v0.5** | Gizlilik/Sadeleştirme (tweak veritabanı + geri alma + profiller) | En riskli modül, güvenlik altyapısı hazır olunca |
| **v0.6** | Donanım/SMART, otomasyon, CLI | |

---

## 7. Kararlar

| Konu | Karar | Durum |
|---|---|---|
| Lisans | GPL-3.0 | ✅ kararlaştı |
| Arayüz dili | Türkçe + İngilizce, baştan | ✅ kararlaştı |
| Teknoloji | C# .NET 10 + WPF. Rust çekirdek (`pcu_native.dll`) disk analizinde ölçüme göre eklenecek | 🟡 öneri, onay bekliyor |
| İlk sürüm kapsamı | Temizlik + Ana sayfa, Onarım, Disk Analizi, Programlar + Başlangıç | ✅ kararlaştı. v0.1 büyüdüğü için kendi içinde ara kilometre taşlarına bölünecek |
| Kaynak kontrol | Git + GitHub, `main` dalı. `research/` ve hazır binary'ler repoya girmez | ✅ kararlaştı |

## 8. Hâlâ açık sorular
1. Hedef sistem: sadece Windows 10 22H2+ ve 11 (x64 + ARM64) mı?
2. Program adı? ("PcUtility" çalışma adı)
3. Dağıtım: tek portable EXE mi, kurulum paketi mi, ikisi birden mi? İmzalama (SignPath ücretsiz OSS imzası) düşünülüyor mu?
