using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace Mop.App;

internal sealed record GpuTelemetry(double LoadPercent, double? TempC, double? UsedVramGb, double? TotalVramGb);

/// <summary>
/// Üst telemetri şeridi için anlık CPU/RAM (kernel32), GPU yük/sıcaklık/VRAM (nvidia-smi)
/// ve CPU sıcaklığı (Windows ThermalZone / LibreHardwareMonitor) okuyucusu.
/// </summary>
internal sealed class LiveTelemetry
{
    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;
    private bool _hasSample;
    private readonly string? _nvidiaSmiPath;

    public LiveTelemetry()
    {
        var p1 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "nvidia-smi.exe");
        var p2 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "NVIDIA Corporation", "NVSMI", "nvidia-smi.exe");
        _nvidiaSmiPath = File.Exists(p1) ? p1 : File.Exists(p2) ? p2 : null;
    }

    public (double CpuPercent, double RamPercent, long UsedRamBytes, long TotalRamBytes, TimeSpan Uptime) SampleFast()
    {
        var cpu = ReadCpuPercent();
        var (ramPct, usedRam, totalRam) = ReadMemory();
        var uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
        return (cpu, ramPct, usedRam, totalRam, uptime);
    }

    public async Task<GpuTelemetry?> ReadGpuAsync(CancellationToken ct = default)
    {
        if (_nvidiaSmiPath is null)
            return null;
        try
        {
            var psi = new ProcessStartInfo(_nvidiaSmiPath)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
            };
            psi.ArgumentList.Add("--query-gpu=utilization.gpu,temperature.gpu,memory.used,memory.total");
            psi.ArgumentList.Add("--format=csv,noheader,nounits");

            using var proc = Process.Start(psi);
            if (proc is null)
                return null;
            var line = (await proc.StandardOutput.ReadToEndAsync(ct)).Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            await proc.WaitForExitAsync(ct);
            if (proc.ExitCode != 0 || string.IsNullOrWhiteSpace(line))
                return null;

            var parts = line.Split(',').Select(s => s.Trim()).ToArray();
            if (parts.Length < 2)
                return null;

            double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var load);
            double? temp = double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var t) ? t : null;
            double? usedGb = parts.Length > 2 && double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var u) ? u / 1024.0 : null;
            double? totalGb = parts.Length > 3 && double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var tot) ? tot / 1024.0 : null;

            return new GpuTelemetry(Math.Clamp(load, 0, 100), temp, usedGb, totalGb);
        }
        catch (Exception)
        {
            return null;
        }
    }

    public async Task<double?> ReadCpuTempAsync(CancellationToken ct = default)
    {
        try
        {
            var readings = await Services.LiveSensors.ReadAsync(ct);
            // Önce CPU adına sahip sıcaklık, yoksa ilk geçerli termal bölge (GPU hariç)
            var cpuTemp = readings
                .Where(r => r.Kind == Mop.Core.Hardware.SensorKind.Temperature
                    && !r.Name.Contains("GPU", StringComparison.OrdinalIgnoreCase)
                    && !r.Name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)
                    && r.Value is >= 20 and <= 115)
                .OrderByDescending(r => r.Name.Contains("CPU", StringComparison.OrdinalIgnoreCase) || r.Name.Contains("Package", StringComparison.OrdinalIgnoreCase))
                .FirstOrDefault();
            return cpuTemp?.Value;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private double ReadCpuPercent()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user))
            return 0;

        var i = ToUInt64(idle);
        var k = ToUInt64(kernel);
        var u = ToUInt64(user);

        if (!_hasSample)
        {
            _prevIdle = i;
            _prevKernel = k;
            _prevUser = u;
            _hasSample = true;
            return 0;
        }

        var dIdle = i - _prevIdle;
        var dKernel = k - _prevKernel;
        var dUser = u - _prevUser;
        _prevIdle = i;
        _prevKernel = k;
        _prevUser = u;

        var total = dKernel + dUser;
        if (total == 0)
            return 0;
        var busy = total > dIdle ? total - dIdle : 0;
        return Math.Clamp((double)busy / total * 100.0, 0, 100);
    }

    private static (double Percent, long Used, long Total) ReadMemory()
    {
        var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (!GlobalMemoryStatusEx(ref status) || status.TotalPhys == 0)
            return (0, 0, 0);
        var total = (long)status.TotalPhys;
        var avail = (long)status.AvailPhys;
        var used = Math.Max(0, total - avail);
        var pct = Math.Clamp((double)used / total * 100.0, 0, 100);
        return (pct, used, total);
    }

    private static ulong ToUInt64(FileTime ft) => ((ulong)ft.High << 32) | ft.Low;

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint Low;
        public uint High;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FileTime idle, out FileTime kernel, out FileTime user);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);
}
