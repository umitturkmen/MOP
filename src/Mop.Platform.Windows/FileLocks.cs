using System.Diagnostics;
using System.Runtime.InteropServices;
using Mop.Core.Abstractions;
using Mop.Core.Logging;

namespace Mop.Platform.Windows;

/// <summary>
/// Restart Manager ile bir dosyayı açık tutan süreçleri bulur (Windows Installer'ın "şu programları
/// kapatın" listesinin kaynağı). Yönetici yetkisi istemez.
/// </summary>
internal static unsafe partial class FileLocks
{
    private const int ErrorMoreData = 234;
    private const int AppTypeService = 3;
    private const int AppTypeCritical = 1000;

    public static IReadOnlyList<LockingProcess>? WhoIsUsing(string path)
    {
        var key = stackalloc char[33];
        if (RmStartSession(out var session, 0, key) != 0)
            return null;
        try
        {
            fixed (char* file = path)
            {
                var files = &file;
                if (RmRegisterResources(session, 1, files, 0, null, 0, null) != 0)
                    return null;
            }

            uint count = 8;
            while (true)
            {
                var buffer = new RmProcessInfo[count];
                int result;
                uint needed;
                fixed (RmProcessInfo* infos = buffer)
                    result = RmGetList(session, out needed, ref count, infos, out _);
                if (result == ErrorMoreData)
                {
                    count = needed + 4; // Bu arada yeni süreç eklenebilir.
                    continue;
                }
                if (result != 0)
                    return null;
                return buffer.Take((int)count).Select(ToProcess).ToList();
            }
        }
        finally
        {
            RmEndSession(session);
        }
    }

    public static bool End(LockingProcess process)
    {
        if (!process.CanEnd)
            return false;
        try
        {
            using var target = Process.GetProcessById(process.Id);
            if (target.StartTime.ToFileTimeUtc() != process.StartTime)
                return false; // Kimlik başka bir sürece geçmiş.
            target.Kill();
            return target.WaitForExit(5000);
        }
        catch (ArgumentException)
        {
            return true; // Zaten kapanmış.
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            Log.Warn($"Process {process.Id} could not be ended: {ex.Message}");
            return false;
        }
    }

    private static LockingProcess ToProcess(RmProcessInfo info)
    {
        var name = new string(info.AppName);
        var service = new string(info.ServiceShortName);
        var start = ((long)info.Process.StartTimeHigh << 32) | info.Process.StartTimeLow;
        // Servisler ve sistem için kritik süreçler buradan kapatılmaz.
        var canEnd = info.ApplicationType is not (AppTypeService or AppTypeCritical) && info.Process.ProcessId != Environment.ProcessId;
        return new LockingProcess((int)info.Process.ProcessId, start, name.Length > 0 ? name : $"PID {info.Process.ProcessId}",
            service.Length > 0 ? service : null, canEnd);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RmUniqueProcess
    {
        public uint ProcessId;
        public uint StartTimeLow;
        public uint StartTimeHigh;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct RmProcessInfo
    {
        public RmUniqueProcess Process;
        public fixed char AppName[256];
        public fixed char ServiceShortName[64];
        public int ApplicationType;
        public uint AppStatus;
        public uint TsSessionId;
        public int Restartable;
    }

    [LibraryImport("rstrtmgr.dll")]
    private static partial int RmStartSession(out uint session, uint flags, char* key);

    [LibraryImport("rstrtmgr.dll")]
    private static partial int RmRegisterResources(uint session, uint fileCount, char** files, uint appCount, RmUniqueProcess* apps, uint serviceCount, char** services);

    [LibraryImport("rstrtmgr.dll")]
    private static partial int RmGetList(uint session, out uint needed, ref uint count, RmProcessInfo* infos, out uint rebootReasons);

    [LibraryImport("rstrtmgr.dll")]
    private static partial int RmEndSession(uint session);
}
