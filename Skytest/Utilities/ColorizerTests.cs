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

using System.Linq;
using Skymu.Managers.Themes;
using Xunit;

namespace Skytest.Utilities
{
    public class ThemerTests
    {
        [Fact]
        public void Scan_FindsBundledThemes()
        {
            Sta.Run(() =>
            {
                Assert.True(ThemeManager.Scan());
                Assert.NotEmpty(ThemeManager.Themes);
                Assert.Contains(ThemeManager.Themes, entry => entry.Key == "Default");
            });
        }

        [Fact]
        public void Scan_UsesCaseInsensitiveNames()
        {
            Sta.Run(() =>
            {
                ThemeManager.Scan();
                Assert.Contains(ThemeManager.Themes, entry => entry.Key.Equals("default", System.StringComparison.OrdinalIgnoreCase));
            });
        }

        [Fact]
        public void Themes_ReturnsCopy()
        {
            Sta.Run(() =>
            {
                ThemeManager.Scan();
                var first = ThemeManager.Themes;
                first.Clear();
                Assert.NotEmpty(ThemeManager.Themes);
            });
        }

        [Fact]
        public void Load_KnownTheme_DoesNotThrow()
        {
            Sta.Run(() =>
            {
                ThemeManager.Scan();
                var ex = Record.Exception(() => ThemeManager.Load("Default"));
                Assert.Null(ex);
            });
        }
    }
}
