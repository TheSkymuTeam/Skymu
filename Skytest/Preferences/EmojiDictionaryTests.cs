/*==========================================================*/
// Copyright © The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
/*==========================================================*/
// Modification or redistribution of this code is governed
// by the terms set out in the GNU General Public License 3.0.
/*==========================================================*/
// License: https://www.skymu.app/licenses/gpl-3.0
// SPDX-License-Identifier: GPL-3.0-or-later
/*==========================================================*/

using System.Linq;
using Skymu.Emoji;
using Xunit;

namespace Skytest.Preferences
{
    public class EmojiDictionaryTests
    {
        [Fact]
        public void Map_ContainsCommonEmoji()
        {
            Assert.Equal("smile", EmojiDictionary.Map["1F600"]);
            Assert.Equal("happy", EmojiDictionary.Map["1F604"]);
            Assert.Equal("wink", EmojiDictionary.Map["1F609"]);
        }

        [Fact]
        public void Map_IsNotEmpty()
        {
            Assert.NotEmpty(EmojiDictionary.Map);
        }

        [Fact]
        public void Map_HasSharedNamesAcrossCodePoints()
        {
            Assert.True(EmojiDictionary.Map.Count > EmojiDictionary.Map.Values.Distinct().Count());
        }
    }
}
