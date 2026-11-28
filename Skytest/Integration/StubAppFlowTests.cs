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
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Skymu;
using Skymu.Formatting;
using Skymu.ViewModels;
using Xunit;
using Yggdrasil.Bottles;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Skytest.Integration
{
    public class StubAppFlowTests : IDisposable
    {
        private readonly TempDatabase database = new TempDatabase();

        public void Dispose() => database.Dispose();

        [Fact]
        public async Task StubConversations_RoundTripThroughDatabase()
        {
            var conversations = await StubApp.Plugin.FetchConversations();
            Assert.True(database.Db.Conversations.Write(conversations));
            var stored = database.Db.Conversations.Read();
            Assert.Equal(conversations.Count, stored.Length);
        }

        [Fact]
        public async Task StubContacts_RoundTripThroughDatabase()
        {
            var contacts = await StubApp.Plugin.FetchContacts();
            Assert.True(database.Db.Contacts.Write(contacts));
            var stored = database.Db.Contacts.Read(contacts[0].Identifier);
            Assert.Equal(contacts[0].Identifier, stored.Identifier);
        }

        [Fact]
        public void StubMessageBottle_IsPersistedAndDisplayed()
        {
            StubApp.Ensure();
            var vm = new MainViewModel();
            var field = typeof(MainViewModel).GetField("_database", BindingFlags.Instance | BindingFlags.NonPublic);
            field.SetValue(vm, database.Db);

            var conversation = Make.DM("flow-conversation", "mario");
            database.Db.Conversations.Write(new[] { conversation });
            vm.ConversationList.Add(conversation);
            vm.SelectConversation(conversation);
            var message = Make.TextMessage("flow-message", "sgoodman", "hello from stub");
            vm.HandleIncoming(new MessageRecievedBottle(conversation.Identifier, message, false));

            Assert.Contains(vm.ActiveConversation, item => item.Identifier == message.Identifier);
            Assert.Contains(
                database.Db.Messages.Read(conversation),
                item => item is Yggdrasil.Models.Message stored && stored.Text == message.Text
            );
        }

        [Fact]
        public void StubClickableConfiguration_IsUsedByFormatter()
        {
            Sta.Run(() =>
            {
                StubApp.Ensure();
                var block = Formatter.Parse("<@!mario> hello");
                Assert.NotNull(block);
                Assert.NotEmpty(block.Inlines);
            });
        }

        [Fact]
        public async Task StubUser_CanBePersistedAsAccount()
        {
            var user = await StubApp.Plugin.GetUserInfo();
            Assert.True(database.Db.Accounts.Write(user));
        }

        [Fact]
        public void StubPlugin_IsAvailableToAllGlobalEntryPoints()
        {
            Assert.Same(StubApp.Plugin, Universal.Plugin);
            Assert.Same(StubApp.Plugin, Universal.CallPlugin);
            Assert.IsAssignableFrom<global::Yggdrasil.IListManagement>(Universal.Plugin);
            Assert.IsAssignableFrom<global::Yggdrasil.IExtras>(Universal.Plugin);
        }
    }
}
