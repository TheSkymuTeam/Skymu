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
using Skymu.Preferences;
using Xunit;

namespace Skytest.Preferences
{
    public class SettingsTests : IDisposable
    {
        private readonly bool originalCheckUpdates = Settings.CheckUpdates;
        private readonly bool originalInboxNoticeShown = Settings.InboxNoticeShown;
        private readonly int originalEmojiFps = Settings.EmojiFps;
        private readonly string originalLanguage = Settings.Language;
        private readonly string originalColorway = Settings.Colorway;

        public void Dispose()
        {
            Settings.CheckUpdates = originalCheckUpdates;
            Settings.InboxNoticeShown = originalInboxNoticeShown;
            Settings.EmojiFps = originalEmojiFps;
            Settings.Language = originalLanguage;
            Settings.Colorway = originalColorway;
        }

        [Fact]
        public void Boolean_RoundTrips()
        {
            Settings.CheckUpdates = false;
            Assert.False(Settings.CheckUpdates);
            Settings.CheckUpdates = true;
            Assert.True(Settings.CheckUpdates);
        }

        [Fact]
        public void Integer_RoundTrips()
        {
            Settings.EmojiFps = 12;
            Assert.Equal(12, Settings.EmojiFps);
        }

        [Fact]
        public void String_RoundTrips()
        {
            Settings.Language = "TestLanguage";
            Assert.Equal("TestLanguage", Settings.Language);
        }

        [Fact]
        public void Default_Indexer_ReadsAndWritesSettings()
        {
            Settings.Default["InboxNoticeShown"] = true;
            Assert.Equal(true, Settings.Default["InboxNoticeShown"]);
            Assert.True(Settings.InboxNoticeShown);
        }

        [Fact]
        public void Default_Indexer_UnknownKey_ReturnsNull()
        {
            Assert.Null(Settings.Default["DefinitelyNotASetting"]);
        }

        [Fact]
        public void Default_Setter_ConvertsStringToBoolean()
        {
            Settings.Default["CheckUpdates"] = "False";
            Assert.False(Settings.CheckUpdates);
        }

        [Fact]
        public void Save_DoesNotThrow()
        {
            var ex = Record.Exception(() => Settings.Save());
            Assert.Null(ex);
        }

        [Fact]
        public void Colorway_RoundTrips()
        {
            Settings.Colorway = "Purple";
            Assert.Equal("Purple", Settings.Colorway);
        }
    }
}
