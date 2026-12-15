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

    [LibraryImport("shell32.dll")]
    private static partial int SHFileOperationW(ref ShFileOpStruct operation);
}
