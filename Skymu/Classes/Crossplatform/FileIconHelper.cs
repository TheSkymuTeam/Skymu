/*==========================================================*/
// Copyright © The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
/*==========================================================*/
// Modification or redistribution of this code is governed
// by the terms set out in the GNU General Public License 3.0.
/*==========================================================*/
// License: https://www.skymu.app/licenses/gpl-3.0
// SPDX-License-Identifier: GPL-3.0-or-later
/*==========================================================*/

using Avalonia.Media.Imaging;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Skymu.Crossplatform
{
    internal static class FileIconHelper
    {
        private static readonly ConcurrentDictionary<string, Bitmap> Cache =
            new ConcurrentDictionary<string, Bitmap>();

        public static Bitmap GetIcon(string fileName)
        {
            string extension = Path.GetExtension(fileName);
            if (string.IsNullOrWhiteSpace(extension))
                return null;

            string key = extension.ToLowerInvariant();
            if (Cache.TryGetValue(key, out Bitmap cached))
                return cached;

            Bitmap icon = null;
            try
            {
                if (OperatingSystem.IsWindows())
                    icon = GetWindowsIcon(key);
                else if (OperatingSystem.IsMacOS())
                    icon = GetMacIcon(key);
                else if (OperatingSystem.IsLinux())
                    icon = GetLinuxIcon(key);
            }
            catch
            {
                icon = null;
            }

            return icon == null ? null : Cache.GetOrAdd(key, icon);
        }

        [SupportedOSPlatform("windows")]
        private static Bitmap GetWindowsIcon(string extension)
        {
            var info = new ShFileInfo();
            IntPtr result = SHGetFileInfo(
                "file" + extension,
                FileAttributeNormal,
                ref info,
                (uint)Marshal.SizeOf(info),
                ShgfiSysIconIndex | ShgfiUseFileAttributes
            );

            if (result != IntPtr.Zero)
            {
                Guid iid = IidImageList;
                if (SHGetImageList(ShilExtraLarge, ref iid, out IImageList list) == 0 && list != null)
                {
                    try
                    {
                        IntPtr hIcon = IntPtr.Zero;
                        if (list.GetIcon(info.iIcon, IldTransparent, ref hIcon) == 0 && hIcon != IntPtr.Zero)
                        {
                            try { return BitmapFromHIcon(hIcon); }
                            finally { DestroyIcon(hIcon); }
                        }
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(list);
                    }
                }
            }

            info = new ShFileInfo();
            result = SHGetFileInfo(
                "file" + extension,
                FileAttributeNormal,
                ref info,
                (uint)Marshal.SizeOf(info),
                ShgfiIcon | ShgfiUseFileAttributes | ShgfiLargeIcon
            );
            if (result == IntPtr.Zero || info.hIcon == IntPtr.Zero)
                return null;

            try
            {
                return BitmapFromHIcon(info.hIcon);
            }
            finally
            {
                DestroyIcon(info.hIcon);
            }
        }

        [SupportedOSPlatform("windows")]
        private static Bitmap BitmapFromHIcon(IntPtr hIcon)
        {
            using (System.Drawing.Icon drawingIcon = System.Drawing.Icon.FromHandle(hIcon))
            using (System.Drawing.Bitmap drawingBitmap = drawingIcon.ToBitmap())
            using (var stream = new MemoryStream())
            {
                drawingBitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
                stream.Position = 0;
                return new Bitmap(stream);
            }
        }

        [SupportedOSPlatform("macos")]
        private static Bitmap GetMacIcon(string extension)
        {
            IntPtr workspaceClass = objc_getClass("NSWorkspace");
            IntPtr sharedSelector = sel_registerName("sharedWorkspace");
            IntPtr workspace = SendIntPtr(workspaceClass, sharedSelector);
            if (workspace == IntPtr.Zero)
                return null;

            IntPtr type = CreateNSString(extension);
            if (type == IntPtr.Zero)
                return null;

            IntPtr iconSelector = sel_registerName("iconForFileType:");
            IntPtr image = SendIntPtr(workspace, iconSelector, type);
            return image == IntPtr.Zero ? null : BitmapFromNsImage(image);
        }

        [SupportedOSPlatform("macos")]
        private static IntPtr CreateNSString(string value)
        {
            IntPtr stringClass = objc_getClass("NSString");
            IntPtr selector = sel_registerName("stringWithUTF8String:");
            IntPtr utf8 = Marshal.StringToCoTaskMemUTF8(value);
            try
            {
                return SendIntPtr(stringClass, selector, utf8);
            }
            finally
            {
                Marshal.FreeCoTaskMem(utf8);
            }
        }

        [SupportedOSPlatform("macos")]
        private static Bitmap BitmapFromNsImage(IntPtr image)
        {
            IntPtr tiffSelector = sel_registerName("TIFFRepresentation");
            IntPtr tiff = SendIntPtr(image, tiffSelector);
            if (tiff == IntPtr.Zero)
                return null;

            IntPtr repClass = objc_getClass("NSBitmapImageRep");
            IntPtr repSelector = sel_registerName("imageRepWithData:");
            IntPtr rep = SendIntPtr(repClass, repSelector, tiff);
            if (rep == IntPtr.Zero)
                return null;

            IntPtr pngSelector = sel_registerName("representationUsingType:properties:");
            IntPtr png = SendIntPtr(rep, pngSelector, (IntPtr)PngFileType, IntPtr.Zero);
            if (png == IntPtr.Zero)
                return null;

            IntPtr bytesSelector = sel_registerName("bytes");
            IntPtr lengthSelector = sel_registerName("length");
            IntPtr bytes = SendIntPtr(png, bytesSelector);
            nuint length = SendNUInt(png, lengthSelector);
            if (bytes == IntPtr.Zero || length == 0 || length > int.MaxValue)
                return null;

            byte[] buffer = new byte[(int)length];
            Marshal.Copy(bytes, buffer, 0, buffer.Length);
            using (var stream = new MemoryStream(buffer))
                return new Bitmap(stream);
        }

        [SupportedOSPlatform("linux")]
        private static Bitmap GetLinuxIcon(string extension)
        {
            string mime = FindMimeType(extension);
            if (string.IsNullOrWhiteSpace(mime))
                return null;

            string iconName = FindDesktopIconName(mime);
            if (string.IsNullOrWhiteSpace(iconName))
                iconName = mime.Replace('/', '-');

            return LoadLinuxIcon(iconName) ?? LoadLinuxIcon(mime.Replace('/', '-'));
        }

        private static string FindMimeType(string extension)
        {
            string target = extension.TrimStart('.');
            if (target.Length == 0)
                return null;

            foreach (string path in GetGlobsPaths())
            {
                if (!File.Exists(path))
                    continue;

                int bestWeight = -1;
                string bestMime = null;
                foreach (string line in File.ReadLines(path))
                {
                    if (string.IsNullOrWhiteSpace(line) || line[0] == '#')
                        continue;

                    string[] parts = line.Split(':');
                    if (parts.Length < 3 || !int.TryParse(parts[0], out int weight))
                        continue;
                    if (weight <= bestWeight || parts[2].Length < 3 || parts[2][0] != '*'
                        || parts[2][1] != '.')
                        continue;
                    if (!string.Equals(parts[2].Substring(2), target, StringComparison.OrdinalIgnoreCase))
                        continue;

                    bestWeight = weight;
                    bestMime = parts[1];
                }

                if (bestMime != null)
                    return bestMime;
            }

            return null;
        }

        private static IEnumerable<string> GetGlobsPaths()
        {
            string dataHome = GetDataHome();
            yield return Path.Combine(dataHome, "mime", "globs");
            yield return "/usr/local/share/mime/globs";
            yield return "/usr/share/mime/globs";
        }

        private static string FindDesktopIconName(string mime)
        {
            foreach (string path in GetMimeAppsPaths())
            {
                if (!File.Exists(path))
                    continue;

                string desktop = ReadDefaultDesktop(path, mime);
                if (string.IsNullOrWhiteSpace(desktop))
                    continue;

                foreach (string directory in GetApplicationDirectories())
                {
                    string desktopPath = Path.Combine(directory, desktop);
                    if (!File.Exists(desktopPath))
                        continue;

                    string icon = ReadDesktopIcon(desktopPath);
                    if (!string.IsNullOrWhiteSpace(icon))
                        return icon;
                }
            }

            return null;
        }

        private static IEnumerable<string> GetMimeAppsPaths()
        {
            string configHome = GetConfigHome();
            string dataHome = GetDataHome();
            yield return Path.Combine(configHome, "mimeapps.list");
            yield return Path.Combine(dataHome, "applications", "mimeapps.list");
            yield return "/etc/xdg/mimeapps.list";
            yield return "/usr/local/share/applications/mimeapps.list";
            yield return "/usr/share/applications/mimeapps.list";
        }

        private static IEnumerable<string> GetApplicationDirectories()
        {
            string dataHome = GetDataHome();
            yield return Path.Combine(dataHome, "applications");
            yield return Path.Combine(dataHome, "flatpak", "exports", "share", "applications");
            yield return "/var/lib/flatpak/exports/share/applications";
            yield return "/var/lib/snapd/desktop/applications";
            yield return "/usr/local/share/applications";
            yield return "/usr/share/applications";
        }

        private static string ReadDefaultDesktop(string path, string mime)
        {
            bool inSection = false;
            foreach (string line in File.ReadLines(path))
            {
                string trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed[0] == '#')
                    continue;
                if (trimmed[0] == '[')
                {
                    inSection = string.Equals(trimmed, "[Default Applications]", StringComparison.Ordinal);
                    continue;
                }
                if (!inSection)
                    continue;

                int separator = trimmed.IndexOf('=');
                if (separator <= 0)
                    continue;
                if (!string.Equals(trimmed.Substring(0, separator).Trim(), mime, StringComparison.OrdinalIgnoreCase))
                    continue;

                foreach (string desktop in trimmed.Substring(separator + 1).Split(';'))
                {
                    if (!string.IsNullOrWhiteSpace(desktop))
                        return desktop.Trim();
                }
            }

            return null;
        }

        private static string ReadDesktopIcon(string path)
        {
            bool inSection = false;
            foreach (string line in File.ReadLines(path))
            {
                string trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed[0] == '#')
                    continue;
                if (trimmed[0] == '[')
                {
                    if (inSection)
                        break;
                    inSection = string.Equals(trimmed, "[Desktop Entry]", StringComparison.Ordinal);
                    continue;
                }
                if (!inSection || !trimmed.StartsWith("Icon=", StringComparison.Ordinal))
                    continue;

                string icon = trimmed.Substring(5).Trim();
                if (icon.Length > 0)
                    return icon;
            }

            return null;
        }

        private static Bitmap LoadLinuxIcon(string iconName)
        {
            if (Path.IsPathRooted(iconName) && File.Exists(iconName))
                return LoadBitmap(iconName);

            string theme = GetIconTheme();
            foreach (string root in GetIconRoots())
            {
                if (!Directory.Exists(root))
                    continue;

                if (!string.IsNullOrWhiteSpace(theme))
                {
                    Bitmap result = FindIconInTheme(Path.Combine(root, theme), iconName);
                    if (result != null)
                        return result;
                }

                foreach (string directory in Directory.EnumerateDirectories(root)
                             .OrderBy(path => path, StringComparer.Ordinal))
                {
                    Bitmap result = FindIconInTheme(directory, iconName);
                    if (result != null)
                        return result;
                }
            }

            foreach (string directory in GetPixmapDirectories())
            {
                Bitmap result = FindIconInDirectory(directory, iconName);
                if (result != null)
                    return result;
            }

            return null;
        }

        private static IEnumerable<string> GetIconRoots()
        {
            string dataHome = GetDataHome();
            yield return Path.Combine(dataHome, "icons");
            yield return "/usr/local/share/icons";
            yield return "/usr/share/icons";
        }

        private static IEnumerable<string> GetPixmapDirectories()
        {
            string dataHome = GetDataHome();
            yield return Path.Combine(dataHome, "pixmaps");
            yield return "/usr/local/share/pixmaps";
            yield return "/usr/share/pixmaps";
        }

        private static Bitmap FindIconInTheme(string directory, string iconName)
        {
            if (!Directory.Exists(directory))
                return null;

            string[] folders =
            {
                "48x48/apps",
                "48x48/mimetypes",
                "48/apps",
                "48/mimetypes",
                "scalable/apps",
                "scalable/mimetypes",
                "64x64/apps",
                "64x64/mimetypes",
                "32x32/apps",
                "32x32/mimetypes"
            };
            foreach (string folder in folders)
            {
                Bitmap result = FindIconInDirectory(Path.Combine(directory, folder), iconName);
                if (result != null)
                    return result;
            }

            return FindIconInDirectory(directory, iconName);
        }

        private static Bitmap FindIconInDirectory(string directory, string iconName)
        {
            if (!Directory.Exists(directory))
                return null;

            string[] extensions = { ".png", ".jpg", ".jpeg", ".bmp" };
            foreach (string extension in extensions)
            {
                string path = Path.Combine(directory, iconName + extension);
                if (!File.Exists(path))
                    continue;

                Bitmap bitmap = LoadBitmap(path);
                if (bitmap != null)
                    return bitmap;
            }

            string svg = Path.Combine(directory, iconName + ".svg");
            return File.Exists(svg) ? LoadSvg(svg) : null;
        }

        private static Bitmap LoadSvg(string path)
        {
            try
            {
                var start = new ProcessStartInfo("rsvg-convert")
                {
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                start.ArgumentList.Add("-w");
                start.ArgumentList.Add("48");
                start.ArgumentList.Add("-h");
                start.ArgumentList.Add("48");
                start.ArgumentList.Add(path);

                using (Process process = Process.Start(start))
                {
                    if (process == null)
                        return null;
                    using (var stream = new MemoryStream())
                    {
                        process.StandardOutput.BaseStream.CopyTo(stream);
                        process.WaitForExit();
                        if (process.ExitCode != 0 || stream.Length == 0)
                            return null;
                        stream.Position = 0;
                        return new Bitmap(stream);
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        private static Bitmap LoadBitmap(string path)
        {
            try
            {
                using (Stream stream = File.OpenRead(path))
                    return new Bitmap(stream);
            }
            catch
            {
                return null;
            }
        }

        private static string GetIconTheme()
        {
            string configHome = GetConfigHome();
            foreach (string name in new[] { "gtk-3.0", "gtk-4.0" })
            {
                string path = Path.Combine(configHome, name, "settings.ini");
                if (!File.Exists(path))
                    continue;

                foreach (string line in File.ReadLines(path))
                {
                    string trimmed = line.Trim();
                    if (trimmed.StartsWith("gtk-icon-theme-name=", StringComparison.Ordinal))
                    {
                        string theme = trimmed.Substring(20).Trim();
                        if (theme.Length > 0)
                            return theme;
                    }
                }
            }

            return null;
        }

        private static string GetConfigHome()
        {
            string configured = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
            if (!string.IsNullOrWhiteSpace(configured))
                return configured;

            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(profile, ".config");
        }

        private static string GetDataHome()
        {
            string configured = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
            if (!string.IsNullOrWhiteSpace(configured))
                return configured;

            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(profile, ".local", "share");
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ShFileInfo
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(
            string pszPath,
            uint dwFileAttributes,
            ref ShFileInfo psfi,
            uint cbFileInfo,
            uint uFlags
        );

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_getClass")]
        private static extern IntPtr objc_getClass(string name);

        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "sel_registerName")]
        private static extern IntPtr sel_registerName(string name);

        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")]
        private static extern IntPtr SendIntPtr(IntPtr receiver, IntPtr selector);

        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")]
        private static extern IntPtr SendIntPtr(IntPtr receiver, IntPtr selector, IntPtr argument);

        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")]
        private static extern IntPtr SendIntPtr(
            IntPtr receiver,
            IntPtr selector,
            IntPtr argument1,
            IntPtr argument2
        );

        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")]
        private static extern nuint SendNUInt(IntPtr receiver, IntPtr selector);

        [ComImport, Guid("46EB5926-582E-4017-9FDF-E8998DAA0950"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IImageList
        {
            [PreserveSig] int Add(IntPtr hbmImage, IntPtr hbmMask, ref int pi);
            [PreserveSig] int ReplaceIcon(int i, IntPtr hicon, ref int pi);
            [PreserveSig] int SetOverlayImage(int iImage, int iOverlay);
            [PreserveSig] int Replace(int i, IntPtr hbmImage, IntPtr hbmMask);
            [PreserveSig] int AddMasked(IntPtr hbmImage, int crMask, ref int pi);
            [PreserveSig] int Draw(IntPtr pimldp);
            [PreserveSig] int Remove(int i);
            [PreserveSig] int GetIcon(int i, int flags, ref IntPtr picon);
        }

        [DllImport("shell32.dll")]
        private static extern int SHGetImageList(int iImageList, ref Guid riid, out IImageList ppv);

        private static readonly Guid IidImageList = new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950");
        private const uint ShgfiSysIconIndex = 0x4000;
        private const int ShilExtraLarge = 0x2;
        private const int IldTransparent = 0x1;

        private const uint FileAttributeNormal = 0x80;
        private const uint ShgfiIcon = 0x100;
        private const uint ShgfiUseFileAttributes = 0x10;
        private const uint ShgfiLargeIcon = 0x0;
        private const int PngFileType = 4;
    }
}
