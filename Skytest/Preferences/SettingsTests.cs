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

using System;
using Skymu.Managers.Settings;
using Xunit;

namespace Skytest.Preferences
{
    public class SettingsTests : IDisposable
    {
        private readonly bool originalCheckUpdates = SettingsManager.CheckUpdates;
        private readonly bool originalInboxNoticeShown = SettingsManager.InboxNoticeShown;
        private readonly int originalEmojiFps = SettingsManager.EmojiFps;
        private readonly string originalLanguage = SettingsManager.Language;
        private readonly string originalTheme = SettingsManager.Theme;

        public void Dispose()
        {
            SettingsManager.CheckUpdates = originalCheckUpdates;
            SettingsManager.InboxNoticeShown = originalInboxNoticeShown;
            SettingsManager.EmojiFps = originalEmojiFps;
            SettingsManager.Language = originalLanguage;
            SettingsManager.Theme = originalTheme;
        }

        [Fact]
        public void Boolean_RoundTrips()
        {
            SettingsManager.CheckUpdates = false;
            Assert.False(SettingsManager.CheckUpdates);
            SettingsManager.CheckUpdates = true;
            Assert.True(SettingsManager.CheckUpdates);
        }

        [Fact]
        public void Integer_RoundTrips()
        {
            SettingsManager.EmojiFps = 12;
            Assert.Equal(12, SettingsManager.EmojiFps);
        }

        [Fact]
        public void String_RoundTrips()
        {
            SettingsManager.Language = "TestLanguage";
            Assert.Equal("TestLanguage", SettingsManager.Language);
        }

        [Fact]
        public void Default_Indexer_ReadsAndWritesSettings()
        {
            SettingsManager.Proxy["InboxNoticeShown"] = true;
            Assert.Equal(true, SettingsManager.Proxy["InboxNoticeShown"]);
            Assert.True(SettingsManager.InboxNoticeShown);
        }

        [Fact]
        public void Default_Indexer_UnknownKey_ReturnsNull()
        {
            Assert.Null(SettingsManager.Proxy["DefinitelyNotASetting"]);
        }

        [Fact]
        public void Default_Setter_ConvertsStringToBoolean()
        {
            SettingsManager.Proxy["CheckUpdates"] = "False";
            Assert.False(SettingsManager.CheckUpdates);
        }

        [Fact]
        public void Save_DoesNotThrow()
        {
            var ex = Record.Exception(() => SettingsManager.Save());
            Assert.Null(ex);
        }

        [Fact]
        public void Theme_RoundTrips()
        {
            SettingsManager.Theme = "Purple";
            Assert.Equal("Purple", SettingsManager.Theme);
        }
    }
}
