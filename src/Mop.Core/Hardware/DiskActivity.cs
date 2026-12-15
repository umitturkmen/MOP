namespace Mop.Core.Hardware;

public sealed record ProcessIoSample(int Pid, string Name, long ReadBytes, long WriteBytes);

public sealed record ProcessDiskActivity(
    int Pid,
    string Name,
    double ReadBytesPerSec,
    double WriteBytesPerSec,
    long TotalReadBytes,
    long TotalWriteBytes)
{
    public double TotalBytesPerSec => ReadBytesPerSec + WriteBytesPerSec;
}

public interface IDiskActivityMonitor
{
    IReadOnlyList<ProcessIoSample> CaptureSnapshot();
}

/// <summary>İki süreç I/O anlık görüntüsü arasındaki okuma/yazma hızlarını hesaplar.</summary>
public static class DiskActivityTracker
{
    public static IReadOnlyList<ProcessDiskActivity> ComputeRates(
        IReadOnlyList<ProcessIoSample> previous,
        IReadOnlyList<ProcessIoSample> current,
        double elapsedSeconds,
        int topCount = 15)
    {
        if (elapsedSeconds <= 0.01 || current.Count == 0)
            return [];

        var prevByPid = new Dictionary<int, ProcessIoSample>(previous.Count);
        foreach (var sample in previous)
            prevByPid[sample.Pid] = sample;

        var results = new List<ProcessDiskActivity>(current.Count);
        foreach (var curr in current)
        {
            if (!prevByPid.TryGetValue(curr.Pid, out var prev))
                continue;
            if (!string.Equals(prev.Name, curr.Name, StringComparison.OrdinalIgnoreCase))
                continue;

            var deltaRead = Math.Max(0, curr.ReadBytes - prev.ReadBytes);
            var deltaWrite = Math.Max(0, curr.WriteBytes - prev.WriteBytes);
            if (deltaRead == 0 && deltaWrite == 0)
                continue;

            results.Add(new ProcessDiskActivity(
                curr.Pid,
                curr.Name,
                deltaRead / elapsedSeconds,
                deltaWrite / elapsedSeconds,
                curr.ReadBytes,
                curr.WriteBytes));
        }

        return results
            .OrderByDescending(r => r.TotalBytesPerSec)
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .Take(topCount)
            .ToList();
    }
}
