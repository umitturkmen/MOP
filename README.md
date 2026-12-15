# MOP — Master of PC

Windows, Linux ve macOS için açık kaynaklı, hızlı ve basit bir **bilgisayar temizleme ve onarım** aracı. Önce Windows (C# .NET 10 + Avalonia), ardından Linux ve macOS. Şu an tasarım aşamasında.

Hedef: BleachBit, WinDirStat, Bulk Crap Uninstaller, Win11Debloat, winutil, Tron ve benzeri en sevilen açık kaynak araçların en iyi fikirlerini tek, güvenli ve geri alınabilir bir programda toplamak.

![MOP ana sayfa](docs/screenshots/ana-sayfa-koyu.jpg)

## Planlanan modüller
- **Sağlık Kontrolü:** Tek tıkla sistem taraması
- **Temizlik:** Sistem, tarayıcı, uygulama ve geliştirici önbellekleri
- **Onarım:** SFC, DISM, chkdsk, ağ, Windows Update ve Store sıfırlama
- **Disk Analizi:** Treemap, büyük dosyalar, kopya dosyalar
- **Programlar ve Başlangıç:** Toplu kaldırma, artık temizleme, winget güncellemeleri
- **Gizlilik ve Sadeleştirme:** Geri alınabilir tweak'ler
- **Donanım:** Sıcaklıklar ve disk SMART sağlığı

Ayrıntılar: [docs/01-arastirma-ve-kararlar.md](docs/01-arastirma-ve-kararlar.md)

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
