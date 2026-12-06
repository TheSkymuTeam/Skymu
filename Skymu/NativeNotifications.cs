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

using DesktopNotifications;
using Skymu.Crossplatform;
using System;

namespace Skymu
{
    public static class NativeNotifications
    {
        public static INotificationManager Manager { get; private set; }

        public static bool Supported
        {
            get
            {
                Platform platform = Universal.Platform;
                if (platform == null)
                    return false;
                if (platform.OS == OS.MacOS || platform.OS == OS.Linux)
                    return true;
                return platform.OS == OS.Windows && platform.NTVersion >= 10.0;
            }
        }

        public static void Register()
        {
            if (!Supported || Manager != null)
                return;

            try
            {
                if (Universal.Platform.OS == OS.Windows)
                    Manager = new DesktopNotifications.Windows.WindowsNotificationManager(DesktopNotifications.Windows.WindowsApplicationContext.FromCurrentProcess());
                else if (Universal.Platform.OS == OS.MacOS || Universal.Platform.OS == OS.Linux)
                    Manager = new DesktopNotifications.FreeDesktop.FreeDesktopNotificationManager(DesktopNotifications.FreeDesktop.FreeDesktopApplicationContext.FromCurrentProcess());

                if (Manager != null)
                    _ = Manager.Initialize();
            }
            catch
            {
                Manager = null;
            }
        }
    }
}
