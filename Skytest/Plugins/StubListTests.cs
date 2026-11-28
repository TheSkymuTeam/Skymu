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
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using Yggdrasil.Bottles;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Skytest.Plugins
{
    public class StubListTests
    {
        [Fact]
        public async Task FindNewContact_NumericQuery_ReturnsGroupAndUser()
        {
            var results = await StubApp.NewPlugin().FindNewContact("3");
            Assert.Equal(2, results.Length);
            var group = Assert.IsType<Group>(results[0]);
            Assert.Equal(3, group.Members.Length);
            var user = Assert.IsType<User>(results[1]);
            Assert.Equal("3", user.Identifier);
        }

        [Fact]
        public async Task FindNewContact_NonNumericQuery_ReturnsSingleUser()
        {
            var results = await StubApp.NewPlugin().FindNewContact("chick");
            Assert.Equal("chick", Assert.IsType<User>(Assert.Single(results)).Identifier);
        }

        [Fact]
        public async Task AddContact_User_RaisesContactsBottle()
        {
            var plugin = StubApp.NewPlugin();
            var bottles = new List<ListBottle>();
            plugin.ListTube += (sender, bottle) => bottles.Add(bottle);

            Assert.True(await plugin.AddContact(Make.User("new-contact"), "hello"));
            var bottle = Assert.IsType<ListItemUpdatedBottle>(Assert.Single(bottles));
            Assert.Equal(ListType.Contacts, bottle.List);
            Assert.IsType<DirectMessage>(bottle.Item);
        }

        [Fact]
        public async Task AddContact_Group_RaisesConversationsBottle()
        {
            var plugin = StubApp.NewPlugin();
            var bottles = new List<ListBottle>();
            plugin.ListTube += (sender, bottle) => bottles.Add(bottle);

            Assert.True(await plugin.AddContact(Make.Group(), "hello"));
            var bottle = Assert.IsType<ListItemUpdatedBottle>(Assert.Single(bottles));
            Assert.Equal(ListType.Conversations, bottle.List);
            Assert.IsType<Group>(bottle.Item);
        }

        [Fact]
        public async Task AddContact_UnknownMetadata_ReturnsFalse()
        {
            var plugin = StubApp.NewPlugin();
            var bottles = new List<ListBottle>();
            plugin.ListTube += (sender, bottle) => bottles.Add(bottle);
            Assert.False(await plugin.AddContact(new UnknownMetadata(), "hello"));
            Assert.Empty(bottles);
        }

        private sealed class UnknownMetadata : Metadata
        {
            internal UnknownMetadata() : base("unknown", "unknown") { }
        }
    }
}
