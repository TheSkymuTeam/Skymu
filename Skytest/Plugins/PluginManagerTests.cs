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
using System.Linq;
using System.Reflection;
using Skymu;
using Stub;
using Xunit;
using Yggdrasil;
using Yggdrasil.Bottles;

namespace Skytest.Plugins
{
    public class PluginManagerTests
    {
        private static readonly Type Manager = typeof(Universal).Assembly.GetType(
            "Skymu.Plugins.PluginManager",
            throwOnError: true
        );

        private static ICore[] Load(string path)
        {
            StubApp.Ensure();
            var method = Manager.GetMethod("Load", BindingFlags.Public | BindingFlags.Static);
            return (ICore[])method.Invoke(null, new object[] { path });
        }

        private static void DisposeAll()
        {
            var method = Manager.GetMethod("DisposeAll", BindingFlags.Public | BindingFlags.Static);
            method.Invoke(null, null);
        }

        private static bool HasHandler(Core plugin, string eventName, string methodName)
        {
            var field = typeof(Core).GetField(eventName, BindingFlags.Instance | BindingFlags.NonPublic);
            var handler = (Delegate)field.GetValue(plugin);
            return handler != null && handler.GetInvocationList().Any(d => d.Method.Name == methodName);
        }

        [Fact]
        public void Load_StubPluginFolder_ReturnsStubCore()
        {
            using var folder = new StubPluginFolder();
            var plugins = Load(folder.Path);
            var plugin = Assert.Single(plugins);
            Assert.Equal("Stub plugin", plugin.Name);
            Assert.Equal("stub", plugin.InternalName);
            plugin.Dispose();
        }

        [Fact]
        public void Load_StubPluginFolder_WiresUniversalHandlers()
        {
            using var folder = new StubPluginFolder();
            var plugins = Load(folder.Path);
            var plugin = Assert.IsType<Core>(Assert.Single(plugins));
            Assert.True(HasHandler(plugin, "DialogTube", "PluginDialogHandler"));
            Assert.True(HasHandler(plugin, "MessageTube", "PluginNotificationHandler"));
            plugin.Dispose();
        }

        [Fact]
        public void DisposeAll_ClearsUniversalPluginState()
        {
            using var folder = new StubPluginFolder();
            var plugins = Load(folder.Path);
            Universal.Plugin = plugins[0];
            Universal.CallPlugin = plugins[0] as ICall;
            Universal.PluginList = plugins;

            DisposeAll();

            Assert.Null(Universal.Plugin);
            Assert.Null(Universal.CallPlugin);
            Assert.Null(Universal.PluginList);
            StubApp.Ensure();
        }
    }
}
