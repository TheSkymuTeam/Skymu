/*==========================================================*/
// Yggdrasil API copyright © OmegaAOL 2026.
/*==========================================================*/
// License: https://opensource.org/license/mit
// SPDX-License-Identifier: MIT
/*==========================================================*/

using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Yggdrasil.Tools.Windows
{
    public class LibraryHelper
    {
        const uint LOAD_WITH_ALTERED_SEARCH_PATH = 0x00000008;
        const int RTLD_NOW = 0x0002;

        [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern IntPtr LoadLibraryEx(
            string lpFileName,
            IntPtr hFile,
            uint dwFlags
        );

        [DllImport("libdl.so.2", EntryPoint = "dlopen")]
        static extern IntPtr dlopenLinux(string path, int flags);

        [DllImport("/usr/lib/libSystem.B.dylib", EntryPoint = "dlopen")]
        static extern IntPtr dlopenMac(string path, int flags);

        public static IntPtr ImportDllFromArchedFolder(string dll, string x86 = "x86", string x64 = "x64", string arm32 = "arm32", string arm64 = "arm64")
        {
            bool isWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
            bool isMac = RuntimeInformation.IsOSPlatform(OSPlatform.OSX);
            bool isLinux = RuntimeInformation.IsOSPlatform(OSPlatform.Linux);

            string arch;
            if (RuntimeInformation.ProcessArchitecture == Architecture.X64)
                arch = x64;
            else if (RuntimeInformation.ProcessArchitecture == Architecture.X86)
                arch = x86;
            else if (RuntimeInformation.ProcessArchitecture == Architecture.Arm64)
                arch = arm64;
            else if (RuntimeInformation.ProcessArchitecture == Architecture.Arm)
                arch = arm32;
            else
            {
                Debug.WriteLine($"[YGGDRASIL-TOOLS] Could not load DLL: your runtime architecture is not supported by Yggdrasil.");
                throw new PlatformNotSupportedException();
            }

            if (!isWindows)
            {
                if (!isLinux && !isMac)
                {
                    Debug.WriteLine($"[YGGDRASIL-TOOLS] Could not load DLL: your operating system is not supported by Yggdrasil.");
                    throw new PlatformNotSupportedException();
                }

                if (arch != x64 && arch != arm64)
                {
                    Debug.WriteLine($"[YGGDRASIL-TOOLS] Could not load DLL: native binaries for architecture ({arch}) are not distributed.");
                    throw new PlatformNotSupportedException();
                }

                arch = "native/" + (isMac ? "osx-" : "linux-") + arch;
                dll = Path.Combine(arch, Path.Combine(Path.GetDirectoryName(dll) ?? string.Empty,
                    Path.GetFileNameWithoutExtension(dll) + (isMac ? ".dylib" : ".so")));
            }
            else
            {
                arch = "native/windows-" + arch;
                dll = Path.Combine(arch, dll);
            }

            string path = Path.Combine(Path.GetDirectoryName(Assembly.GetCallingAssembly().Location), dll);
            Debug.WriteLine($"[YGGDRASIL-TOOLS] Loading native DLL ({dll}) from path ({path})");

            IntPtr handle = LoadNativeLibrary(path, isWindows, isMac);

            if (handle == IntPtr.Zero)
            {
                Debug.WriteLine($"[YGGDRASIL-TOOLS] DLL not found. This probably means that binaries for your platform ({arch}) are not distributed with this plugin.");
                throw new DllNotFoundException(path);
            }

            return handle;
        }

        static IntPtr LoadNativeLibrary(string path, bool isWindows, bool isMac)
        {
            if (isWindows)
                return LoadLibraryEx(path, IntPtr.Zero, LOAD_WITH_ALTERED_SEARCH_PATH);

            Type nativeLibrary = Type.GetType("System.Runtime.InteropServices.NativeLibrary, System.Runtime.InteropServices")
                ?? Type.GetType("System.Runtime.InteropServices.NativeLibrary, System.Private.CoreLib")
                ?? Type.GetType("System.Runtime.InteropServices.NativeLibrary");
            MethodInfo load = nativeLibrary?.GetMethod("Load", new[] { typeof(string) });

            if (load != null)
            {
                try
                {
                    return (IntPtr)load.Invoke(null, new object[] { path });
                }
                catch (TargetInvocationException)
                {
                    return IntPtr.Zero;
                }
            }

            return isMac ? dlopenMac(path, RTLD_NOW) : dlopenLinux(path, RTLD_NOW);
        }
    }
}
