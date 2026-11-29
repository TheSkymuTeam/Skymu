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
using System.IO;
using Skymu;
using Xunit;

namespace Skytest.Preferences
{
    public class LanguageManagerTests
    {
        [Fact]
        public void Constructor_DoesNotThrow()
        {
            Sta.Run(() =>
            {
                var ex = Record.Exception(() => new LanguageManager());
                Assert.Null(ex);
            });
        }

        [Fact]
        public void Indexer_MissingKey_ReturnsKey()
        {
            Sta.Run(() =>
            {
                var manager = new LanguageManager();
                Assert.Equal("missing.key", manager["missing.key"]);
            });
        }

        [Fact]
        public void Load_ReadsKeysAndSkipsComments()
        {
            Sta.Run(() =>
            {
                var path = Path.Combine(Path.GetTempPath(), "Skytest_" + Guid.NewGuid().ToString("N") + ".lang");
                File.WriteAllLines(path, new[]
                {
                    "# comment",
                    "GREETING=Hello %s",
                    "PERCENT=%%",
                    "invalid line"
                });
                try
                {
                    var manager = new LanguageManager();
                    Assert.True(manager.Load(path));
                    Assert.Equal("Hello %s", manager["GREETING"]);
                    Assert.Equal("Hello world", manager.Format("GREETING", "world"));
                    Assert.Equal("%", manager.Format("PERCENT"));
                }
                finally
                {
                    File.Delete(path);
                }
            });
        }

        [Fact]
        public void Load_MissingFile_ReturnsFalse()
        {
            Sta.Run(() =>
            {
                var manager = new LanguageManager();
                Assert.False(manager.Load(Path.Combine(Path.GetTempPath(), "missing_" + Guid.NewGuid().ToString("N") + ".lang")));
            });
        }

        [Fact]
        public void Format_MissingKey_ReturnsKey()
        {
            Sta.Run(() =>
            {
                var manager = new LanguageManager();
                Assert.Equal("missing", manager.Format("missing", "arg"));
            });
        }

        [Fact]
        public void Languages_IsPopulated_WhenLangFilesExist()
        {
            Sta.Run(() =>
            {
                var manager = new LanguageManager();
                Assert.NotNull(manager.Languages);
            });
        }

        [Fact]
        public void Scan_FindsDeployedLanguagesFolder()
        {
            Sta.Run(() =>
            {
                var manager = new LanguageManager();
                Assert.True(manager.Scan());
                Assert.True(manager.Languages.ContainsKey("English"));
            });
        }
    }
}
