# MOP — Master of PC

Windows için açık kaynaklı (GPL-3.0), hızlı, sade ve geri alınabilir bir **bilgisayar temizleme, onarma ve bakım** programı. C# .NET 10 + Avalonia 12 ile geliştirildi; Windows sürümü **v0.6.0** ile tamamlandı, sıradaki hedef Linux ve macOS portu.

Hedef: BleachBit, WinDirStat, Bulk Crap Uninstaller, UniGetUI, Win11Debloat, winutil, czkawka, RepairBadTweaks, CrystalDiskInfo ve benzeri en sevilen açık kaynak araçların en iyi fikirlerini tek, güvenli ve sade bir programda toplamak.

![MOP ana sayfa](docs/screenshots/ana-sayfa-koyu.jpg)

## Güvenlik ve tasarım ilkeleri
- **Normal kullanıcı olarak çalışır:** Arayüz asla yönetici yetkisiyle açılmaz; yetki gereken işlemler tek bir Windows UAC onayıyla ayrı yetkili süreçte (`--elevated`) yapılır.
- **Önce yedek, sonra değişiklik:** Gizlilik ayarları, hosts dosyası, PATH değişkeni ve zamanlanmış görevler değiştirilmeden önce yedeklenir ve geri alınabilir.
- **Önce önizleme, Geri Dönüşüm Kutusu varsayılan:** Temizlikte silmeden önce boyut ve dosya sayısı gösterilir; disk analizinde silmeler varsayılan olarak Geri Dönüşüm Kutusu'na gider.

## Modüller
- **Temizlik:** Sistem, tarayıcı (geçmiş, çerez beyaz listesi, otomatik doldurma, SQLite VACUUM), uygulama, **eski kurulum dosyaları/disk kalıpları/arşivler/sürücü paketleri** ve geliştirici önbellekleri (npm, NuGet, pip, Gradle, Cargo, Go…); 107 BleachBit tanımı + isteğe bağlı Winapp2 (4.000+ uygulama); hariç tutma listesi ve zamanlanmış otomatik temizlik.
- **Onarım:** DISM RestoreHealth + SFC, chkdsk, WMI, ağ / Windows Update / Store / winget sıfırlama, simge ve yazı tipi önbelleği, dosya ilişkilendirme onarımı, **belirtiye göre onarım** (internet, ses, yazıcı, Update, Store, simgeler, programlar), RepairBadTweaks (16 zararlı ayar onarımı), çökme (BSOD) geçmişi, geri yükleme noktası, boş alan silme (`cipher /w`).
- **Disk analizi:** Paralel tarama ve **salt okunur NTFS MFT ile hızlı tarama**, **Space Lens tarzı etkileşimli baloncuk haritası** ve treemap, en büyük dosyalar (CSV), dosya türleri, kopya dosyalar (Geri Dönüşüm Kutusu ya da hardlink), boş klasör/dosyalar, kırık kısayollar, arama (joker/regex), tarama kaydet/aç (`.mopscan`), NTFS sıkıştırma, güvenli silme, klasörü başka diske taşıma (junction), **"Kim kullanıyor?"** (Restart Manager), **dosya sağlığı** (bozuk dosya, yanlış uzantı, sorunlu ad, kayıpsız JPEG EXIF/GPS temizleme), **benzer medya** (yerleşik dHash ile benzer resimler, aynı müzikler, `czkawka_cli` ile benzer videolar) ve **silinmiş dosya kurtarma** (MFT'den salt okunur, yalnızca başka sürücüye).
- **Programlar ve Uygulama yükle:** Win32, Microsoft Store, Steam, **Scoop, Chocolatey, pip ve npm** global paketleri tek listede; boyut/tarih sıralama, büyük uygulamalar filtresi, **App Reset (uygulamayı sıfırla)**, Windows Job Object ile alt süreç takipli toplu sessiz kaldırma, kaldırma sonrası artık tarama, güncellemeler, winutil kataloğundan toplu kurulum, **canlı `winget` araması** ve **paket listesi JSON dışa/içe aktarma**.
- **Windows özellikleri:** WSL, Sandbox, Hyper-V, .NET 3.5 ve 14 bileşen (DISM); **kullanıcı klasörlerini başka sürücüye taşıma** (Known Folders) ve varsayılan uygulamalar; **temiz kurulum `autounattend.xml` oluşturucu**; tehlikeli bölgede geri yüklenebilir Edge kaldırma.
- **Başlangıç:** Açılış programları (Görev Yöneticisi yöntemi), zamanlanmış görevler (XML yedekli), sağ tık menüsü yöneticisi, Win+R komutları ve masaüstü kısayolları.
- **Gizlilik ve sadeleştirme:** Win11Debloat ayarları + MOP ayarları (Office/NVIDIA telemetrisi, Edge sadeleştirme, HAGS, MPO, UAC, 9 servis profili); yedekli ve birebir geri alınabilir.
- **Ağ:** DNS seçici (Cloudflare, Google, Quad9, AdGuard, OpenDNS) + **Windows 11 DNS-over-HTTPS (DoH)**, gecikme ölçümü, ping, **hosts dosyası düzenleyici**, geri alınabilir **hosts ile telemetri engelleme** ve **uygulama bazlı Windows Güvenlik Duvarı internet engelleyici**.
- **Donanım:** Sistem özeti, disk SMART sağlığı, pil raporu, Windows 11 uyumluluk kontrolü, sistem raporu, **canlı sensörler** (sıcaklık, fan, voltaj), **canlı disk etkinliği izleme** ve **Kullanıcı/Sistem PATH düzenleyici**.
- **Ayarlar:** Türkçe / İngilizce, açık / koyu tema, **profiller ve ön ayarlar** (Minimal / Standart / Gelişmiş + JSON dışa/içe aktar), taşınabilir mod (`portable`), **destek paketi (zip)** ve isteğe bağlı **GitHub Releases güncelleme kontrolü**.

## Ekran görüntüleri

| Temizlik | Onarım |
|---|---|
| ![Temizlik](docs/screenshots/temizlik.jpg) | ![Onarım](docs/screenshots/onarim.jpg) |

| Disk analizi (Space Lens baloncuk haritası) | Programlar ve App Reset |
|---|---|
| ![Disk analizi](docs/screenshots/disk-analizi.jpg) | ![Programlar](docs/screenshots/programlar.jpg) |

| Uygulama yükle (winget arama ve paketler) | Ağ (DNS, DoH, hosts, Firewall) |
|---|---|
| ![Uygulama yükle](docs/screenshots/uygulama-yukle.jpg) | ![Ağ](docs/screenshots/ag.jpg) |

| Donanım (SMART, sensörler, PATH) | Windows özellikleri |
|---|---|
| ![Donanım](docs/screenshots/donanim.jpg) | ![Windows özellikleri](docs/screenshots/windows-ozellikleri.jpg) |

| Ayarlar ve Profiller | |
|---|---|
| ![Ayarlar](docs/screenshots/ayarlar.jpg) | |

## Komut satırı
```powershell
MOP.exe clean --dry-run   # ne silineceğini göster
MOP.exe clean             # güvenli öğeleri temizle
MOP.exe repair            # onarım görevlerini listele
MOP.exe repair system_files
MOP.exe schedule weekly   # haftalık otomatik temizlik
MOP.exe --page hardware   # belirli bir sayfayla aç
```

## Geliştirme
Gereken: **.NET 10 SDK**.

```powershell
dotnet build Mop.slnx
dotnet test --solution Mop.slnx
dotnet run --project src/Mop.App
```

## Lisans
[GPL-3.0](LICENSE) — Yazı tipi: [Schibsted Grotesk](https://github.com/schibsted/schibsted-grotesk) (SIL Open Font License 1.1).
