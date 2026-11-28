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

using System.Collections.Generic;
using Xunit;
using Yggdrasil.Bottles;
using Yggdrasil.Enumerations;

namespace Skytest.Plugins
{
    public class StubExtrasTests
    {
        [Fact]
        public void ExtraConfigurations_ContainsHelloWorld()
        {
            var configs = StubApp.Plugin.ExtraConfigurations;
            var config = Assert.Single(configs);
            Assert.Equal("Hello world", config.title);
            Assert.Equal("Show Hello World!", config.description);
            Assert.NotNull(config.onRun);
        }

        [Fact]
        public void ExtraConfiguration_OnRun_RaisesWarningDialog()
        {
            var plugin = StubApp.NewPlugin();
            var dialogs = new List<DialogBottle>();
            plugin.DialogTube += (sender, bottle) => dialogs.Add(bottle);

            plugin.ExtraConfigurations[0].onRun();

            var dialog = Assert.Single(dialogs);
            Assert.Equal(DialogType.Warning, dialog.Type);
            Assert.Equal("Hello world!", dialog.Message);
        }
    }
}
