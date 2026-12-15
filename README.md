# MOP — Master of PC

Windows, Linux ve macOS için açık kaynaklı, hızlı ve basit bir **bilgisayar temizleme ve onarım** aracı. Önce Windows (C# .NET 10 + Avalonia), ardından Linux ve macOS. Şu an tasarım aşamasında.

Hedef: BleachBit, WinDirStat, Bulk Crap Uninstaller, Win11Debloat, winutil, Tron ve benzeri en sevilen açık kaynak araçların en iyi fikirlerini tek, güvenli ve geri alınabilir bir programda toplamak.

![MOP ana sayfa](docs/screenshots/ana-sayfa-koyu.jpg)

## Modüller
- **Temizlik:** Sistem, tarayıcı (geçmiş, çerez, otomatik doldurma; korunan siteler), uygulama ve geliştirici önbellekleri; 100'den fazla BleachBit tanımı
- **Onarım:** SFC, DISM, chkdsk, ağ, Windows Update ve Store sıfırlama, zararlı "hızlandırma" ayarlarını geri alma, çökme geçmişi
- **Disk analizi:** Treemap, en büyük dosyalar, dosya türleri, kopya dosyalar, boş klasör ve dosyalar, "kim kullanıyor?"
- **Programlar:** Toplu kaldırma, artık temizleme, winget güncellemeleri, winutil kataloğundan toplu kurulum
- **Windows özellikleri:** WSL, Sandbox, Hyper-V, .NET 3.5 ve diğerleri
- **Başlangıç:** Açılış programları ve zamanlanmış görevler
- **Gizlilik ve sadeleştirme:** Win11Debloat ayarları, birebir geri alınabilir
- **Ağ:** DNS seçici ve gecikme ölçümü
- **Donanım:** Sistem özeti, disk SMART sağlığı, pil raporu, Windows 11 uyumluluğu

## Lisans
[GPL-3.0](LICENSE)

## Komut satırı
```powershell
MOP.exe clean --dry-run   # ne silineceğini göster
MOP.exe clean             # güvenli öğeleri temizle
MOP.exe repair            # onarım görevlerini listele
MOP.exe repair system_files
MOP.exe schedule weekly   # haftalık otomatik temizlik
```

## Geliştirme
Gereken: .NET 10 SDK.

```powershell
dotnet build Mop.slnx
dotnet test --solution Mop.slnx
dotnet run --project src/Mop.App
```

Yazı tipi: [Schibsted Grotesk](https://github.com/schibsted/schibsted-grotesk) (SIL Open Font License 1.1).
