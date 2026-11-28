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
using Skymu;
using Xunit;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Skytest.App
{
    public class ApplicationStateTests
    {
        [Fact]
        public void StubPlugin_IsInstalledGlobally()
        {
            StubApp.Ensure();
            Assert.Same(StubApp.Plugin, Universal.Plugin);
            Assert.Same(StubApp.Plugin, Universal.CallPlugin);
            Assert.Contains(StubApp.Plugin, Universal.PluginList);
        }

        [Fact]
        public void StubUser_IsAuthenticated()
        {
            StubApp.Ensure();
            var user = Assert.IsType<User>(Universal.CurrentUser);
            Assert.Equal("sgoodman", user.Identifier);
            Assert.Equal(PresenceStatus.Online, user.ConnectionStatus);
        }

        [Fact]
        public void LanguageManager_IsAvailable()
        {
            Assert.NotNull(Universal.Lang);
            Assert.Equal("missing.key", Universal.Lang["missing.key"]);
        }

        [Fact]
        public void Constants_ArePopulated()
        {
            Assert.False(string.IsNullOrWhiteSpace(Universal.NAME));
            Assert.StartsWith("https://", Universal.GITHUB_BASE_URL);
        }

        [Fact]
        public void SignedIn_DefaultsToFalse()
        {
            Assert.False(Universal.SignedIn);
        }
    }
}
