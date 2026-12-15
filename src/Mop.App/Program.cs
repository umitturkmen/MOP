using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Fonts;
using Mop.Core.Abstractions;
using Mop.Core.Logging;
using Mop.Platform.Windows;

namespace Mop.App;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Yetkili mod: arayüz açılmaz, sadece istenen komut çalışır.
        if (args.Length > 0 && args[0] == ElevatedCommand.Switch)
            return ElevatedHost.Run(args[1..]);

        // Komut satırı: pencere açılmaz.
        if (args.Length > 0 && Cli.Commands.Contains(args[0], StringComparer.OrdinalIgnoreCase))
            return Cli.Run(args);

        Log.Info($"MOP {typeof(Program).Assembly.GetName().Version} starting.");
        // Avalonia'nın uyarı ve hataları (ör. bağlama hataları) da log dosyasına gider.
        System.Diagnostics.Trace.Listeners.Add(new LogTraceListener());
        try
        {
            return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex)
        {
            Log.Error("Unhandled exception, the app is closing.", ex);
            throw;
        }
    }

    private const string FontKey = "fonts:Mop";

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .ConfigureFonts(fonts => fonts.AddFontCollection(
                new EmbeddedFontCollection(new Uri(FontKey), new Uri("avares://MOP/Assets/Fonts"))))
            .With(new FontManagerOptions { DefaultFamilyName = $"{FontKey}#Schibsted Grotesk" })
            .LogToTrace(Avalonia.Logging.LogEventLevel.Warning);
}

/// <summary>Trace çıktısını MOP log'una aktarır.</summary>
internal sealed class LogTraceListener : System.Diagnostics.TraceListener
{
    public override void Write(string? message)
    {
    }

    public override void WriteLine(string? message)
    {
        if (!string.IsNullOrWhiteSpace(message))
            Log.Warn($"[Avalonia] {message}");
    }
}
