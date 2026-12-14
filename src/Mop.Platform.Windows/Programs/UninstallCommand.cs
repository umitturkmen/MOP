using System.Text.RegularExpressions;

namespace Mop.Platform.Windows.Programs;

/// <summary>Registry'deki kaldırma komutlarını ayrıştırır ve sessiz sürümünü türetir (BCU'nun yaklaşımı, sadeleştirilmiş).</summary>
public static partial class UninstallCommand
{
    /// <summary>"C:\Program Files\X\unins000.exe" /arg gibi bir satırı program ve argümanlara ayırır; tırnaksız boşluklu yolları da çözer.</summary>
    public static (string FileName, string Arguments) Split(string command)
    {
        var text = Environment.ExpandEnvironmentVariables(command.Trim());
        if (text.StartsWith('"'))
        {
            var close = text.IndexOf('"', 1);
            if (close > 0)
                return (text[1..close], text[(close + 1)..].Trim());
        }
        // Tırnaksız: ".exe" bitimine kadar olan kısım programdır (C:\Program Files\x\uninstall.exe /S).
        var exe = text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exe > 0)
            return (text[..(exe + 4)], text[(exe + 4)..].Trim());
        var space = text.IndexOf(' ');
        return space < 0 ? (text, "") : (text[..space], text[(space + 1)..].Trim());
    }

    /// <summary>Sessiz kaldırma komutu; türü bilinmiyorsa null (o zaman kaldırıcı normal açılır).</summary>
    public static string? Quiet(string command)
    {
        var (file, arguments) = Split(command);
        var name = Path.GetFileName(file);

        if (name.Equals("msiexec.exe", StringComparison.OrdinalIgnoreCase) && ProductCode().Match(arguments) is { Success: true } code)
            return $"MsiExec.exe /X{code.Value} /qn /norestart";
        if (InnoSetup().IsMatch(name))
            return $"\"{file}\" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART";
        if (NsisUninstaller().IsMatch(name))
            return $"\"{file}\" /S";
        return null;
    }

    [GeneratedRegex(@"\{[0-9A-F-]{36}\}", RegexOptions.IgnoreCase)]
    private static partial Regex ProductCode();

    [GeneratedRegex(@"^unins\d{3}\.exe$", RegexOptions.IgnoreCase)]
    private static partial Regex InnoSetup();

    [GeneratedRegex(@"^(uninst(all)?|uninstaller)\.exe$", RegexOptions.IgnoreCase)]
    private static partial Regex NsisUninstaller();
}
