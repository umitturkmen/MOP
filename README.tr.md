<p align="center">
  <img src="src/Mop.App/Assets/mop-logo.png" alt="MOP — Master of PC" width="112" height="112" />
</p>

<h1 align="center">MOP — Master of PC</h1>

<p align="center">
  <strong>Açık kaynaklı, hızlı ve sade Windows bilgisayar temizleme, onarma, disk analizi ve bakım uygulaması.</strong>
</p>

<p align="center">
  <a href="README.md">English</a> | <strong>Türkçe</strong>
</p>

<p align="center">
  <a href="https://github.com/umitturkmen/MOP/releases/latest">
    <img src="https://img.shields.io/badge/sürüm-v1.0.0%20(Stable)-FF5C28?style=flat-square" alt="Sürüm v1.0.0 Stable" />
  </a>
  <a href="https://github.com/umitturkmen/MOP/actions/workflows/ci.yml">
    <img src="https://github.com/umitturkmen/MOP/actions/workflows/ci.yml/badge.svg" alt="CI Build & Test" />
  </a>
  <a href="LICENSE">
    <img src="https://img.shields.io/badge/lisans-GPL--3.0-blue?style=flat-square" alt="GPL-3.0 Lisansı" />
  </a>
  <img src="https://img.shields.io/badge/platform-Windows%2010%20%2F%2011%20(x64)-0078D6?style=flat-square" alt="Windows 10/11 x64" />
  <img src="https://img.shields.io/badge/.NET-10%20%2B%20Avalonia%2012-512BD4?style=flat-square" alt=".NET 10 + Avalonia 12" />
</p>

---

## Neden MOP? (On Beş Ayrı Araç Yerine Tek Program)

Normalde bir Windows bilgisayarın bakımını yapmak için bir sürü ayrı program kurmanız gerekir: önbellek temizliği için biri, disk haritası için diğeri, derin program kaldırma için üçüncüsü, gizlilik ayarları için dördüncüsü, paket güncellemeleri için beşincisi, disk sağlığı ve sıcaklık sensörleri için altıncısı, Windows onarımı için PowerShell betikleri…

**MOP (Master of PC)**, açık kaynak dünyasının en sevilen Windows bakım ve onarım araçlarının en iyi özelliklerini **tek bir modern, hızlı, telemetrisiz ve tutarlı uygulamada birleştirmek** amacıyla **.NET 10** ve **Avalonia UI** ile sıfırdan geliştirildi.

Her temizlik, ayar ve onarım işlemi **şeffaflık ve geri alınabilirlik** üzerine kuruludur:
- **3 Kademeli Güvenlik Damgası** (**Güvenli** / **Tercih Meselesi** / **Güvenilir Değil**) — uygulama genelinde her maddeye özgü açıklamayla.
- **Varsayılan olarak Geri Dönüşüm Kutusu** — kalıcı silme her zaman açık onay gerektirir.
- **Her ayardan önce yedek** — gizlilik, hosts, PATH ve kayıt defteri değişiklikleri birebir geri alınabilir.
- **Kendi kendine yeterli (Self-contained) paket** — ayrıca .NET runtime kurmanıza gerek yoktur.

---

## İndirme ve Kurulum

Tüm resmi kurulum ve taşınabilir paketler [**GitHub Releases**](https://github.com/umitturkmen/MOP/releases/latest) sayfasında yayınlanır.

| Paket | Tür | Doğrudan İndirme | VirusTotal | Kimler İçin |
| --- | --- | --- | :---: | --- |
| **Windows Setup** | Kurulum Dosyası (`.exe`) | [**MOP-1.0.0-win-x64-Setup.exe**](https://github.com/umitturkmen/MOP/releases/latest/download/MOP-1.0.0-win-x64-Setup.exe) | [**0/68**](https://www.virustotal.com/gui/file/fb0e92be24891906ef918de2f89e33d06793d89376161469760dec6257063124/detection) | Çoğu kullanıcı için önerilen (`Program Files\MOP` kurulumu, Masaüstü ve Başlat Menüsü kısayolları) |
| **Portable (RAR)** | Taşınabilir Arşiv (`.rar`) | [**MOP-1.0.0-win-x64-Portable.rar**](https://github.com/umitturkmen/MOP/releases/latest/download/MOP-1.0.0-win-x64-Portable.rar) | [**1/46**](https://www.virustotal.com/gui/file/d03b0ca8d48340117dfdb2f319b5155129b620850cda3fafe2160bd0f2de160e/detection) | USB bellek ve kurulumsuz kullanım (`portable` işaret dosyası dahil) |
| **Portable (ZIP)** | Taşınabilir Arşiv (`.zip`) | [**MOP-1.0.0-win-x64-Portable.zip**](https://github.com/umitturkmen/MOP/releases/latest/download/MOP-1.0.0-win-x64-Portable.zip) | [**2/60**](https://www.virustotal.com/gui/file/c447b97cc2f0aaea78baa37982b9b54e680b4a538c9fe26f50c173dbf649ec45/detection) | WinRAR olmadan taşınabilir kullanım |
| **Doğrulama** | SHA-256 Özetleri (`.txt`) | [**SHA256SUMS.txt**](https://github.com/umitturkmen/MOP/releases/latest/download/SHA256SUMS.txt) | — | Dosya bütünlüğünü doğrulama |

> **Sistem Gereksinimleri:** Windows 10 veya Windows 11 (64-bit / `win-x64`). Onarım, MFT disk taraması, derin artık temizliği ve Windows bileşen yönetimi sırasında tekrar tekrar UAC penceresi çıkmaması için MOP açılışta yönetici izni ister.

> [!NOTE]
> **Windows SmartScreen / Antivirüs Uyarısı (Yanlış Pozitif):** MOP sürümleri şu anda ücretli bir dijital **kod imzalama sertifikası (code-signing certificate)** ile imzalanmamıştır. Bu nedenle Windows SmartScreen (*"Windows kişisel bilgisayarınızı korudu"*) veya bazı antivirüs programları kurulum dosyasını "bilinmeyen yayımcı" ya da yanlış pozitif (false positive) olarak işaretleyebilir. **MOP %100 açık kaynaklıdır, virüs veya telemetri içermez.** İndirdiğiniz dosyayı `SHA256SUMS.txt` ile doğrulayabilir, herkese açık [GitHub Actions](.github/workflows/release.yml) derlemesini inceleyebilir veya doğrudan kaynak koddan derleyebilirsiniz. SmartScreen penceresi çıkarsa **Ek bilgi → Yine de çalıştır** seçeneğiyle devam edebilirsiniz. Ayrıntılar için [SmartScreen, Antivirüs ve Doğrulama](#smartscreen-antivirüs-ve-doğrulama) bölümüne bakın.

### 1. Windows Setup ile Kurulum (Önerilen)

1. [**MOP-1.0.0-win-x64-Setup.exe**](https://github.com/umitturkmen/MOP/releases/latest/download/MOP-1.0.0-win-x64-Setup.exe) dosyasını indirin.
2. Çift tıklayın ve **Install / Yükle** butonuna basın.
3. MOP otomatik olarak `C:\Program Files\MOP` klasörüne kurulur, **Masaüstü** ve **Başlat Menüsü** kısayollarını oluşturur ve açılır.

### 2. Taşınabilir (Portable) Sürüm (`.rar` veya `.zip`)

1. [**MOP-1.0.0-win-x64-Portable.rar**](https://github.com/umitturkmen/MOP/releases/latest/download/MOP-1.0.0-win-x64-Portable.rar) (veya [**Portable.zip**](https://github.com/umitturkmen/MOP/releases/latest/download/MOP-1.0.0-win-x64-Portable.zip)) arşivini indirin.
2. İstediğiniz klasöre veya USB belleğe çıkartın.
3. `MOP.exe` dosyasını çalıştırın.

> **Taşınabilir Mod:** Portable pakette `MOP.exe` yanında boş bir `portable` dosyası bulunur. Bu dosya mevcutken ayarlar (`settings.json`) ve günlükler (`logs\`) `%LocalAppData%\MOP` yerine uygulamanın kendi `Data\` klasöründe tutulur.

### 3. Terminalden Kurulum (PowerShell)

**Setup kurulumunu indirip başlatmak için:**

```powershell
$url = "https://github.com/umitturkmen/MOP/releases/latest/download/MOP-1.0.0-win-x64-Setup.exe"
$out = "$env:TEMP\MOP-1.0.0-win-x64-Setup.exe"
Invoke-WebRequest -Uri $url -OutFile $out
Start-Process $out
```

**Portable (ZIP) sürümü `.\MOP` klasörüne indirip çıkartmak için:**

```powershell
$url = "https://github.com/umitturkmen/MOP/releases/latest/download/MOP-1.0.0-win-x64-Portable.zip"
$zip = "$env:TEMP\MOP-1.0.0-win-x64-Portable.zip"
Invoke-WebRequest -Uri $url -OutFile $zip
Expand-Archive -Path $zip -DestinationPath ".\MOP" -Force
Start-Process ".\MOP\MOP-1.0.0-Portable\MOP.exe"
```

**Dosya bütünlüğünü (SHA-256) doğrulamak için:**

```powershell
Get-FileHash .\MOP-1.0.0-win-x64-Setup.exe -Algorithm SHA256
# Çıktıyı https://github.com/umitturkmen/MOP/releases/latest/download/SHA256SUMS.txt ile karşılaştırın
```

### 4. Kaynak Koddan Derleme

Windows üzerinde [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) gerektirir:

```powershell
git clone https://github.com/umitturkmen/MOP.git
cd MOP
dotnet build Mop.slnx
dotnet test --solution Mop.slnx
```

Uygulamayı doğrudan çalıştırmak için:

```powershell
dotnet run --project src/Mop.App/Mop.App.csproj
```

Kendi kendine yeterli (`self-contained`) `win-x64` Release çıktısı almak için:

```powershell
dotnet publish src/Mop.App/Mop.App.csproj -c Release -r win-x64 --self-contained true -p:PublishAot=false -p:PublishTrimmed=false -o dist/publish-win-x64
```

---

## Özellikler

### Modern Arayüz ve Canlı Telemetri
- **Açılır/Kapanır Sol Menü** (`58px` ikon rayı ↔ `216px` geniş menü) ve altta tek tıkla **Karanlık / Aydınlık** tema geçişi.
- **Üst Canlı Telemetri Şeridi**: anlık **CPU % + sıcaklık + sparkline**, **GPU % + sıcaklık + VRAM + sparkline**, **RAM % + GB + sparkline**, **C: disk doluluğu**, **Çalışma Süresi (Uptime)** ve hızlı **Sistemi tara** butonu.
- **3 Katmanlı Etkileşimli Depolama Halkaları** (`StorageRingsControl`): Ana Sayfa ve Tarama Raporu'nda üzerine gelindiğinde veya tıklandığında ilgili bölümü seçer.

### Derin Sistem Taraması ve Güvenlik Damgaları
- **Tek Tıkla Derin Sistem Taraması**: 60fps akıcı radar animasyonu ile **7 modülü** tek seferde tarar ve kapsamlarına ayrılmış detaylı sonuç raporu sunar:
  1. Temizlik ve Uygulama Önbellekleri
  2. Onarım, Zararlı Kayıt Defteri Ayarları ve Çökme Geçmişi
  3. Disk Doluluğu ve Kırık Kısayollar
  4. Büyük Dosyalar (tüm sabit disklerdeki 500 MB+ dosyalar, ayrı grupta ve varsayılan olarak seçilmemiş)
  5. Kurulu Programlar, Bloatware ve Artıklar
  6. Başlangıç Programları ve Zamanlanmış Görevler
  7. Gizlilik Ayarları, Riskli Windows Özellikleri ve Donanım/SMART Özeti
- **3 Kademeli Güvenlik Damgaları** (tüm uygulamada):
  - **Yeşil (Güvenli):** Seçilmesi güvenlidir, yan etkisi yoktur.
  - **Sarı (Tercih Meselesi):** Kişisel tercihe bağlıdır, seçmeden önce kontrol edin.
  - **Kırmızı (Güvenilir Değil):** Yüksek etkili veya riskli olabilir — üzerine gelerek veya tıklayarak **o maddeye özgü açıklamayı** okuyabilirsiniz.

### Temizlik
- **107+ BleachBit CleanerML tanımı** + MOP'un kendi Windows ve geliştirici önbellek kuralları (`npm`, `yarn`, `pnpm`, `NuGet`, `pip`, `Gradle`, `Maven`, `Cargo`, `Go`…).
- **Tarayıcı veritabanı temizliği**: Geçmiş (yer imleri korunur), Çerezler (korunan siteler listesiyle), Otomatik Doldurma, Arama Motorları, Simgeler ve **SQLite VACUUM**.
- **Winapp2.ini desteği**: Ayarlar'dan tek tıkla indirilir; yalnızca bilgisayarınızda kurulu uygulamaları listeler.
- **Hariç tutma listesi**, Geri Dönüşüm Kutusu, Pano, JSON/INI temizliği ve zamanlanmış otomatik temizlik.

### Onarım ve Sağlık
- Tek tıkla **SFC**, **DISM**, **chkdsk**, **WMI**, **Ağ Sıfırlama**, **Windows Update ve Microsoft Store Sıfırlama**, **winget onarımı**, **Simge ve Yazı Tipi Önbelleği**, **Yazdırma Biriktiricisi**, **Disk Temizleme**, **Hazırda Bekletme**, **Ayrılmış Depolama**, **CompactOS**, **.NET NGEN**, **Defender Taraması**, **Güç Planları** (Dengeli / Yüksek / Nihai), **Boş Alan Silme** (`cipher /w`) ve **Dosya İlişkilendirme Onarımı**.
- **Belirtiye Göre Onarım Sihirbazı**: yaşadığınız sorunu seçin (İnternet, Ses, Yazıcı, Windows Update, Store, Simgeler, Programlar açılmıyor) ve adım adım onarın.
- **RepairBadTweaks**: bilinen 16 zararlı kayıt defteri ayarını tespit eder ve düzeltir.
- **Çökme / BSOD Geçmişi** görüntüleyici ve **Sistem Geri Yükleme Noktası** oluşturma.

### Disk Analizi
- **Hızlı Paralel Tarayıcı** + **NTFS MFT Doğrudan Tarama** (salt okunur).
- **Baloncuk Haritası (Space Lens)** ve **Treemap**: her dosya ve klasörde **sağ tık menüsü** (*Klasörü aç*, *Gezgin'de göster*, *Yolu kopyala*, *Kim kullanıyor?*, *Başka diske taşı*, *Sil*).
- **En Büyük Dosyalar** (CSV dışa aktarma), **Dosya Türleri**, **Kopya Dosyalar** (Geri Dönüşüm Kutusu veya NTFS Hardlink), **Boş Klasörler/Dosyalar**, **Kırık Kısayollar** ve **Regex / Joker / Boyut Arama**.
- **Taramayı Kaydet/Aç** (`.mopscan`), **NTFS Sıkıştırma**, **Güvenli Silme**, **Klasörü Başka Diske Taşıma** (geri alınabilir junction) ve **Restart Manager ile "Kim Kullanıyor?"**.
- **Dosya Sağlığı**: bozuk dosyalar, yanlış uzantılar, sorunlu dosya adları ve **kayıpsız JPEG EXIF/GPS temizleme**.
- **Benzer Medya**: yerleşik dHash benzer resim bulucu, aynı müzikler ve isteğe bağlı `czkawka_cli` ile benzer videolar.
- **Silinmiş Dosya Kurtarma**: MFT üzerinden salt okunur tarama ve yalnızca farklı sürücüye güvenli kurtarma.

### Programlar (BCU Tarzı) ve Uygulama Yükle
- **Bulk Crap Uninstaller (BCU) tarzı arayüz ve işlevsellik**:
  - Sol arama/karşılaştırma/hedef özellik/ters çevirme + Süz filtreleri (Microsoft gizle, kayıtsız uygulamalar, sistem bileşenleri, korunanlar, güncellemeler, Store, Steam, paket yöneticileri, bloatware).
  - Gruplama, dijital sertifika doğrulama, başlangıç çapraz kontrolü, alt boyut treemap şeridi, özellikler paneli ve sağ tık menüsü.
  - **Normal ve Sessiz Toplu Kaldırma** + **Derin Artık Tarama ve Temizleme** (`Program Files`, `AppData\Local / LocalLow / Roaming`, `HKCU / HKLM` kayıt defteri, yetim başlangıç kayıtları, servisler, zamanlanmış görevler ve kırık kısayollar).
- **Çoklu Paket Yöneticisi Desteği**: **winget**, **Scoop**, **Chocolatey**, **pip** ve **npm** global paketlerini listeleme, güncelleme ve kaldırma.
- **Uygulama Yükle**: `winutil` kataloğundan `winget` ile toplu sessiz kurulum.

### Windows Özellikleri
- DISM üzerinden **WSL**, **Windows Sandbox**, **Hyper-V**, **.NET 3.5** ve 14+ Windows bileşenini açıp kapatma.
- **Kullanıcı Klasörlerini Taşıma** (Known Folders) ve **Varsayılan Uygulamalar**.
- **Temiz Kurulum `autounattend.xml` Oluşturucu**.
- **Tehlikeli Bölge**: Microsoft Edge kaldırma (Win11Debloat yöntemi, risk listesi + onay kutusu; `winget` ile geri yüklenebilir).

### Başlangıç, Zamanlanmış Görevler ve Sağ Tık Menüsü
- **Başlangıç Programları** (Windows Görev Yöneticisi onay mekanizmasıyla).
- **Zamanlanmış Görevler** (aç/kapat, çalıştır, sil — silmeden önce otomatik XML yedeği).
- **Sağ Tık Menüsü Yöneticisi** (üçüncü parti öğeleri silmeden devre dışı bırakma), `Win+R` komutları ve masaüstü kısayolları.

### Gizlilik ve Sistem Ayarları
- Win11Debloat ve MOP'un kendi ayarlarını birleştiren **90+ geri alınabilir ayar** (Windows telemetrisi, reklamlar, Copilot/Recall, Office ve NVIDIA telemetrisi, Edge sadeleştirme, HAGS, MPO, UAC her zaman bildir, 9 servis profili).
- Tek tıkla **Önerilenleri Seç**, uygulamadan önce tam yedekleme ve **birebir geri alma**.

### Ağ
- **DNS Seçici** (Cloudflare, Google, Quad9, AdGuard, OpenDNS) + **Windows 11 DNS-over-HTTPS (DoH)** şablon desteği ve canlı gecikme ölçümü.
- **Ping**, **hosts Dosyası Düzenleyici** (yedekli), **Telemetri Engelleme** ve **Uygulama Güvenlik Duvarı**.

### Donanım ve Sistem
- **Sistem Özeti**, **Disk SMART Sağlığı** (CrystalDiskInfo değerleri), **Pil Raporu**, **Windows 11 Uyumluluk Kontrolü** ve **Sistem Raporu**.
- **Canlı Donanım Sensörleri** (sıcaklık, fan, voltaj) ve **Canlı Disk I/O İzleyici**.
- **Kullanıcı ve Sistem `PATH` Düzenleyici** (eksik ve yineleyen yolları işaretler, kaydetmeden önce yedek alır).

### Ayarlar, Profiller ve Komut Satırı (CLI)
- **Dil**: Türkçe & İngilizce (`TR` / `EN`), **Tema**: Karanlık / Aydınlık / Sistem.
- **Profiller**: Minimal / Standart / Gelişmiş hazır profilleri ve JSON Dışa/İçe Aktarma.
- **Destek Paketi (`.zip`)**: günlükler, `settings.json` ve sistem raporunu kullanıcı yollarını maskeleyerek tek arşivde toplar.
- **Komut Satırı**:
  ```powershell
  MOP.exe clean --dry-run      # Hiçbir şey silmeden temizlik önizlemesi
  MOP.exe clean                # Seçili temizliği çalıştır
  MOP.exe repair <id>          # Belirli bir onarımı çalıştır
  MOP.exe schedule             # Zamanlanmış temizliği tetikle
  MOP.exe --page disk          # Doğrudan belirli bir sayfada aç
  ```

---

## Ekran Görüntüleri

| Ana Sayfa (Koyu) | Temizlik |
| :---: | :---: |
| ![Ana Sayfa](docs/screenshots/ana-sayfa-koyu.jpg) | ![Temizlik](docs/screenshots/temizlik.jpg) |

| Disk Analizi | Programlar |
| :---: | :---: |
| ![Disk Analizi](docs/screenshots/disk-analizi.jpg) | ![Programlar](docs/screenshots/programlar.jpg) |

| Onarım | Donanım |
| :---: | :---: |
| ![Onarım](docs/screenshots/onarim.jpg) | ![Donanım](docs/screenshots/donanim.jpg) |

---

## Mimari ve Güvenlik

```text
Mop.slnx
├── src/Mop.Core              # Platformdan bağımsız çekirdek (CleanerML, Disk Analizi, Ayarlar, Yerelleştirme)
├── src/Mop.Platform.Windows  # Windows katmanı (Kayıt Defteri, P/Invoke, DISM, MFT, Restart Manager, winget)
├── src/Mop.App               # Avalonia 12 masaüstü arayüzü (MVVM, F3 Telemetri Rayı, Depolama Halkaları)
└── tests/Mop.Tests           # 284+ otomatik xUnit v3 testi
```

- **PathGuard**: Her silme işlemi `PathGuard` güvenlik kapısından geçer; sembolik bağlantılara (junction/symlink) girilmez ve hariç tutma kuralları her zaman geçerlidir.
- **Sıfır Telemetri**: MOP arka planda internete bağlanmaz ve veri toplamaz. Ağ istekleri yalnızca siz Winapp2 indirdiğinizde, paket yöneticisiyle uygulama kurduğunuzda veya DNS gecikmesi ölçtüğünüzde yapılır.

---

## SmartScreen, Antivirüs ve Doğrulama

Resmi MOP sürüm dosyaları şu anda **dijital olarak imzasızdır** (ücretli bir Windows Authenticode kod imzalama sertifikası bulunmamaktadır). MOP yönetici izni isteyen ve kayıt defteri/sistem bakımı yapan yeni, bağımsız bir açık kaynak uygulama olduğu için Windows SmartScreen (*"Windows kişisel bilgisayarınızı korudu"*) veya bazı antivirüslerin sezgisel taramaları uyarı gösterebilir.

- **Virüs değildir (Yanlış Pozitif / False Positive):** MOP hiçbir zararlı yazılım, reklam veya telemetri içermez. Tüm kaynak kod **GPL-3.0** lisansı altında bu depoda herkese açıktır ve incelenebilir.
- **Uyarı neden çıkıyor?** Windows SmartScreen, bir uygulamanın güvenilirliğini ya pahalı ticari kod imzalama sertifikalarına ya da zamanla oluşan yüksek indirme sayısına göre belirler. MOP daha geniş bir topluluk kullanımına ulaşana veya açık kaynak kod imzalama sertifikası alana kadar Windows imzasız dosyaları "Bilinmeyen yayımcı" olarak işaretler.
- **SmartScreen uyarısını geçme:** *"Windows kişisel bilgisayarınızı korudu"* ekranı çıkarsa **Ek bilgi**'ye tıklayıp **Yine de çalıştır** butonuna basabilirsiniz.
- **Dosyaları nasıl doğrulayabilirsiniz?**
  - Herkese açık **VirusTotal** tarama raporlarını inceleyin: [Setup `.exe` (0/68)](https://www.virustotal.com/gui/file/fb0e92be24891906ef918de2f89e33d06793d89376161469760dec6257063124/detection) · [Portable `.rar` (1/46 — genel ML arşiv yanlış pozitifi)](https://www.virustotal.com/gui/file/d03b0ca8d48340117dfdb2f319b5155129b620850cda3fafe2160bd0f2de160e/detection) · [Portable `.zip` (2/60 — genel ML/MSIL yanlış pozitifleri)](https://www.virustotal.com/gui/file/c447b97cc2f0aaea78baa37982b9b54e680b4a538c9fe26f50c173dbf649ec45/detection).
  - İndirdiğiniz dosyanın SHA-256 özetini [`SHA256SUMS.txt`](https://github.com/umitturkmen/MOP/releases/latest/download/SHA256SUMS.txt) ile karşılaştırın.
  - Herkese açık derleme sürecini [`.github/workflows/release.yml`](.github/workflows/release.yml) dosyasından inceleyin.
  - Dilerseniz .NET 10 SDK ile [kaynak koddan kendiniz derleyin](#4-kaynak-koddan-derleme).
- **Gizlilik Politikası:** Bu program, kullanıcı veya programı kuran/çalıştıran kişi tarafından açıkça talep edilmedikçe diğer ağ sistemlerine herhangi bir bilgi aktarmaz.

---

## Lisans ve Referans Alınan Projeler (Credits)

MOP, **GNU General Public License v3.0** ([LICENSE](LICENSE)) ile lisanslanmıştır.

MOP, Windows açık kaynak ekosistemindeki en iyi araçların fikirlerini ve gücünü tek çatı altında toplamak için geliştirildi. Aşağıdaki projelerin geliştiricilerine ve topluluklarına teşekkür ederiz:

| Proje | Lisans | MOP'a Kattığı Değer / Referans |
| --- | --- | --- |
| [**BleachBit**](https://github.com/bleachbit/bleachbit) | GPL-3.0 | 107+ CleanerML temizlik tanımı, Winapp2 okuyucu yaklaşımı, güvenli silme ve boş alan silme |
| [**WinDirStat**](https://github.com/windirstat/windirstat) | GPL-3.0 | Treemap görselleştirmesi, NTFS MFT hızlı tarama, kopya dosya ve silinmiş dosya kurtarma fikirleri |
| [**Bulk Crap Uninstaller (BCU)**](https://github.com/Klocman/Bulk-Crap-Uninstaller) | Apache-2.0 | Program kaldırma arayüzü, filtre yan çubuğu, sertifika kontrolü, sessiz toplu kaldırma ve derin artık temizliği akışı |
| [**ChrisTitusTech / winutil**](https://github.com/ChrisTitusTech/winutil) | MIT | Derlenmiş winget uygulama kataloğu, hazır profiller (Minimal/Standart/Gelişmiş) ve sistem ayarı fikirleri |
| [**Raphire / Win11Debloat**](https://github.com/Raphire/Win11Debloat) | MIT | Güncel Windows 10/11 gizlilik ve sadeleştirme kayıt defteri ayarları (Copilot/Recall, reklamlar, telemetri, Edge kaldırma) |
| [**Devolutions / UniGetUI**](https://github.com/Devolutions/UniGetUI) | MIT | Çoklu paket yöneticisi mimarisi (`winget`, `Scoop`, `Chocolatey`, `pip`, `npm`) ve Avalonia + yetkili yardımcı süreç yapısı |
| [**qarmin / czkawka**](https://github.com/qarmin/czkawka) | MIT | Kopya dosyalar, benzer resim/müzik/video, boş klasörler, bozuk dosyalar ve yanlış uzantı kontrolleri |
| [**hellzerg / optimizer**](https://github.com/hellzerg/optimizer) | GPL-3.0 | DNS seçici, hosts düzenleyici, başlangıç yönetimi, dosya kilidi tespiti ve sistem ayarları |
| [**itsfatduck / optimizerDuck**](https://github.com/itsfatduck/optimizerDuck) | GPL-3.0 | 3 kademeli güvenlik/risk damgaları (Güvenli / Tercih Meselesi / Güvenilir Değil) ve işlem öncesi yedekleme yaklaşımı |
| [**farag2 / Sophia Script**](https://github.com/farag2/Sophia-Script-for-Windows) ve [**SophiApp**](https://github.com/Sophia-Community/SophiApp) | MIT | Birebir geri alınabilir Windows ayarları ve zamanlanmış bakım görevleri |
| [**LibreHardwareMonitor**](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) | MPL-2.0 | Canlı donanım sensörleri (CPU/GPU sıcaklık, fan, voltaj) ve SMART veri okuma |
| [**CrystalDiskInfo**](https://github.com/hiyohiyo/CrystalDiskInfo) | MIT | Disk SMART sağlık puanı ve öznitelik yorumlama mantığı |
| [**bmrf / Tron**](https://github.com/bmrf/tron) | MIT | Kanıtlanmış Windows onarım sırası (WMI, DISM, SFC, chkdsk, ağ ve Windows Update sıfırlama) |
| [**builtbybel / Bloatynosy**](https://github.com/builtbybel/Bloatynosy) | MIT | Veriye dayalı ayar (tweak) şeması (kontrol et, uygula, geri al, OS filtresi) |
| [**MoscaDotTo / Winapp2**](https://github.com/MoscaDotTo/Winapp2) | CC BY-SA 4.0 | İsteğe bağlı topluluk destekli genişletilmiş temizlik kuralları (Ayarlar'dan indirilir) |
| [**zoicware / RepairBadTweaks**](https://github.com/zoicware/RepairBadTweaks) | MIT | Üçüncü parti "optimizer" araçlarının bozduğu 16 zararlı kayıt defteri ayarını tespit etme ve düzeltme |
| [**privacy.sexy**](https://github.com/undergroundwires/privacy.sexy) | AGPL-3.0 | Geri alınabilir gizlilik sıkılaştırma yaklaşımı için kavramsal referans (kod kopyalanmadı) |
| [**Winhance**](https://github.com/memstechtips/Winhance) ve [**WindowsCleaner**](https://github.com/darkmatter2048/WindowsCleaner) | Özel / Ticari Değil | Yalnızca kavramsal arayüz/işlev ilhamı — sıfır kod kullanıldı |
