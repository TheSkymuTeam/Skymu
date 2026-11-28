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
using Skymu;
using Skymu.Crossplatform;
using Xunit;

namespace Skytest.Utilities
{
    public class PlatformInformationTests
    {
        [Fact]
        public void UniversalPlatform_IsPopulated()
        {
            Assert.NotNull(Universal.Platform);
            Assert.NotEqual(OS.Unknown, Universal.Platform.OS);
            Assert.False(string.IsNullOrWhiteSpace(Universal.Platform.OSDisplayName));
        }

        [Fact]
        public void UniversalPlatform_MatchesCurrentOs()
        {
            var expected = OperatingSystem.IsWindows()
                ? OS.Windows
                : OperatingSystem.IsLinux()
                    ? OS.Linux
                    : OperatingSystem.IsMacOS()
                        ? OS.MacOS
                        : OS.Unknown;
            Assert.Equal(expected, Universal.Platform.OS);
        }

        [Fact]
        public void UniversalPlatform_ReportsDotNetVersion()
        {
            Assert.True(Universal.Platform.NetVersion > 0);
        }

        [Fact]
        public void UniversalPlatformStr_MatchesDisplayName()
        {
            Assert.Equal(Universal.Platform.OSDisplayName, Universal.PlatformStr);
        }

        [Fact]
        public void Platform_Constructor_PreservesValues()
        {
            var platform = new Platform(OS.Windows, "Test", 10.0, DisplayServer.X11, 8, true);
            Assert.Equal(OS.Windows, platform.OS);
            Assert.Equal("Test", platform.OSDisplayName);
            Assert.Equal(10.0, platform.NTVersion);
            Assert.Equal(DisplayServer.X11, platform.DisplayServer);
            Assert.Equal(8, platform.NetVersion);
            Assert.True(platform.DwmIsCompositionEnabled);
        }
    }
}
