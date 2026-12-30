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
        private readonly bool originalCheckUpdates = Skymu.Managers.SettingsManager.CheckUpdates;
        private readonly bool originalInboxNoticeShown = Skymu.Managers.SettingsManager.InboxNoticeShown;
        private readonly int originalEmojiFps = Skymu.Managers.SettingsManager.EmojiFps;
        private readonly string originalLanguage = Skymu.Managers.SettingsManager.Language;
        private readonly string originalTheme = Skymu.Managers.SettingsManager.Theme;

        public void Dispose()
        {
            Skymu.Managers.SettingsManager.CheckUpdates = originalCheckUpdates;
            Skymu.Managers.SettingsManager.InboxNoticeShown = originalInboxNoticeShown;
            Skymu.Managers.SettingsManager.EmojiFps = originalEmojiFps;
            Skymu.Managers.SettingsManager.Language = originalLanguage;
            Skymu.Managers.SettingsManager.Theme = originalTheme;
        }

        [Fact]
        public void Boolean_RoundTrips()
        {
            Skymu.Managers.SettingsManager.CheckUpdates = false;
            Assert.False(Skymu.Managers.SettingsManager.CheckUpdates);
            Skymu.Managers.SettingsManager.CheckUpdates = true;
            Assert.True(Skymu.Managers.SettingsManager.CheckUpdates);
        }

        [Fact]
        public void Integer_RoundTrips()
        {
            Skymu.Managers.SettingsManager.EmojiFps = 12;
            Assert.Equal(12, Skymu.Managers.SettingsManager.EmojiFps);
        }

        [Fact]
        public void String_RoundTrips()
        {
            Skymu.Managers.SettingsManager.Language = "TestLanguage";
            Assert.Equal("TestLanguage", Skymu.Managers.SettingsManager.Language);
        }

        [Fact]
        public void Default_Indexer_ReadsAndWritesSettings()
        {
            Skymu.Managers.SettingsManager.Default["InboxNoticeShown"] = true;
            Assert.Equal(true, Skymu.Managers.SettingsManager.Default["InboxNoticeShown"]);
            Assert.True(Skymu.Managers.SettingsManager.InboxNoticeShown);
        }

        [Fact]
        public void Default_Indexer_UnknownKey_ReturnsNull()
        {
            Assert.Null(Skymu.Managers.SettingsManager.Default["DefinitelyNotASetting"]);
        }

        [Fact]
        public void Default_Setter_ConvertsStringToBoolean()
        {
            Skymu.Managers.SettingsManager.Default["CheckUpdates"] = "False";
            Assert.False(Skymu.Managers.SettingsManager.CheckUpdates);
        }

        [Fact]
        public void Save_DoesNotThrow()
        {
            var ex = Record.Exception(() => Skymu.Managers.SettingsManager.Save());
            Assert.Null(ex);
        }

        [Fact]
        public void Theme_RoundTrips()
        {
            Skymu.Managers.SettingsManager.Theme = "Purple";
            Assert.Equal("Purple", Skymu.Managers.SettingsManager.Theme);
        }
    }
}
