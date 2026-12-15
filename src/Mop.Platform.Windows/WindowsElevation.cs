using System.ComponentModel;
using System.Diagnostics;
using Mop.Core.Abstractions;
using Mop.Core.Logging;

namespace Mop.Platform.Windows;

/// <summary>
/// Aynı EXE'yi "--elevated &lt;komut&gt;" ile UAC üzerinden yeniden başlatır.
/// Arayüz süreci hiçbir zaman yönetici olarak çalışmaz.
/// </summary>
public sealed class WindowsElevation : IElevation
{
    private const int ErrorCancelled = 1223; // ERROR_CANCELLED: kullanıcı UAC'yi reddetti

    public bool IsElevated => WindowsSystemInfo.IsElevated();

    public async Task<int> RunElevatedAsync(string command, IReadOnlyList<string> arguments, CancellationToken cancellationToken = default)
    {
        var exe = Environment.ProcessPath ?? throw new InvalidOperationException("Process path is unknown.");
        var alreadyElevated = IsElevated;
        var startInfo = alreadyElevated
            ? new ProcessStartInfo(exe)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            }
            : new ProcessStartInfo(exe)
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            };
        startInfo.ArgumentList.Add(ElevatedCommand.Switch);
        startInfo.ArgumentList.Add(command);
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        Log.Info(alreadyElevated ? $"Running elevated '{command}' directly (already admin)." : $"Requesting elevation for '{command}'.");
        try
        {
            using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Elevated process did not start.");
            await process.WaitForExitAsync(cancellationToken);
            Log.Info($"Elevated '{command}' exited with code {process.ExitCode}.");
            return process.ExitCode;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
        {
            Log.Info($"Elevation for '{command}' was declined by the user.");
            throw new OperationCanceledException("The user declined the elevation prompt.", ex);
        }
    }
}
