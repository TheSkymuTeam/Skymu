using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Skia;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using static QRCoder.PayloadGenerator.SwissQrCode;

namespace Skymu.AvaloniaTools
{
    internal static class AvaloniaHelpers
    {

        public static async Task SetClipboardText(string text)
        {
            if (GetMainWindow()?.Clipboard is { } clipboard)
                await clipboard.SetTextAsync(text);
        }

        public static async Task<byte[]> ReadStorageFile(IStorageItem item)
        {
            if (item is not IStorageFile file)
                return null;

            using (var stream = await file.OpenReadAsync())
            using (var memory = new MemoryStream())
            {
                await stream.CopyToAsync(memory);
                return memory.ToArray();
            }
        }

        public static void ShutdownApp()
        {
            ((IClassicDesktopStyleApplicationLifetime)Application.Current.ApplicationLifetime).Shutdown();
        }

        public static Window GetMainWindow()
        {
            return (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)
                ?.MainWindow;
        }

        public static void SetMainWindow(Window window)
        {
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                desktop.MainWindow = window;
        }

        public static void PresentSkinnedWindow(Window dialog)
        {
            if (dialog == null)
                return;

            dialog.ShowInTaskbar = false;
            dialog.Topmost = true;

            var owner = GetMainWindow();
            if (owner != null && owner.IsVisible && owner.IsEnabled && !ReferenceEquals(owner, dialog))
            {
                dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                dialog.Show(owner);
            }
            else
            {
                dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                dialog.Show();
            }

            dialog.Activate();
            dialog.Focus();
            Dispatcher.UIThread.Post(
                () =>
                {
                    dialog.Activate();
                    dialog.Focus();
                    if (dialog is Forms.SkinnedWindow skinned && skinned.ButtonRight?.IsVisible == true)
                        skinned.ButtonRight.Focus();
                },
                DispatcherPriority.Input);
        }
    }
}