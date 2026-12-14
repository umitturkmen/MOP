using System.Runtime.CompilerServices;
using Mop.Core.Logging;

namespace Mop.Tests;

internal static class TestSetup
{
    /// <summary>Testlerin log'u kullanıcının gerçek log klasörüne değil geçici klasöre yazılır.</summary>
    [ModuleInitializer]
    internal static void RedirectLogs() => Log.Directory = Path.Combine(Path.GetTempPath(), "mop-tests", "logs");
}
