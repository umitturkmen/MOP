using System.Runtime.InteropServices;

namespace Mop.App;

/// <summary>
/// Üst telemetri şeridi için sıfır-WMI, anlık CPU ve RAM okuyucu (kernel32 P/Invoke).
/// </summary>
internal sealed class LiveTelemetry
{
    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;
    private bool _hasSample;

    public (double CpuPercent, double RamPercent, long UsedRamBytes, long TotalRamBytes) Sample()
    {
        var cpu = ReadCpuPercent();
        var (ramPct, usedRam, totalRam) = ReadMemory();
        return (cpu, ramPct, usedRam, totalRam);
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
