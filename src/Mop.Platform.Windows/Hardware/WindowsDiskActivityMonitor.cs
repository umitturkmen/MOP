using System.Diagnostics;
using System.Runtime.InteropServices;
using Mop.Core.Hardware;

namespace Mop.Platform.Windows.Hardware;

/// <summary>Win32 GetProcessIoCounters ile yönetici yetkisi gerektirmeden süreç bazlı disk I/O okur.</summary>
public sealed partial class WindowsDiskActivityMonitor : IDiskActivityMonitor
{
    private const uint ProcessQueryLimitedInformation = 0x1000;

    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    public IReadOnlyList<ProcessIoSample> CaptureSnapshot()
    {
        var list = new List<ProcessIoSample>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                if (process.Id <= 4)
                    continue;
                var handle = OpenProcess(ProcessQueryLimitedInformation, inheritHandle: false, process.Id);
                if (handle == 0)
                    continue;
                try
                {
                    if (GetProcessIoCounters(handle, out var counters))
                    {
                        var read = counters.ReadTransferCount > long.MaxValue ? long.MaxValue : (long)counters.ReadTransferCount;
                        var write = counters.WriteTransferCount > long.MaxValue ? long.MaxValue : (long)counters.WriteTransferCount;
                        list.Add(new ProcessIoSample(process.Id, process.ProcessName, read, write));
                    }
                }
                finally
                {
                    CloseHandle(handle);
                }
            }
        }
        return list;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint OpenProcess(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, int processId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetProcessIoCounters(nint hProcess, out IoCounters lpIoCounters);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint hObject);
}
