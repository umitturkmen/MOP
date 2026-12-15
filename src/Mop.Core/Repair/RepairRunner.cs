using System.Diagnostics;
using System.Globalization;
using System.Text;
using Mop.Core.Logging;

namespace Mop.Core.Repair;

/// <summary>Adımları sırayla çalıştırır, çıktıyı satır satır bildirir.</summary>
public static class RepairRunner
{
    static RepairRunner() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <returns>Tüm adımlar başarılıysa (ya da hatasına izin verilmişse) true.</returns>
    public static async Task<bool> RunAsync(IEnumerable<RepairStep> steps, Action<string> output, CancellationToken cancellationToken = default)
    {
        foreach (var step in steps)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var expanded = Environment.ExpandEnvironmentVariables(step.FileName);
            output($"> {Path.GetFileName(expanded)} {string.Join(' ', step.Arguments)}");
            int exitCode;
            try
            {
                exitCode = await RunStepAsync(expanded, step, output, cancellationToken);
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                output(ex.Message);
                exitCode = -1;
            }

            Log.Info($"Repair step {expanded} {string.Join(' ', step.Arguments)} exited with {exitCode}.");
            // 3010: başarılı, yeniden başlatma gerekiyor (DISM, MSI).
            if (exitCode is not (0 or 3010) && !step.ContinueOnError)
                return false;
        }
        return true;
    }

    private static async Task<int> RunStepAsync(string fileName, RepairStep step, Action<string> output, CancellationToken cancellationToken)
    {
        var encoding = step.Encoding == OutputEncoding.Utf16
            ? Encoding.Unicode
            : Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage);
        var startInfo = new ProcessStartInfo(fileName)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = encoding,
            StandardErrorEncoding = encoding,
        };
        foreach (var argument in step.Arguments)
            startInfo.ArgumentList.Add(Environment.ExpandEnvironmentVariables(argument));

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException($"{fileName} did not start.");
        var stdout = PumpAsync(process.StandardOutput, output, cancellationToken);
        var stderr = PumpAsync(process.StandardError, output, cancellationToken);
        try
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }
        await Task.WhenAll(stdout, stderr);
        return process.ExitCode;
    }

    /// <summary>Hem \n hem \r satır sonu sayılır (DISM ilerleme çubuğunu \r ile günceller).</summary>
    private static async Task PumpAsync(StreamReader reader, Action<string> output, CancellationToken cancellationToken)
    {
        var buffer = new char[4096];
        var line = new StringBuilder();
        int read;
        while ((read = await reader.ReadAsync(buffer, cancellationToken)) > 0)
        {
            for (var i = 0; i < read; i++)
            {
                var c = buffer[i];
                if (c is '\r' or '\n')
                {
                    Flush(line, output);
                }
                else if (c != '\0')
                {
                    line.Append(c);
                }
            }
        }
        Flush(line, output);
    }

    private static void Flush(StringBuilder line, Action<string> output)
    {
        var text = line.ToString().Trim();
        line.Clear();
        if (text.Length > 0)
            output(text);
    }
}
