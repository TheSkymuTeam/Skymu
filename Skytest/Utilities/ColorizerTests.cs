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

using System.Linq;
using Skymu.Theming;
using Xunit;

namespace Skytest.Utilities
{
    public class ColorizerTests
    {
        [Fact]
        public void Scan_FindsBundledColorways()
        {
            Sta.Run(() =>
            {
                Assert.True(Colorizer.Scan());
                Assert.NotEmpty(Colorizer.Colorways);
                Assert.Contains(Colorizer.Colorways, entry => entry.Key == "Default");
            });
        }

        [Fact]
        public void Scan_UsesCaseInsensitiveNames()
        {
            Sta.Run(() =>
            {
                Colorizer.Scan();
                Assert.Contains(Colorizer.Colorways, entry => entry.Key.Equals("default", System.StringComparison.OrdinalIgnoreCase));
            });
        }

        [Fact]
        public void Colorways_ReturnsCopy()
        {
            Sta.Run(() =>
            {
                Colorizer.Scan();
                var first = Colorizer.Colorways;
                first.Clear();
                Assert.NotEmpty(Colorizer.Colorways);
            });
        }

        [Fact]
        public void Load_KnownColorway_DoesNotThrow()
        {
            Sta.Run(() =>
            {
                Colorizer.Scan();
                var ex = Record.Exception(() => Colorizer.Load("Default"));
                Assert.Null(ex);
            });
        }
    }
}
