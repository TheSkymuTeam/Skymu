/*==========================================================*/
// Copyright © The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
/*==========================================================*/
// Modification or redistribution of this code is governed
// by the terms set out in the GNU GPL 2.0 or later.
/*==========================================================*/
// License: https://www.skymu.app/licenses/gpl-2.0
// SPDX-License-Identifier: GPL-2.0-or-later
/*==========================================================*/

using Avalonia;
using Skymu.Managers.Language;
using Skytest;
using System.Reflection;
using System.Runtime.CompilerServices;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

internal static class SkytestModule
{
    [ModuleInitializer]
    internal static void Init()
    {
        if (Application.Current == null)
        {
            var app = new Application();
            app.Resources["Lang"] = new LanguageManager();
            Register(app);
        }
        StubApp.Ensure();
    }

    private static void Register(Application app)
    {
        var type = typeof(AvaloniaLocator);
        var locator = type.GetProperty("CurrentMutable", BindingFlags.Public | BindingFlags.Static).GetValue(null);
        var bind = type.GetMethod("BindToSelf", BindingFlags.Public | BindingFlags.Instance).MakeGenericMethod(typeof(Application));
        bind.Invoke(locator, new object[] { app });
    }
}
