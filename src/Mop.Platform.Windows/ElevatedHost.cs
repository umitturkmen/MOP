using Mop.Core.Abstractions;
using Mop.Core.Logging;

namespace Mop.Platform.Windows;

/// <summary>EXE "--elevated" ile başlatıldığında arayüz açılmadan buradaki komut çalışır.</summary>
public static class ElevatedHost
{
    public static int Run(IReadOnlyList<string> args)
    {
        var command = args.Count > 0 ? args[0] : "";
        Log.Info($"Elevated host started: '{command}'.");
        try
        {
            return command switch
            {
                ElevatedCommand.SelfTest => WindowsSystemInfo.IsElevated() ? ElevatedCommand.Ok : ElevatedCommand.NotElevated,
                _ => ElevatedCommand.UnknownCommand,
            };
        }
        catch (Exception ex)
        {
            Log.Error($"Elevated command '{command}' failed.", ex);
            return ElevatedCommand.Failed;
        }
    }
}
