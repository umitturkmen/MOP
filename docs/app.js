(() => {
  const tr = {
    nav_features: 'Özellikler',
    nav_screens: 'Ekran Görüntüleri',
    nav_download: 'İndir',
    nav_credits: 'Referanslar',
    nav_cta: 'İndir',
    hero_eyebrow: 'Açık Kaynak GPL-3.0 · Windows 10 / 11 (x64) · Sıfır Telemetri',
    hero_title: 'On beş ayrı araç yerine tek hızlı Windows bakım programı.',
    hero_lead: '<strong>MOP (Master of PC)</strong>; sistem ve tarayıcı temizliği, hızlı NTFS MFT disk analizi, BCU tarzı derin program kaldırma, 90+ geri alınabilir gizlilik ayarı, Windows onarım sihirbazları ve canlı donanım telemetrisini tek bir <strong>.NET 10 + Avalonia</strong> uygulamasında birleştirir.',
    btn_setup: 'Setup İndir (.exe)',
    btn_portable: 'Portable (.rar)',
    btn_source: 'Kaynak Kodu',
    stat_cleaners: 'CleanerML Kuralı',
    stat_tweaks: 'Geri Alınabilir Ayar',
    stat_tests: 'Otomatik Test',
    stat_telemetry: 'Telemetri İsteği',
    safety_title: 'Uygulama Genelinde 3 Kademeli Güvenlik Damgası',
    safety_desc: 'Her temizlik maddesi, gizlilik ayarı, başlangıç öğesi ve Windows özelliği; o maddeye özgü açıklamasıyla birlikte güvenlik damgası taşır.',
    badge_safe: 'Güvenli',
    badge_safe_desc: 'Yan etkisi yoktur',
    badge_warn: 'Tercih Meselesi',
    badge_warn_desc: 'Seçmeden kontrol edin',
    badge_danger: 'Güvenilir Değil',
    badge_danger_desc: 'Yüksek etkili — açık uyarı',
    feat_kicker: 'TEK ÇATI MİMARİ',
    feat_title: 'Windows’u temiz, hızlı ve sağlıklı tutmak için gereken her şey',
    f1_t: 'Canlı Telemetri ve 3 Halkalı Depolama',
    f1_d: 'Anlık CPU, GPU (sıcaklık ve VRAM), RAM sparkline grafikleri, C: disk çubuğu, açılır/kapanır sol menü, Karanlık/Aydınlık tema ve etkileşimli depolama halkaları.',
    f2_t: 'Tek Tıkla 7 Modüllü Derin Tarama',
    f2_d: '60fps radar animasyonuyla temizlik, zararlı ayarlar, çökmeler, disk sağlığı, 500 MB+ büyük dosyalar, bloatware, başlangıç, gizlilik ve SMART tek seferde taranır.',
    f3_t: 'CleanerML + Winapp2 + Geliştirici Önbelleği',
    f3_d: '107+ BleachBit tanımı, tarayıcı SQLite VACUUM (yer imleri ve seçili çerezler korunur), npm/NuGet/pip/Cargo/Gradle temizliği ve varsayılan Geri Dönüşüm Kutusu.',
    f4_t: 'NTFS MFT, Space Lens ve Dosya Kurtarma',
    f4_d: 'Paralel ve MFT tarama, sağ tık menülü Baloncuk Haritası ve Treemap, kopya dosya hardlink, kayıpsız JPEG EXIF temizleme, benzer medya ve silinmiş dosya kurtarma.',
    f5_t: 'BCU Tarzı Program Kaldırma ve Artıklar',
    f5_d: 'Sol filtre paneli, sertifika doğrulama, sessiz toplu kaldırma, derin artık temizliği (AppData/LocalLow, HKLM/HKCU, görevler) + winget, Scoop, Choco, pip ve npm.',
    f6_t: 'DISM, SFC ve Belirtiye Göre Onarım',
    f6_d: 'Tek tıkla sistem onarımı, RepairBadTweaks (16 zararlı ayar), BSOD/çökme geçmişi, geri yükleme noktaları ve internet, ses, Store, simge sorunları için sihirbazlar.',
    f7_t: '90+ Geri Alınabilir Ayar ve DISM',
    f7_d: 'Yedekli ve birebir geri alınabilir Win11Debloat + MOP gizlilik ayarları, WSL/Sandbox/Hyper-V yönetimi, kullanıcı klasörü taşıma ve autounattend.xml oluşturucu.',
    f8_t: 'DNS-over-HTTPS, SMART ve PATH',
    f8_d: 'Windows 11 DoH ve gecikme ölçümüyle DNS seçici, hosts düzenleyici, uygulama güvenlik duvarı, CrystalDiskInfo tarzı SMART sağlığı, canlı sensörler ve PATH düzenleyici.',
    scr_kicker: 'GÖRSEL TUR',
    scr_title: 'Sade, yüksek kontrastlı yerel arayüz',
    tab_home: 'Ana Sayfa',
    tab_programs: 'Programlar (BCU)',
    tab_cleanup: 'Temizlik',
    tab_disk: 'Disk Analizi',
    tab_repair: 'Onarım',
    tab_hardware: 'Donanım',
    dl_kicker: 'SÜRÜM v1.0.0 (STABLE)',
    dl_title: 'İndir veya PowerShell ile tek satırda kur',
    dl_sub: 'Kendi kendine yeterli (self-contained) Windows x64 paketleri — ayrıca .NET kurulumu gerekmez.',
    dl_rec: 'ÖNERİLEN',
    dl_setup_t: 'Windows Setup Kurulumu',
    dl_setup_d: 'TR/EN dil seçimi, Program Files\\MOP kurulumu, Masaüstü ve Başlat Menüsü kısayolları ve temiz kaldırıcısıyla Inno Setup 6 sihirbazı.',
    dl_port_t: 'Taşınabilir (Portable) Sürüm',
    dl_port_d: 'İstediğiniz klasöre veya USB belleğe çıkartıp çalıştırın. <code>portable</code> işaret dosyası sayesinde ayarlar ve günlükler <code>Data\\</code> içinde kalır.',
    dl_ps_t: 'PowerShell Hızlı Kurulum',
    dl_ps_d: 'Resmi v1.0.0 Setup dosyasını doğrudan PowerShell üzerinden indirip başlatın:',
    btn_copy: 'Kopyala',
    dl_all_releases: 'GitHub’daki tüm sürüm notları ve dosyalar',
    cr_kicker: 'AÇIK KAYNAK EKOSİSTEMİ',
    cr_title: 'Güvenilen açık kaynak projelerin birleşimi',
    cr_desc: 'MOP, Windows ekosistemindeki en iyi açık kaynak araçları tek çatı altında toplamak için geliştirildi. Referans alınan tüm projeler:',
    pol_title: 'SmartScreen ve Doğrulama',
    pol_desc: 'MOP sürümleri şu anda <strong>dijital olarak imzasızdır</strong> (ücretli kod imzalama sertifikası henüz yok); bu nedenle Windows SmartScreen <em>"Bilinmeyen yayımcı"</em> uyarısı gösterebilir. Bu bir yanlış pozitiftir &mdash; <strong>Ek bilgi &rarr; Yine de çalıştır</strong> ile açabilirsiniz.',
    pol_source: '<strong>%100 Açık Kaynak:</strong> Tüm kodlar <a href="https://github.com/umitturkmen/MOP" target="_blank" rel="noopener">GitHub</a> üzerinde açıktır ve kaynak koddan derlenebilir.',
    pol_privacy: '<strong>Gizlilik Politikası:</strong> Sıfır telemetri &mdash; kullanıcı açıkça istemedikçe ağ isteği yapılmaz.',
    pol_license: '<strong>Lisans:</strong> <a href="https://github.com/umitturkmen/MOP/blob/main/LICENSE" target="_blank" rel="noopener">GNU General Public License v3.0 (GPL-3.0)</a>'
  };

  const en = {};
  document.querySelectorAll('[data-i18n]').forEach((el) => {
    en[el.dataset.i18n] = el.innerHTML;
  });

  let lang = 'en';
  const langBtn = document.getElementById('langToggle');
  function applyLang(next) {
    lang = next;
    document.documentElement.lang = next;
    const dict = next === 'tr' ? tr : en;
    document.querySelectorAll('[data-i18n]').forEach((el) => {
      const k = el.dataset.i18n;
      if (dict[k]) el.innerHTML = dict[k];
    });
    langBtn.textContent = next === 'tr' ? 'EN' : 'TR';
  }
  langBtn.addEventListener('click', () => applyLang(lang === 'en' ? 'tr' : 'en'));

  // Theme toggle
  const themeBtn = document.getElementById('themeToggle');
  themeBtn.addEventListener('click', () => {
    const cur = document.documentElement.getAttribute('data-theme');
    const next = cur === 'dark' ? 'light' : 'dark';
    document.documentElement.setAttribute('data-theme', next);
    themeBtn.innerHTML = next === 'dark' ? '&#9728;' : '&#9790;';
  });

  // Screenshot tabs
  const activeImg = document.getElementById('activeScreenshot');
  document.querySelectorAll('.tab-btn').forEach((btn) => {
    btn.addEventListener('click', () => {
      document.querySelectorAll('.tab-btn').forEach((b) => b.classList.remove('active'));
      btn.classList.add('active');
      activeImg.src = btn.dataset.img;
    });
  });

  // Copy PowerShell snippet
  const copyBtn = document.getElementById('copyPs');
  copyBtn.addEventListener('click', async () => {
    const text = document.getElementById('psSnippet').textContent;
    try {
      await navigator.clipboard.writeText(text);
      copyBtn.textContent = lang === 'tr' ? 'Kopyalandı!' : 'Copied!';
      setTimeout(() => { copyBtn.textContent = lang === 'tr' ? 'Kopyala' : 'Copy'; }, 1600);
    } catch {}
  });
})();
