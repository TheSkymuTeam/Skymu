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
        public void ReleaseTag_NormalParsing() 
        {
            var info = new BuildInfo("11.22.33", "Alpha", "Beta");
            Assert.Equal(11, info.Major);
            Assert.Equal(22, info.Update);
            Assert.Equal(33, info.Revision);
            Assert.False(info.IsBeta);
            Assert.Equal("Alpha Beta", info.GetCodeName());
            Assert.Equal("11.22.33", info.GetVersionString());
        }
        
        [Fact]
        public void ReleaseTag_PatchedParsing() 
        {
            var info = new BuildInfo("11.22.33-44", "Alpha", "Beta");
            Assert.Equal(11, info.Major);
            Assert.Equal(22, info.Update);
            Assert.Equal(33, info.Revision);
            Assert.Equal(44, info.Patch);
            Assert.False(info.IsBeta);
            Assert.Equal("Alpha Beta", info.GetCodeName());
            Assert.Equal("11.22.33-44", info.GetVersionString());
        }

        [Fact]
        public void BetaTag_NormalParsing() 
        {
            var info = new BuildInfo("1.2.3b4", "Alpha", "Beta");
            Assert.True(info.IsBeta);
            Assert.Equal(4, info.BetaNumber);
            Assert.Equal("1.2.3b4", info.GetVersionString());
        }
        
        [Fact]
        public void BetaTag_FirstParsing() // By first parsing, we mean like 1.2.3b0.
        {
            var info = new BuildInfo("1.2.3b", "Alpha", "Beta");
            Assert.True(info.IsBeta);
            Assert.False(info.IsReleaseCandidate);
            Assert.Equal(0, info.BetaNumber);
            Assert.Equal("1.2.3b", info.GetVersionString());
        }
        
        [Fact]
        public void RCTag_NormalParsing() 
        {
            var info = new BuildInfo("1.2.3rc4", "Alpha", "Beta");
            Assert.True(info.IsReleaseCandidate);
            Assert.False(info.IsBeta);
            Assert.Equal(4, info.BetaNumber);
            Assert.Equal("1.2.3rc4", info.GetVersionString());
        }
        
        [Fact]
        public void RCTag_FirstParsing() // By first parsing, we mean like 1.2.3b0.
        {
            var info = new BuildInfo("1.2.3rc", "Alpha", "Beta");
            Assert.True(info.IsReleaseCandidate);
            Assert.False(info.IsBeta);
            Assert.Equal(0, info.BetaNumber);
            Assert.Equal("1.2.3rc", info.GetVersionString());
        }

        [Fact]
        public void LegacyReleaseTag_ParsesNumbers()
        {
            var info = new BuildInfo("v1.2.3", "Alpha", "Beta");
            Assert.Equal(1, info.Major);
            Assert.Equal(2, info.Update);
            Assert.Equal(3, info.Revision);
            Assert.False(info.IsBeta);
            Assert.Equal("Alpha Beta", info.GetCodeName());
            Assert.Equal("v1.2.3", info.GetLegacyVersionString());
        }

        [Fact]
        public void LegacyBetaTag_ParsesNumber()
        {
            var info = new BuildInfo("b1.2.3:4", "Alpha", "Beta");
            Assert.True(info.IsBeta);
            Assert.Equal(4, info.BetaNumber);
            Assert.Equal("b1.2.3:4", info.GetLegacyVersionString());
        }

        [Fact]
        public void LegacyShortTag_DefaultsMissingParts() // Short tags are still supported, but goes into the legacy parser instead.
        {
            var info = new BuildInfo("2", "Alpha", "Beta");
            Assert.Equal(2, info.Major);
            Assert.Equal(0, info.Update);
            Assert.Equal(0, info.Revision);
        }

        [Fact]
        public void GetLegacyVersionString_CanOmitDecoration()
        {
            var info = new BuildInfo("v1.2.3", "Alpha", "Beta");
            Assert.Equal("1.2.3", info.GetLegacyVersionString(false));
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
        [InlineData("1.2.3", true)] // NORMAL RELEASE
        [InlineData("1.2.3-1", true)] // PATCHED RELEASE
        [InlineData("1.2.3b1", true)] // BETA
        [InlineData("1.2.3rc1", true)] // RELEASE CANDIDATE
        [InlineData("1.2.3b", true)] // FIRST BETA
        [InlineData("1.2.3rc", true)] // FIRST RELEASE CANDIDATE
        [InlineData("192.168.1-69", true)] // My PC's local IP ! - SK
        [InlineData("1.2.3.4", false)] // INVALID START
        [InlineData("1.2.3-test", false)]
        [InlineData("a.b.c", false)]
        [InlineData("1-2-3-4", false)]
        [InlineData("1.2.3bc4", false)]
        [InlineData("1.2.3r4", false)]
        [InlineData("v1.2.3", true)] // LEGACY START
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
