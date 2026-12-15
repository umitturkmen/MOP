using System.Diagnostics;
using System.Runtime.InteropServices;
using Mop.Core.Abstractions;
using Mop.Core.Logging;

namespace Mop.Platform.Windows;

public sealed partial class WindowsFileActions : IFileActions
{
    public void Reveal(string path) =>
        Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { $"/select,{path}" }, UseShellExecute = true });

    public bool MoveToRecycleBin(IReadOnlyList<string> paths)
    {
        if (paths.Count == 0)
            return true;

        // pFrom: NUL ile ayrılmış, çift NUL ile biten yol listesi.
        var from = Marshal.StringToHGlobalUni(string.Join('\0', paths) + '\0');
        try
        {
            const uint FoDelete = 0x3;
            const ushort AllowUndo = 0x40, NoConfirmation = 0x10, Silent = 0x4, NoErrorUi = 0x400;
            var operation = new ShFileOpStruct
            {
                Function = FoDelete,
                From = from,
                Flags = AllowUndo | NoConfirmation | Silent | NoErrorUi,
            };
            var result = SHFileOperationW(ref operation);
            if (result != 0 || operation.AnyOperationsAborted != 0)
            {
                Log.Warn($"Moving {paths.Count} items to the Recycle Bin failed with code {result}.");
                return false;
            }
            return true;
        }
        finally
        {
            Marshal.FreeHGlobal(from);
        }
    }

    public IReadOnlyList<LockingProcess>? WhoIsUsing(string path) => FileLocks.WhoIsUsing(path);

    public bool EndProcess(LockingProcess process) => FileLocks.End(process);

    public int Shred(IReadOnlyList<string> paths) => Mop.Core.Cleaning.Shredder.Shred(paths, new WindowsCleaningPlatform().Guard);

    public bool ReplaceWithHardLink(string keep, string duplicate)
    {
        var temp = duplicate + ".mop-old";
        try
        {
            var a = new FileInfo(keep);
            var b = new FileInfo(duplicate);
            if (!a.Exists || !b.Exists || a.Length != b.Length || a.FullName.Equals(b.FullName, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(Path.GetPathRoot(a.FullName), Path.GetPathRoot(b.FullName), StringComparison.OrdinalIgnoreCase)
                || b.Attributes.HasFlag(FileAttributes.ReadOnly) || b.Attributes.HasFlag(FileAttributes.System))
                return false;
            File.Move(duplicate, temp);
            if (CreateHardLinkW(duplicate, keep, IntPtr.Zero) == 0)
            {
                File.Move(temp, duplicate);
                return false;
            }
            File.Delete(temp);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Hard link for '{duplicate}' failed: {ex.Message}");
            if (File.Exists(temp) && !File.Exists(duplicate))
                File.Move(temp, duplicate);
            return false;
        }
    }

    public async Task<bool> CompressFolderAsync(string folder, bool compress, Action<string> output, CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(folder) || folder.TrimEnd('\\').Length <= 2)
            return false; // Sürücünün tamamı sıkıştırılmaz.
        var step = new Mop.Core.Repair.RepairStep(Path.Combine(Environment.SystemDirectory, "compact.exe"),
            [compress ? "/C" : "/U", $"/S:{folder.TrimEnd('\\')}", "/I", "/Q"]);
        return await Mop.Core.Repair.RepairRunner.RunAsync([step], output, cancellationToken);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ShFileOpStruct
    {
        public IntPtr Hwnd;
        public uint Function;
        public IntPtr From;
        public IntPtr To;
        public ushort Flags;
        public int AnyOperationsAborted;
        public IntPtr NameMappings;
        public IntPtr ProgressTitle;
    }

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial int CreateHardLinkW(string newFileName, string existingFileName, IntPtr securityAttributes);

    [LibraryImport("shell32.dll")]
    private static partial int SHFileOperationW(ref ShFileOpStruct operation);
}
