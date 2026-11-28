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

using Skymu.Versioning;
using Xunit;

namespace Skytest.Utilities
{
    public class VersioningTests
    {
        [Fact]
        public void ReleaseTag_ParsesNumbers()
        {
            var info = new BuildInfo("v1.2.3", "Alpha", "Beta");
            Assert.Equal(1, info.Major);
            Assert.Equal(2, info.Minor);
            Assert.Equal(3, info.Patch);
            Assert.False(info.IsBeta);
            Assert.Equal("Alpha Beta", info.GetCodeName());
            Assert.Equal("v1.2.3", info.GetVersionString());
        }

        [Fact]
        public void BetaTag_ParsesNumber()
        {
            var info = new BuildInfo("b1.2.3:4", "Alpha", "Beta");
            Assert.True(info.IsBeta);
            Assert.Equal(4, info.BetaNumber);
            Assert.Equal("b1.2.3:4", info.GetVersionString());
        }

        [Fact]
        public void ShortTag_DefaultsMissingParts()
        {
            var info = new BuildInfo("2", "Alpha", "Beta");
            Assert.Equal(2, info.Major);
            Assert.Equal(0, info.Minor);
            Assert.Equal(0, info.Patch);
        }

        [Fact]
        public void GetVersionString_CanOmitDecoration()
        {
            var info = new BuildInfo("v1.2.3", "Alpha", "Beta");
            Assert.Equal("1.2.3", info.GetVersionString(false));
        }

        [Fact]
        public void IsNewerThan_ComparesComponents()
        {
            var latest = new BuildInfo("v2.0.0", "A", "B");
            var older = new BuildInfo("v1.9.9", "A", "B");
            Assert.True(latest.IsNewerThan(older));
            Assert.False(older.IsNewerThan(latest));
            Assert.True(latest.IsNewerThan(null));
        }

        [Fact]
        public void IsNewerThan_ReleaseBeatsBetaOfSameVersion()
        {
            var release = new BuildInfo("v1.0.0", "A", "B");
            var beta = new BuildInfo("b1.0.0:1", "A", "B");
            Assert.True(release.IsNewerThan(beta));
            Assert.False(beta.IsNewerThan(release));
        }

        [Fact]
        public void IsNewerThan_BetaNumberIsConsidered()
        {
            var newer = new BuildInfo("b1.0.0:2", "A", "B");
            var older = new BuildInfo("b1.0.0:1", "A", "B");
            Assert.True(newer.IsNewerThan(older));
        }

        [Theory]
        [InlineData("v1.2.3", true)]
        [InlineData("b1.2.3:4", true)]
        [InlineData("1.2", true)]
        [InlineData("v1.2.3:4", false)]
        [InlineData("b1.2.3:4:5", false)]
        [InlineData("garbage", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void Validate_AcceptsOnlyBuildTags(string tag, bool expected)
        {
            Assert.Equal(expected, VersionTools.Validate(tag));
        }
    }
}
