using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Mop.Core.SystemTools;

public sealed class AutounattendOptions
{
    public string Language { get; set; } = "tr-TR";
    public string LocalUsername { get; set; } = "";
    public string ComputerName { get; set; } = "";
    public bool BypassMicrosoftAccount { get; set; } = true;
    public bool SkipOobePrivacy { get; set; } = true;
    public bool DisableTelemetry { get; set; } = true;
    public bool RemoveBloatApps { get; set; } = true;
    public bool DisableBitLocker { get; set; } = true;
    public bool BypassWin11Requirements { get; set; }
}

/// <summary>
/// Windows 10/11 temiz kurulum USB'sinin köküne konacak geçerli autounattend.xml dosyasını üretir.
/// </summary>
public static class AutounattendGenerator
{
    private static readonly XNamespace UnattendNs = "urn:schemas-microsoft-com:unattend";
    private static readonly XNamespace WcmNs = "http://schemas.microsoft.com/WMIConfig/2002/State";

    private static readonly string[] SafeBloatPackages =
    [
        "Microsoft.BingNews",
        "Microsoft.BingWeather",
        "Clipchamp.Clipchamp",
        "Microsoft.MicrosoftSolitaireCollection",
        "Microsoft.Todos",
        "Microsoft.WindowsFeedbackHub",
        "Microsoft.GetHelp",
        "Microsoft.Getstarted",
        "Microsoft.PowerAutomateDesktop",
        "Microsoft.People",
        "Microsoft.YourPhone",
        "MicrosoftCorporationII.QuickAssist",
    ];

    public static string Generate(AutounattendOptions options)
    {
        var lang = string.IsNullOrWhiteSpace(options.Language) ? "en-US" : options.Language.Trim();
        var root = new XElement(UnattendNs + "unattend",
            new XAttribute(XNamespace.Xmlns + "wcm", WcmNs));

        // 1. windowsPE pass: dil ve (istenirse) Win11 donanım kontrol atlama
        var winPe = new XElement(UnattendNs + "settings", new XAttribute("pass", "windowsPE"),
            Component("Microsoft-Windows-International-Core-WinPE",
                new XElement(UnattendNs + "SetupUILanguage", new XElement(UnattendNs + "UILanguage", lang)),
                new XElement(UnattendNs + "InputLocale", lang),
                new XElement(UnattendNs + "SystemLocale", lang),
                new XElement(UnattendNs + "UILanguage", lang),
                new XElement(UnattendNs + "UserLocale", lang)));

        if (options.BypassWin11Requirements)
        {
            var peCommands = new XElement(UnattendNs + "RunSynchronous");
            peCommands.Add(SyncCommand(1, "reg add HKLM\\SYSTEM\\Setup\\LabConfig /v BypassTPMCheck /t REG_DWORD /d 1 /f"));
            peCommands.Add(SyncCommand(2, "reg add HKLM\\SYSTEM\\Setup\\LabConfig /v BypassSecureBootCheck /t REG_DWORD /d 1 /f"));
            peCommands.Add(SyncCommand(3, "reg add HKLM\\SYSTEM\\Setup\\LabConfig /v BypassRAMCheck /t REG_DWORD /d 1 /f"));
            winPe.Add(Component("Microsoft-Windows-Setup", peCommands));
        }
        root.Add(winPe);

        // 2. specialize pass: bilgisayar adı, BypassNRO, BitLocker, telemetri, bloat kaldırma
        var specialize = new XElement(UnattendNs + "settings", new XAttribute("pass", "specialize"));
        if (!string.IsNullOrWhiteSpace(options.ComputerName))
        {
            var safeHost = SanitizeIdentifier(options.ComputerName, maxLen: 15);
            if (safeHost.Length > 0)
            {
                specialize.Add(Component("Microsoft-Windows-Shell-Setup",
                    new XElement(UnattendNs + "ComputerName", safeHost)));
            }
        }

        var specCommands = new XElement(UnattendNs + "RunSynchronous");
        var order = 1;
        if (options.BypassMicrosoftAccount)
            specCommands.Add(SyncCommand(order++, "reg add HKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\OOBE /v BypassNRO /t REG_DWORD /d 1 /f"));

        if (options.DisableBitLocker)
            specCommands.Add(SyncCommand(order++, "reg add HKLM\\SYSTEM\\CurrentControlSet\\BitLocker /v PreventDeviceEncryption /t REG_DWORD /d 1 /f"));

        if (options.DisableTelemetry)
        {
            specCommands.Add(SyncCommand(order++, "reg add HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\DataCollection /v AllowTelemetry /t REG_DWORD /d 0 /f"));
            specCommands.Add(SyncCommand(order++, "reg add HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\AdvertisingInfo /v DisabledByGroupPolicy /t REG_DWORD /d 1 /f"));
            specCommands.Add(SyncCommand(order++, "reg add HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\CloudContent /v DisableWindowsConsumerFeatures /t REG_DWORD /d 1 /f"));
        }

        if (options.RemoveBloatApps)
        {
            var list = string.Join(",", SafeBloatPackages.Select(p => $"'{p}'"));
            specCommands.Add(SyncCommand(order++,
                $"powershell.exe -NoProfile -Command \"@({list}) | ForEach-Object {{ Get-AppxProvisionedPackage -Online | Where-Object DisplayName -eq $_ | Remove-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue }}\""));
        }

        if (specCommands.HasElements)
            specialize.Add(Component("Microsoft-Windows-Deployment", specCommands));

        if (specialize.HasElements)
            root.Add(specialize);

        // 3. oobeSystem pass: dil, gizlilik, yerel hesap
        var oobe = new XElement(UnattendNs + "settings", new XAttribute("pass", "oobeSystem"),
            Component("Microsoft-Windows-International-Core",
                new XElement(UnattendNs + "InputLocale", lang),
                new XElement(UnattendNs + "SystemLocale", lang),
                new XElement(UnattendNs + "UILanguage", lang),
                new XElement(UnattendNs + "UserLocale", lang)));

        var shellSetup = new List<XElement>();
        var oobeEl = new XElement(UnattendNs + "OOBE",
            new XElement(UnattendNs + "HideEULAPage", "true"));
        if (options.BypassMicrosoftAccount)
            oobeEl.Add(new XElement(UnattendNs + "HideOnlineAccountScreens", "true"));
        if (options.SkipOobePrivacy)
            oobeEl.Add(new XElement(UnattendNs + "ProtectYourPC", "3"));
        shellSetup.Add(oobeEl);

        var username = SanitizeIdentifier(options.LocalUsername, maxLen: 20);
        if (username.Length > 0)
        {
            shellSetup.Add(new XElement(UnattendNs + "UserAccounts",
                new XElement(UnattendNs + "LocalAccounts",
                    new XElement(UnattendNs + "LocalAccount",
                        new XAttribute(WcmNs + "action", "add"),
                        new XElement(UnattendNs + "Name", username),
                        new XElement(UnattendNs + "Group", "Administrators"),
                        new XElement(UnattendNs + "Password",
                            new XElement(UnattendNs + "Value", ""),
                            new XElement(UnattendNs + "PlainText", "true"))))));
        }

        oobe.Add(Component("Microsoft-Windows-Shell-Setup", [.. shellSetup]));
        root.Add(oobe);

        var doc = new XDocument(new XDeclaration("1.0", "utf-8", null), root);
        var sb = new StringBuilder();
        var settings = new XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false), OmitXmlDeclaration = false };
        using (var writer = XmlWriter.Create(sb, settings))
            doc.Save(writer);
        return sb.ToString();
    }

    private static XElement Component(string name, params XElement[] children) =>
        new(UnattendNs + "component",
            new XAttribute("name", name),
            new XAttribute("processorArchitecture", "amd64"),
            new XAttribute("publicKeyToken", "31bf3856ad364e35"),
            new XAttribute("language", "neutral"),
            new XAttribute("versionScope", "nonSxS"),
            children);

    private static XElement SyncCommand(int order, string commandLine) =>
        new(UnattendNs + "RunSynchronousCommand",
            new XAttribute(WcmNs + "action", "add"),
            new XElement(UnattendNs + "Order", order),
            new XElement(UnattendNs + "Path", commandLine));

    private static string SanitizeIdentifier(string? value, int maxLen)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "";
        var clean = new string(value.Trim().Where(c => char.IsLetterOrDigit(c) || c is '-' or '_').ToArray());
        return clean.Length > maxLen ? clean[..maxLen] : clean;
    }
}
