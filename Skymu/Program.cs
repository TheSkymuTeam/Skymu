using Avalonia;
using Skymu.AvaloniaTools;
using System;

namespace Skymu
{
    internal static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            DWriteGdiClassicHook.Install();
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }

        public static AppBuilder BuildAvaloniaApp()
        {
            var app = AppBuilder.Configure<Universal>()
                .UsePlatformDetect()
                .With(new SkiaOptions
                {
                    MaxGpuResourceSizeBytes = 128L * 1024 * 1024
                })
                .AfterSetup(_ =>
                {
                    GdiAdvancePatch.Install();
                    NativeNotifications.Register();
                });
#if DEBUG
            app.LogToTrace();
#endif
            return app;
        }
    }
}