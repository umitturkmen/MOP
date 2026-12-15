# MOP — Özellik envanteri

İncelenen 19 projedeki özelliklerin MOP'taki karşılığı. Amaç: hepsinin en iyisini tek programda toplamak ve neyin bittiğini, neyin sırada olduğunu tek yerden izlemek.

**Durum işaretleri**

| İşaret | Anlamı |
|---|---|
| ✅ | Yapıldı |
| 🔨 | Şu an yapılıyor |
| 🔜 | v0.1 içinde |
| 📅 | Sonraki bir sürümde (sürüm belirtilmiş) |
| ⛔ | Bilinçli olarak yok (gerekçesiyle) |

Kaynak kısaltmaları:

| Kısaltma | Proje |
|---|---|
| BB | BleachBit |
| W2 | Winapp2 |
| WDS | WinDirStat |
| CZ | czkawka |
| BCU | Bulk Crap Uninstaller |
| UGU | UniGetUI |
| CTT | ChrisTitusTech/winutil |
| W11D | Win11Debloat |
| SOP | Sophia Script / SophiApp |
| PS | privacy.sexy |
| OPT | optimizer |
| ODK | optimizerDuck |
| WH | Winhance (sadece fikir, kodu kullanılamaz) |
| BN | Bloatynosy |
| TRON | Tron |
| RBT | RepairBadTweaks |
| LHM | LibreHardwareMonitor |
| CDI | CrystalDiskInfo |
| WC | WindowsCleaner (sadece fikir, kodu kullanılamaz) |

---

## Temel altyapı
| Özellik | Kaynak | Durum |
|---|---|---|
| Türkçe + İngilizce arayüz, açık/koyu tema | OPT, UGU | ✅ v0.1.0 |
| Yönetici izniyle çalışma (`requireAdministrator`) + yetkili alt süreçler | UGU | ✅ v0.6.1 |
| Yeşil / Sarı / Kırmızı güvenlik damgaları (maddeye özel açıklamalı) | MOP | ✅ v0.6.1 |
| Animasyonlu kapsamlı sistem taraması ve kapsam bazlı sonuç ekranı | MOP | ✅ v0.6.1 |
| Günlük log dosyaları | Hepsi | ✅ v0.1.0 |
| İşlem raporu (ne yapıldı, ne atlandı, ne yeniden başlatma istiyor) | BN, TRON | ✅ v0.1.1 (temizlik raporu) |
| Geri yükleme noktası oluşturma | CTT, ODK, TRON, W11D | ✅ v0.1.2 |
| Komut satırı (`mop clean`, `mop repair`) ve sessiz çalıştırma | BB, OPT, W11D, TRON | ✅ v0.4 (`MOP.exe clean [--dry-run] [--admin]`, `repair <görev>`, `schedule`) |
| Profil/ön ayar dosyası ile çalıştırma (Minimal/Standart/Gelişmiş) | CTT, OPT, W11D | ✅ v0.5 (Ayarlar'da Minimal/Standart/Gelişmiş hazır profilleri ve JSON dışa/içe aktarma) |
| Otomatik güncelleme kontrolü (isteğe bağlı) | OPT, UGU | ✅ v0.6 (Ayarlar'da GitHub Releases elle ve isteğe bağlı açılışta kontrol) |
| Taşınabilir (portable) mod | BB, UGU, WDS | ✅ v0.4 (EXE yanında "portable" dosyası) |

## Temizlik
| Özellik | Kaynak | Durum |
|---|---|---|
| CleanerML motoru (dosya silme: file, glob, walk.all, walk.files, walk.top; regex filtreleri) | BB | ✅ v0.1.1 |
| BleachBit'in Windows temizleyicileri (62 uygulama) | BB | ✅ v0.1.1 |
| Registry değeri/anahtarı silen temizleyiciler (winreg) | BB | ✅ v0.1.1 |
| Silmeden önce önizleme (dosya sayısı, boyut) | BB, ODK | ✅ v0.1.1 |
| Sistem: kullanıcı ve Windows Temp, Windows Update indirmeleri, Delivery Optimization, hata raporları (WER), crash dump, Windows logları, kurulum artıkları, küçük resim ve gölgelendirici önbelleği, Geri Dönüşüm Kutusu | BB, ODK, OPT, SOP, TRON, WC | ✅ v0.1.1 |
| Geliştirici önbellekleri: npm, pnpm, yarn, NuGet, pip, Gradle, Maven, Cargo, Go, Dart/Flutter, Composer, node-gyp, Electron | BB, WC | ✅ v0.1.1 |
| Çalışan uygulama uyarısı (ör. Chrome açıkken) | BB | ✅ v0.1.1 |
| Bağlantıları (junction/symlink) asla takip etmeme, kritik klasör koruması | BB | ✅ v0.1.1 |
| Tarayıcı geçmişi/çerez/otomatik doldurma (SQLite içinden satır silme) | BB | ✅ v0.5 |
| "Giriş yaptığım siteleri koru" çerez beyaz listesi | BB, TRON | ✅ v0.5 |
| SQLite veritabanı küçültme (vacuum) | BB | ✅ v0.5 |
| JSON/INI içinden kayıt silme | BB | ✅ v0.1.1 |
| Winapp2.ini desteği (4.000+ uygulama, isteğe bağlı indirme) | W2, BB, WC | ✅ v0.5 (Ayarlar'dan indirilir; sadece kurulu uygulamalar, hiçbiri varsayılan seçili değil; bu bilgisayarda 183 giriş) |
| Bileşen deposu temizliği (`DISM /StartComponentCleanup`) | CTT, TRON, SOP | ✅ v0.1.2 |
| Windows.old ve eski kurulum dosyaları | ODK, SOP | ✅ v0.4 (Onarım → Alan kazan → Windows Disk Temizleme) |
| Hariç tutma listesi (bu klasöre dokunma) | BB | ✅ v0.4 (yetkili temizlikte de geçerli) |
| Güvenli silme (shred) ve boş alanı silme | BB | ✅ v0.5 (Disk analizinde "Güvenli sil"; boş alan silme Onarım > Güvenlik'te, cipher /w) |
| Zamanlanmış otomatik temizlik | SOP, WC, OPT | ✅ v0.4 (Ayarlar ya da `MOP.exe schedule weekly`) |
| Sürücü deposu (DriverStore) eski paket temizliği | DriverStoreExplorer fikri | ✅ v0.4 (Windows'un "Device Driver Packages" temizleyicisiyle) |
| Hazırda bekletme dosyası, Reserved Storage, CompactOS | CTT, ODK | ✅ v0.4 |
| Programı başka diske taşıma (junction) | WC (fikir) | ✅ v0.5 (Disk analizinde klasör → başka sürücü, yerine junction; geri taşınabilir) |
| DNS önbelleği temizliği | BB, OPT | ✅ v0.1.2 |
| Pano temizliği | BB | ✅ v0.4 |

## Onarım
| Özellik | Kaynak | Durum |
|---|---|---|
| DISM RestoreHealth + SFC, canlı çıktı | CTT, TRON | ✅ v0.1.2 |
| chkdsk taraması / açılışa zamanlama | TRON | ✅ v0.1.2 |
| Windows Update sıfırlama | CTT | ✅ v0.1.2 |
| Ağ sıfırlama (winsock, TCP/IP, DNS, proxy) | CTT, TRON, OPT | ✅ v0.1.2 |
| Microsoft Store ve winget onarımı | CTT | ✅ v0.1.2 |
| WMI deposu doğrulama/onarım | TRON | ✅ v0.1.2 |
| Simge/küçük resim/font önbelleğini yeniden oluşturma | (genel) | ✅ v0.1.2 |
| Yazdırma kuyruğu sıfırlama | (genel) | ✅ v0.1.2 |
| Bozuk tweak onarımı (bcdedit, HPET, timer, Spectre, SvcHostSplit, Win32PrioritySeparation, SysMain, WER, MMCSS…) | RBT | ✅ v0.1.2 |
| Defender hızlı tarama ve imza güncelleme | TRON | ✅ v0.1.2 |
| Sayfa dosyası ve güç planını varsayılana döndürme, saat eşitleme | TRON | ✅ v0.1.2 |
| .NET önbelleğini yeniden derleme (ngen) | TRON | ✅ v0.4 |
| Dosya ilişkilendirme onarımı (.exe, .lnk, .bat) | TRON | ✅ v0.5 (Onarım > Sistem; ayrıca "Programlar açılmıyor" belirtisi) |
| "Neden çöktü?" mavi ekran/olay günlüğü analizi | (ek fikir) | ✅ v0.4 (mavi ekran kodu + sade açıklama, beklenmedik kapanma, program çökmeleri) |
| Sorun çözme sihirbazları (internet yok, ses yok…) | (ek fikir) | ✅ v0.5 (Onarım > Belirtiye göre: internet, ses, yazıcı, Windows Update, Store, simgeler, programlar) |
| Destek paketi (sistem özeti + loglar zip) | TRON | ✅ v0.5 (Donanım'dan sistem raporu + Ayarlar'dan destek paketi zip: günlükler, ayarlar, sistem raporu; kişisel yollar maskelenir) |

## Disk analizi
| Özellik | Kaynak | Durum |
|---|---|---|
| Silme yerine Geri Dönüşüm Kutusu'na taşıma, Gezgin'de gösterme | WDS | ✅ v0.1.3 |
| NTFS MFT ile hızlı tarama, birden çok sürücü | WDS | ✅ v0.5 (paralel tarama + yönetici onaylı salt okunur NTFS MFT doğrudan okuma) |
| Treemap, klasör ağacı, dosya türü dağılımı | WDS | ✅ v0.1.3 |
| En büyük dosyalar/klasörler | WDS, CZ | ✅ v0.1.3 |
| Kopya dosyalar (boyut → kısmi hash → tam hash), hardlink'e çevirme | CZ, WDS | ✅ v0.5 (Geri Dönüşüm Kutusu'na taşıma ya da hardlink'e çevirme) |
| Boş klasörler, boş dosyalar, kırık linkler | CZ | ✅ v0.5 (kırık kısayollar: Masaüstü, Başlat menüsü ve taranan klasör) |
| Geçici dosyalar (desen ile) | CZ | ✅ Temizlik modülünde |
| Arama/filtre (ad, boyut, tür, sahibi, regex) | WDS | ✅ v0.5 (ad, joker, düzenli ifade, en az boyut, tür; dosya sahibi ⛔: her dosya için güvenlik bilgisi okumak taramayı çok yavaşlatır) |
| Taramayı kaydet/yükle (CSV/JSON) | WDS | ✅ v0.5 (en büyük dosyalar CSV; tam tarama .mopscan olarak kaydedilip açılır) |
| NTFS sıkıştırma | WDS | ✅ v0.5 (açık klasörü sıkıştır / aç, compact.exe) |
| Benzer resim/video, aynı müzik | CZ | ✅ v0.5 (Disk analizi → Benzer medya: yerleşik 64-bit dHash ile benzer resimler, ID3v1/ad ile aynı müzikler; video ve müzik için czkawka_cli yan süreç desteği) |
| Bozuk dosyalar, yanlış uzantılar, sorunlu dosya adları, EXIF silme | CZ | ✅ v0.5 (Disk analizi → Dosya sağlığı sekmesi: başlık baytlarına göre uzantı, bozuk resim/ZIP/PDF, uzun/sorunlu adlar, kayıpsız JPEG EXIF/GPS temizleme) |
| Silinmiş dosya kurtarma | WDS | ✅ v0.5 (Disk analizi → Silinmiş dosyalar sekmesi: MFT'den salt okunur tarama, yalnızca başka sürücüye kurtarma) |
| Bulut depolama analizi, izin raporu | WDS | ⛔ ev kullanıcısı için gereksiz |

## Programlar
| Özellik | Kaynak | Durum |
|---|---|---|
| Win32, Store (AppX), winget, Steam programlarını tek listede gösterme | BCU, UGU | ✅ v0.5 (Steam oyunları kütüphane kaydından, gerçek boyutlarıyla) |
| Toplu ve sessiz kaldırma | BCU | ✅ v0.1.4 (MSI, Inno, NSIS sessiz; diğerleri kendi penceresiyle) |
| Kaldırma sonrası artık tarama (klasör, registry, başlangıç, servis) | BCU | ✅ v0.5 (hedefi kalmamış başlangıç kayıtları ve servisler; silmeden önce yeniden doğrulanır) |
| "Muhtemel bloatware" etiketi | BCU, TRON | ✅ v0.1.4 (Win11Debloat önerileri, TR/EN) |
| winget ile güncellemeler, "hepsini güncelle" | UGU, CTT | ✅ v0.1.4 |
| Önceden yüklü uygulamaları (AppX) kaldırma | W11D, CTT, SOP, BN | ✅ v0.1.4 (Programlar → Önceden yüklü filtresi) |
| Küratörlü uygulama kataloğu ile toplu kurulum | CTT (241 uygulama), OPT, WH | ✅ v0.4 (Uygulama yükle sayfası, winget ile sessiz) |
| Scoop, Chocolatey, pip, npm gibi diğer paket yöneticileri | UGU | ✅ v0.5 (kurulu olanlar Programlar'da ek kaynak olarak listelenir, güncellenir ve kaldırılır) |
| Windows isteğe bağlı özellikleri (WSL, Sandbox, Hyper-V, .NET 3.5) | CTT, W11D, WH | ✅ v0.5 (14 bileşen; SMB1, PowerShell 2.0, Recall için "kapalı kalsın" önerisi) |
| OneDrive ve Edge kaldırma | CTT, W11D, SOP | ✅ v0.5 (OneDrive Programlar listesinden; Edge "Tehlikeli bölge"de, riskleri okuduğunu onaylayınca, Win11Debloat yöntemiyle; profil silinmez, winget ile geri yüklenir) |

## Başlangıç ve arka plan
| Özellik | Kaynak | Durum |
|---|---|---|
| Başlangıç programları (Run, Startup klasörü) aç/kapat, konumu aç | OPT, ODK | ✅ v0.1.4 (Görev Yöneticisi yöntemi, silmeden) |
| Zamanlanmış görevler: çalıştır, durdur, aç/kapat, sil | ODK | ✅ v0.5 (Microsoft dışı görevler; silmeden önce XML yedeği) |
| Servisler: hazır güvenli profiller, geri alınabilir | CTT, OPT | ✅ v0.5 (9 servis grubu Gizlilik sayfasında "Servisler" kategorisinde; önce yedek, birebir geri alma; olmayan servise dokunulmaz) |
| Sağ tık menüsü yöneticisi | ContextMenuManager fikri, OPT | ✅ v0.5 (üçüncü parti komutlar ve kabuk uzantıları; silmeden kapatılır) |
| Çalıştır komutlarına özel komut ekleme, masaüstü menüsüne öğe ekleme | OPT | ✅ v0.5 (Win+R komutu ve masaüstü sağ tık öğesi; sadece MOP'un eklediklerini siler) |

## Gizlilik ve sadeleştirme (tweak'ler)
Win11Debloat'ın 92 registry ayarı (Windows sürümüne göre süzülür, TR/EN metinleriyle). Her ayar uygulanmadan önce dokunduğu tüm değerlerin ve silinen anahtarların yedeği alınır; geri alma bu yedeğe birebir döner. Uygulamadan önce geri yükleme noktası oluşturulur. Başta planlanan ve hâlâ geçerli olan yapı: kontrol, uygula ve geri al adımları; risk seviyesi; OS filtresi; yeniden başlatma gereği. Format Bloatynosy'nin veri yaklaşımını, içerik W11D, CTT, SOP, PS ve ODK'nin listelerini temel alır.

| Özellik grubu | Kaynak | Durum |
|---|---|---|
| Telemetri, tanılama verisi, etkinlik geçmişi, reklam kimliği, konum | W11D, CTT, SOP, PS, OPT, ODK | ✅ v0.2 |
| İpuçları, öneriler, kilit ekranı ve Ayarlar reklamları, Spotlight | W11D, CTT, SOP | ✅ v0.2 |
| Copilot, Recall, Click to Do, AI servisi; Edge/Chrome/Paint/Notepad AI | W11D, CTT, ODK | ✅ v0.2 (registry kısmı; Copilot uygulamasını kaldırma Programlar'dan) |
| Bing araması, Store önerileri, web araması | W11D, CTT, ODK | ✅ v0.2 |
| Windows Update davranışı (erteleme, otomatik yeniden başlatma, sürücü güncellemesi, Delivery Optimization) | W11D, CTT, OPT | ✅ v0.2 |
| Görev çubuğu, Başlat menüsü, Gezgin ayarları (hizalama, widget, eski sağ tık menüsü, uzantıları göster…) | W11D, CTT, ODK, SOP, WH | ✅ v0.2 |
| Oyun ayarları (Game Mode, Game Bar, HAGS, MPO, fare ivmesi) | ODK, CTT, W11D | ✅ v0.5 (Game Bar/DVR, fare ivmesi, HAGS, MPO) |
| Güç ayarları (hızlı başlatma, hazırda bekletme, USB askıya alma, güç planları) | ODK, CTT, W11D | ✅ v0.5 (hızlı başlatma, modern bekleme ağı; Dengeli / Yüksek / Nihai performans planları Onarım'da) |
| Office, NVIDIA, Edge, Brave telemetri/şişkinlik | OPT, TRON, CTT, W11D | ✅ v0.5 (Office ve NVIDIA telemetrisi, Edge sadeleştirme; Brave ve Edge reklamları Win11Debloat'tan) |
| Üretici uygulamalarının otomatik kurulumunu engelleme (Razer, Logitech, Armoury…) | W11D, CTT | ✅ v0.2 |
| hosts ile telemetri engelleme (geri alınabilir) | WindowsSpyBlocker fikri, OPT | ✅ v0.6 (Ağ sayfasında: Windows Update ve Store'a dokunmayan 30 telemetri alan adı, yedekli ve tek tıkla geri alınabilir) |
| DNS seçici (Cloudflare, Quad9, Google, AdGuard) + DNS-over-HTTPS | OPT, SOP, CTT | ✅ v0.5 (gecikme ölçümü + Windows 11 DNS-over-HTTPS şablonu, geri alınabilir) |
| UAC seviyesi, BitLocker otomatik şifreleme, kilit ekranı | W11D, WH, CTT | ✅ v0.5 (UAC "her zaman bildir", BitLocker otomatik şifreleme, kilit ekranı) |
| Kullanıcı klasörlerinin yerini değiştirme, varsayılan uygulama atama | SOP | ✅ v0.5 (Windows özellikleri sayfasında: Known Folders taşıma/geri alma + varsayılan uygulama özeti ve Windows ayar kısayolu) |
| autounattend.xml oluşturucu | WH (fikir) | ✅ v0.5 (Windows özellikleri sayfasında: yerel hesap, BypassNRO, gizlilik, bloat kaldırma, BitLocker ve isteğe bağlı Win11 kontrol atlama) |

## Donanım ve sağlık
| Özellik | Kaynak | Durum |
|---|---|---|
| Sistem özeti (CPU, RAM, GPU, anakart, diskler, OS) | ODK, OPT | ✅ v0.3 |
| Sıcaklık, fan, voltaj (canlı) | LHM | ✅ v0.6 (Donanım sayfasında: Windows termal bölgeler, CPU yük/saat/voltaj, NVIDIA GPU sensörleri ve açıksa LibreHardwareMonitor WMI köprüsü; disk sıcaklığı SMART'tan) |
| Disk SMART sağlık puanı, SSD ömrü | CDI, LHM | ✅ v0.3 (Windows depolama sayaçları: sıcaklık, kalan ömür, saat, hatalar) |
| Batarya raporu (kapasite kaybı) | (genel) | ✅ v0.3 (Windows pil raporu) |
| Disk etkinliği izleme, dosya kilidini bulma ("kim kullanıyor") | OPT | ✅ v0.5 (Restart Manager ile "kim kullanıyor" + Donanım sayfasında canlı süreç bazlı disk okuma/yazma izleme) |
| Ping/gecikme ölçümü | OPT | ✅ v0.4 |
| hosts dosyası düzenleyici, sistem PATH düzenleyici | OPT | ✅ v0.5 (hosts Ağ sayfasında, PATH Donanım sayfasında; yedekli, yönetici yetkili komutla) |
| Windows 11 uyumluluk kontrolü | WhyNotWin11 fikri | ✅ v0.5 (TPM, UEFI, Güvenli Önyükleme, işlemci nesli, SSE4.2, bellek, disk; yönetici yetkisi istemez) |

## Bilinçli olarak eklenmeyenler
| Özellik | Kaynak | Neden yok |
|---|---|---|
| Kayıt defteri temizleyici | OPT ("Fix registry") | Performansa ölçülebilir etkisi yok, bozma riski yüksek |
| RAM temizleyici | memreduct | Windows belleği kendisi yönetir; boşaltmak sistemi yavaşlatır |
| HPET kapatma, Spectre korumasını kapatma, timer resolution, SvcHostSplit gibi "hızlandırma" tweak'leri | OPT, çeşitli | Zararlı veya etkisiz. MOP bunları onarır (RBT) |
| Windows Defender'ı tamamen kaldırma | windows-defender-remover | Güvenlik açığı yaratır |
| Üçüncü parti antivirüsleri paketleme (MBAM, KVRT) | TRON | Lisans ve güncellik sorunu; Windows Defender kullanılır |
| SHODAN'da IP arama | OPT | Programın amacı dışında |
| Sürücü güncelleyici | (genel) | Yanlış sürücü kurma riski |
