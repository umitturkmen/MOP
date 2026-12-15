using Mop.Core.Cleaning;
using Mop.Core.Features;
using Mop.Core.Localization;
using Mop.Core.Programs;
using Mop.Core.Repair;
using Mop.Core.Startup;
using Mop.Core.Tweaks;

namespace Mop.Core.Safety;

/// <summary>
/// Kullanıcının seçtiği öğeler için 3 kademeli güvenlik damgası:
/// Yeşil (Safe), Sarı (Preference), Kırmızı (Risky).
/// </summary>
public enum SafetyLevel
{
    /// <summary>Yeşil: Seçmek güvenli; veri kaybı ya da sistem bozulması beklenmez.</summary>
    Safe,

    /// <summary>Sarı: Tercih meselesi; kullanım alışkanlığına göre seçilmeli.</summary>
    Preference,

    /// <summary>Kırmızı: Güvenilir değil / riskli; sistem, güvenlik veya kalıcı veri etkilenebilir.</summary>
    Risky,
}

public sealed record SafetyRating(SafetyLevel Level, string Reason);

/// <summary>
/// Uygulamadaki her seçilebilir öğeye (temizlik, özellik, başlangıç, gizlilik, program, artık, onarım)
/// kendine özgü güvenlik seviyesi ve spesifik açıklama üretir.
/// </summary>
public static class SafetyClassifier
{
    public static SafetyRating ForCleaner(CleanerDefinition cleaner, CleanerOption option)
    {
        var id = option.Id.ToLowerInvariant();
        var cid = cleaner.Id.ToLowerInvariant();
        var appLabel = Loc.TryT($"cleaner.{cleaner.Id}") ?? cleaner.Label;

        // Kırmızı (Riskli) durumlar: şifreler, uyarı içeren kritik seçenekler, kayıt defteri/veritabanı hassas alanları
        if (id.Contains("password") || id.Contains("credential") || id.Contains("keychain"))
            return new(SafetyLevel.Risky, Loc.T("safety.cleaner.passwords", appLabel));

        if (!string.IsNullOrWhiteSpace(option.Warning))
            return new(SafetyLevel.Risky, Loc.T("safety.cleaner.warning", appLabel, option.Warning));

        if (id.Contains("free_disk_space") || id.Contains("wipe"))
            return new(SafetyLevel.Risky, Loc.T("safety.cleaner.wipe", appLabel));

        if (id.Contains("sync") || id.Contains("bookmark") || id.Contains("profile"))
            return new(SafetyLevel.Risky, Loc.T("safety.cleaner.userdata", appLabel));

        // Sarı (Tercih meselesi) durumlar: çerez, geçmiş, otomatik doldurma, pano, geri dönüşüm, indirilenler, oturumlar, winapp2
        if (id.Contains("cookie"))
            return new(SafetyLevel.Preference, Loc.T("safety.cleaner.cookies", appLabel));

        if (id.Contains("history") || id.Contains("url_history") || id.Contains("recent") || id.Contains("mru"))
            return new(SafetyLevel.Preference, Loc.T("safety.cleaner.history", appLabel));

        if (id.Contains("form") || id.Contains("autofill") || id.Contains("search_engine"))
            return new(SafetyLevel.Preference, Loc.T("safety.cleaner.forms", appLabel));

        if (id.Contains("session") || id.Contains("site_preferences") || id.Contains("dom"))
            return new(SafetyLevel.Preference, Loc.T("safety.cleaner.session", appLabel));

        if (id.Contains("recycle") || id.Contains("trash"))
            return new(SafetyLevel.Preference, Loc.T("safety.cleaner.recycle"));

        if (id.Contains("clipboard"))
            return new(SafetyLevel.Preference, Loc.T("safety.cleaner.clipboard"));

        if (cid == "mop_downloads" || id.Contains("download") || id.Contains("installer") || id.Contains("archive") || id.Contains("disk_image"))
            return new(SafetyLevel.Preference, Loc.T("safety.cleaner.downloads", option.Label));

        if (id.Contains("vacuum"))
            return new(SafetyLevel.Preference, Loc.T("safety.cleaner.vacuum", appLabel));

        if (cid.StartsWith("winapp2_", StringComparison.OrdinalIgnoreCase))
            return new(SafetyLevel.Preference, Loc.T("safety.cleaner.winapp2", appLabel, option.Label));

        if (option.Risk == CleanerRisk.Caution)
            return new(SafetyLevel.Preference, Loc.T("safety.cleaner.caution", appLabel, option.Label));

        // Yeşil (Güvenli) durumlar: önbellek, geçici dosya, günlük, küçük resim, dump, shader, geliştirici önbelleği
        if (id.Contains("cache") || id.Contains("shader") || id.Contains("gpu"))
            return new(SafetyLevel.Safe, Loc.T("safety.cleaner.cache", appLabel));

        if (id.Contains("temp") || id.Contains("tmp"))
            return new(SafetyLevel.Safe, Loc.T("safety.cleaner.temp", appLabel));

        if (id.Contains("log") || id.Contains("crash") || id.Contains("dump") || id.Contains("wer") || id.Contains("report"))
            return new(SafetyLevel.Safe, Loc.T("safety.cleaner.logs", appLabel));

        if (id.Contains("thumb") || id.Contains("icon") || id.Contains("font"))
            return new(SafetyLevel.Safe, Loc.T("safety.cleaner.thumbs", appLabel));

        if (cleaner.Category == CleanerCategory.Developer)
            return new(SafetyLevel.Safe, Loc.T("safety.cleaner.dev", appLabel));

        return new(SafetyLevel.Safe, Loc.T("safety.cleaner.safe", appLabel, option.Label));
    }

    public static SafetyRating ForFeature(WindowsFeature feature)
    {
        var specificKey = $"safety.feature.{feature.Id}";
        var specific = Loc.TryT(specificKey);

        if (feature.RecommendOff)
            return new(SafetyLevel.Risky, specific ?? Loc.T("safety.feature.recommend_off", Loc.T($"features.{feature.Id}")));

        return feature.Id.ToLowerInvariant() switch
        {
            "hyperv" or "containers" or "iis" or "netfx3" or "sandbox" =>
                new(SafetyLevel.Preference, specific ?? Loc.T("safety.feature.preference", Loc.T($"features.{feature.Id}"))),
            "smb1" or "ps2" or "recall" or "telnet" or "tftp" =>
                new(SafetyLevel.Risky, specific ?? Loc.T("safety.feature.risky", Loc.T($"features.{feature.Id}"))),
            _ => new(SafetyLevel.Safe, specific ?? Loc.T("safety.feature.safe", Loc.T($"features.{feature.Id}"))),
        };
    }

    public static SafetyRating ForAutounattend(string optionKey) => optionKey switch
    {
        "bypass_req" => new(SafetyLevel.Risky, Loc.T("safety.unattend.bypass_req")),
        "bitlocker" => new(SafetyLevel.Preference, Loc.T("safety.unattend.bitlocker")),
        "bloat" => new(SafetyLevel.Preference, Loc.T("safety.unattend.bloat")),
        "bypass_msa" => new(SafetyLevel.Safe, Loc.T("safety.unattend.bypass_msa")),
        "oobe_privacy" => new(SafetyLevel.Safe, Loc.T("safety.unattend.oobe_privacy")),
        "telemetry" => new(SafetyLevel.Safe, Loc.T("safety.unattend.telemetry")),
        _ => new(SafetyLevel.Preference, Loc.T("safety.unattend.default")),
    };

    public static SafetyRating ForStartup(StartupItem item)
    {
        var combined = $"{item.Name} {item.Publisher} {item.Command}".ToLowerInvariant();

        // Donanım sürücüleri ve güvenlik araçları -> Kırmızı
        if (ContainsAny(combined, "defender", "securityhealth", "antivirus", "malware", "kaspersky", "eset", "bitdefender", "avast", "avg", "norton",
                "realtek", "nahimic", "dolby", "audio", "raud", "igfx", "nvcontainer", "nvbackend", "nvidia", "radeon", "amd", "synaptics", "elan", "touchpad", "bluetooth", "killer", "armoury"))
        {
            return new(SafetyLevel.Risky, Loc.T("safety.startup.driver_security", item.Name));
        }

        // Bulut eşitleme, yedekleme ve sistem yardımcıları -> Sarı
        if (ContainsAny(combined, "onedrive", "dropbox", "googledrive", "icloud", "nextcloud", "syncthing", "backup", "vpn", "wireguard", "tailscale",
                "phone", "yourphone", "powertoys", "autohotkey", "f.lux", "sharex", "everything"))
        {
            return new(SafetyLevel.Preference, Loc.T("safety.startup.sync_utility", item.Name));
        }

        // Zamanlanmış görevler -> türüne göre
        if (item.Source == StartupSource.ScheduledTask)
        {
            if (ContainsAny(combined, "update", "updater", "telemetry", "crash", "helper"))
                return new(SafetyLevel.Safe, Loc.T("safety.startup.task_updater", item.Name));
            return new(SafetyLevel.Preference, Loc.T("safety.startup.task_general", item.Name));
        }

        // Normal kullanıcı uygulamaları (sohbet, oyun başlatıcı, müzik, güncelleyici) -> Yeşil
        return new(SafetyLevel.Safe, Loc.T("safety.startup.app", item.Name));
    }

    public static SafetyRating ForContextMenu(ContextMenuItem item)
    {
        if (item.IsHandler)
            return new(SafetyLevel.Preference, Loc.T("safety.contextmenu.handler", item.Name));
        return new(SafetyLevel.Safe, Loc.T("safety.contextmenu.command", item.Name));
    }

    public static SafetyRating ForTweak(TweakDefinition tweak)
    {
        var id = tweak.Id.ToLowerInvariant();
        var cat = tweak.Category.ToLowerInvariant();

        // Servisler, Windows Update, Güvenlik/UAC/BitLocker, GPU çekirdek (HAGS/MPO) -> Kırmızı veya Sarı
        if (cat.Contains("service") || id.Contains("service") || id.Contains("defender") || id.Contains("uac") || id.Contains("bitlocker")
            || id.Contains("update") || id.Contains("hags") || id.Contains("mpo"))
        {
            return new(SafetyLevel.Risky, Loc.T("safety.tweak.risky", tweak.Label));
        }

        if (tweak.Recommended && !tweak.RequiresReboot)
            return new(SafetyLevel.Safe, Loc.T("safety.tweak.safe", tweak.Label));

        if (tweak.RequiresReboot)
            return new(SafetyLevel.Preference, Loc.T("safety.tweak.reboot", tweak.Label));

        return new(SafetyLevel.Preference, Loc.T("safety.tweak.preference", tweak.Label));
    }

    public static SafetyRating ForApp(InstalledApp app)
    {
        if (app.Bloat == BloatRating.Safe)
            return new(SafetyLevel.Safe, app.BloatNote ?? Loc.T("safety.app.bloat_safe", app.Name));

        if (app.Bloat == BloatRating.Unsafe)
            return new(SafetyLevel.Risky, app.BloatNote ?? Loc.T("safety.app.bloat_unsafe", app.Name));

        var combined = $"{app.Name} {app.Publisher}".ToLowerInvariant();
        if (app.IsSystemComponent || app.IsProtected
            || ContainsAny(combined, "visual c++", "redistributable", ".net runtime", ".net desktop runtime", "windows desktop runtime",
                "directx", "vulkan runtime", "openal", "physx", "driver", "sürücü", "chipset", "graphics", "audio", "bluetooth", "wi-fi", "wifi", "antivirus", "defender", "vanguard", "anticheat", "easyanticheat", "battleye"))
        {
            return new(SafetyLevel.Risky, Loc.T("safety.app.system_runtime", app.Name));
        }

        if (app.HasMissingUninstaller)
            return new(SafetyLevel.Safe, Loc.T("safety.app.missing_uninstaller", app.Name));

        if (app.Bloat == BloatRating.Optional)
            return new(SafetyLevel.Preference, app.BloatNote ?? Loc.T("safety.app.bloat_optional", app.Name));

        return new(SafetyLevel.Preference, Loc.T("safety.app.normal", app.Name));
    }

    public static SafetyRating ForLeftover(Leftover leftover, InstalledApp app)
    {
        if (leftover.Kind == LeftoverKind.Startup)
            return new(SafetyLevel.Safe, Loc.T("safety.leftover.startup", app.Name));
        if (leftover.Kind == LeftoverKind.Service)
            return new(SafetyLevel.Safe, Loc.T("safety.leftover.service", app.Name));
        if (leftover.Kind == LeftoverKind.ScheduledTask)
            return new(SafetyLevel.Safe, Loc.T("safety.leftover.task", app.Name));
        if (leftover.Kind == LeftoverKind.Shortcut)
            return new(SafetyLevel.Safe, Loc.T("safety.leftover.shortcut", app.Name));
        if (!leftover.IsRegistry && app.InstallLocation is not null && leftover.Path.Equals(app.InstallLocation, StringComparison.OrdinalIgnoreCase))
            return new(SafetyLevel.Safe, Loc.T("safety.leftover.install_dir", app.Name));
        if (leftover.IsRegistry && leftover.Path.StartsWith(@"HKLM\", StringComparison.OrdinalIgnoreCase))
            return new(SafetyLevel.Risky, Loc.T("safety.leftover.hklm", app.Name, leftover.Path));
        if (leftover.IsRegistry)
            return new(SafetyLevel.Preference, Loc.T("safety.leftover.hkcu", app.Name, leftover.Path));
        if (leftover.RequiresAdmin)
            return new(SafetyLevel.Preference, Loc.T("safety.leftover.admin_dir", app.Name, leftover.Path));
        return new(SafetyLevel.Preference, Loc.T("safety.leftover.user_dir", app.Name, leftover.Path));
    }

    public static SafetyRating ForRepair(RepairTask task)
    {
        var id = task.Id.ToLowerInvariant();
        if (id.Contains("wipe_free_space") || id.Contains("file_associations") || id.Contains("chkdsk") || id == "disk_check")
            return new(SafetyLevel.Risky, Loc.T("safety.repair.risky", Loc.TryT($"repair.task.{task.Id}") ?? task.Id));

        if (task.Disruptive || task.NeedsRestart || id.Contains("icon_cache") || id.Contains("fix_icons") || id.Contains("network") || id.Contains("update") || id.Contains("store") || id.Contains("hibernate") || id.Contains("compact") || id.Contains("power"))
            return new(SafetyLevel.Preference, Loc.T("safety.repair.preference", Loc.TryT($"repair.task.{task.Id}") ?? task.Id));

        return new(SafetyLevel.Safe, Loc.T("safety.repair.safe", Loc.TryT($"repair.task.{task.Id}") ?? task.Id));
    }

    private static bool ContainsAny(string haystack, params string[] needles)
    {
        foreach (var needle in needles)
        {
            if (haystack.Contains(needle, StringComparison.Ordinal))
                return true;
        }
        return false;
    }
}
