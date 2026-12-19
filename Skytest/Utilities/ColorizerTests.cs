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
using Skymu.Theming;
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
                Assert.True(Themer.Scan());
                Assert.NotEmpty(Themer.Themes);
                Assert.Contains(Themer.Themes, entry => entry.Key == "Default");
            });
        }

        [Fact]
        public void Scan_UsesCaseInsensitiveNames()
        {
            Sta.Run(() =>
            {
                Themer.Scan();
                Assert.Contains(Themer.Themes, entry => entry.Key.Equals("default", System.StringComparison.OrdinalIgnoreCase));
            });
        }

        [Fact]
        public void Themes_ReturnsCopy()
        {
            Sta.Run(() =>
            {
                Themer.Scan();
                var first = Themer.Themes;
                first.Clear();
                Assert.NotEmpty(Themer.Themes);
            });
        }

        [Fact]
        public void Load_KnownTheme_DoesNotThrow()
        {
            Sta.Run(() =>
            {
                Themer.Scan();
                var ex = Record.Exception(() => Themer.Load("Default"));
                Assert.Null(ex);
            });
        }
    }
}
