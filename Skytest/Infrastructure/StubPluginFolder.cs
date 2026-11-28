/*==========================================================*/
// Copyright © The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
/*==========================================================*/
// Modification or redistribution of this code is governed
// by the terms set out in the project license agreement.
// If you do not comply with those terms, you may not
// modify or distribute any original code from the project.
/*==========================================================*/
// License: https://skymu.app/legal/license
// SPDX-License-Identifier: AGPL-3.0-or-later
/*==========================================================*/

using System;
using System.IO;
using System.Linq;

namespace Skytest
{
    internal sealed class StubPluginFolder : IDisposable
    {
        internal string Path { get; }
        internal string PluginPath { get; }

        internal StubPluginFolder()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "SkytestPlugin_" + Guid.NewGuid().ToString("N"));
            PluginPath = System.IO.Path.Combine(Path, "stub.smp");
            Directory.CreateDirectory(PluginPath);

            string source = typeof(Stub.Core).Assembly.Location;
            foreach (string file in Directory.GetFiles(AppContext.BaseDirectory, "*.dll")
                .Where(f => ShouldCopy(System.IO.Path.GetFileName(f))))
                File.Copy(file, System.IO.Path.Combine(PluginPath, System.IO.Path.GetFileName(file)), true);

            File.Copy(source, System.IO.Path.Combine(PluginPath, "smp.stub.dll"), true);
        }

        private static bool ShouldCopy(string name)
        {
            return name == "Yggdrasil.dll"
                || name.StartsWith("NAudio", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("NLayer", StringComparison.OrdinalIgnoreCase)
                || name == "smp.stub.dll";
        }

        public void Dispose()
        {
            try { Directory.Delete(Path, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
