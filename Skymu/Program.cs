using System;
using Avalonia;
using Avalonia.Win32;
using Skymu.AvaloniaTools;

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
            // Windows 8 (NT 6.2) goes to ANGLE with low latency.
            // Windows 7 and earlier goes to Vulkan, then software rendering.
            // All other ANGLE modes are disabled because they are super fucking slow.
            var nt = Environment.OSVersion.Version;
            bool isWin8OrLater = nt.Major > 6 || (nt.Major == 6 && nt.Minor >= 2);

            var win32Options = isWin8OrLater
                ? new Win32PlatformOptions
                {
                    RenderingMode = new[]
                    {
                        Win32RenderingMode.AngleEgl,
                    },
                    CompositionMode = new[]
                    {
                        Win32CompositionMode.LowLatencyDxgiSwapChain,
                    },
                }
                : new Win32PlatformOptions
                {
                    RenderingMode = new[]
                    {
                        Win32RenderingMode.Vulkan,
                        Win32RenderingMode.Software,
                    },
                    CompositionMode = new[]
                    {
                        Win32CompositionMode.RedirectionSurface,
                    },
                };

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