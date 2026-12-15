using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Mop.Platform.Windows.Programs;

/// <summary>
/// Kaldırıcı süreçlerini bir Windows Job Object'e bağlayarak başlattığı tüm alt süreçlerin
/// (ör. Inno/NSIS/MSI alt kaldırıcıları) tamamen bitmesini bekler (BCU / DeepUninstall yöntemi).
/// </summary>
internal static partial class JobObjectWaiter
{
    private const int JobObjectBasicAccountingInformationClass = 1;

    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectBasicAccountingInformation
    {
        public long TotalUserTime;
        public long TotalKernelTime;
        public long ThisPeriodTotalUserTime;
        public long ThisPeriodTotalKernelTime;
        public uint TotalPageFaultCount;
        public uint TotalProcesses;
        public uint ActiveProcesses;
        public uint TotalTerminatedProcesses;
    }

    public static async Task WaitForProcessTreeAsync(Process process, CancellationToken cancellationToken)
    {
        nint job = 0;
        var assigned = false;
        try
        {
            job = CreateJobObjectW(0, null);
            if (job != 0)
                assigned = AssignProcessToJobObject(job, process.Handle);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            assigned = false;
        }

        try
        {
            await process.WaitForExitAsync(cancellationToken);
            if (!assigned || job == 0)
                return;

            // Alt süreçlerin de kapanmasını en fazla 5 dakika bekle.
            var deadline = DateTime.UtcNow.AddMinutes(5);
            while (DateTime.UtcNow < deadline && !cancellationToken.IsCancellationRequested)
            {
                if (!HasActiveProcesses(job))
                    break;
                await Task.Delay(250, cancellationToken);
            }
        }
        finally
        {
            if (job != 0)
                CloseHandle(job);
        }
    }

    private static unsafe bool HasActiveProcesses(nint job)
    {
        JobObjectBasicAccountingInformation info = default;
        if (!QueryInformationJobObject(job, JobObjectBasicAccountingInformationClass, (nint)(&info), (uint)sizeof(JobObjectBasicAccountingInformation), out _))
            return false;
        return info.ActiveProcesses > 0;
    }

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateJobObjectW(nint lpJobAttributes, string? lpName);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AssignProcessToJobObject(nint hJob, nint hProcess);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool QueryInformationJobObject(nint hJob, int infoClass, nint lpJobObjectInfo, uint cbJobObjectInfoLength, out uint lpReturnLength);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint hObject);
}
