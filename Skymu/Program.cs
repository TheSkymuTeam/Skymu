using System;
using Avalonia;
using Avalonia.Win32;
using Skymu.Avalonia;
using Skymu.Crossplatform;
using Skymu.Managers.Settings;
using NativeTheme.Avalonia;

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
             var win32Options = new Win32PlatformOptions
                {
                    RenderingMode = new[]
                    {
                        Win32RenderingMode.Wgl,
                        Win32RenderingMode.Software,

                    },
                    CompositionMode = new[]
                    {
                        Win32CompositionMode.DirectComposition,
                        Win32CompositionMode.RedirectionSurface,

                    },
                };

            if (!SettingsManager.UseHardwareAcceleration)
            {
                win32Options.RenderingMode = new[]
                {
                    Win32RenderingMode.Software
                };
            }

            var app = AppBuilder
                .Configure<Universal>()
                .UsePlatformDetect()
                .With(
                    new SkiaOptions
                    {
                        MaxGpuResourceSizeBytes = 256L * 1024 * 1024
                    }
                )
                .With(win32Options)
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