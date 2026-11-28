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
using System.Threading.Tasks;
using Xunit;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Skytest.Plugins
{
    public class StubCoreTests
    {
        [Fact]
        public void Identity_DescribesStubPlugin()
        {
            var plugin = StubApp.Plugin;
            Assert.Equal("Stub plugin", plugin.Name);
            Assert.Equal("stub", plugin.InternalName);
            Assert.True(plugin.SupportsServers);
        }

        [Fact]
        public void AuthenticationTypes_ContainsToken()
        {
            var types = StubApp.Plugin.AuthenticationTypes;
            var token = Assert.Single(types);
            Assert.Equal(AuthenticationMethod.Token, token.AuthType);
            Assert.Equal("Fancy a stub username?", token.CustomTextUsername);
        }

        [Fact]
        public async Task Authenticate_WithUsername_Succeeds()
        {
            var plugin = StubApp.NewPlugin();
            var result = await plugin.Authenticate(AuthenticationMethod.Token, "tester", "ignored");
            Assert.Equal(LoginResult.Success, result);
            var user = await plugin.GetUserInfo();
            Assert.Equal("tester", user.Identifier);
            Assert.Equal(PresenceStatus.Online, user.ConnectionStatus);
        }

        [Fact]
        public async Task Authenticate_WithCredential_Succeeds()
        {
            var plugin = StubApp.NewPlugin();
            var result = await plugin.Authenticate(StubApp.Credential);
            Assert.Equal(LoginResult.Success, result);
            var user = await plugin.GetUserInfo();
            Assert.Equal(StubApp.Credential.User.Identifier, user.Identifier);
        }

        [Fact]
        public async Task AuthenticateTwoFA_Succeeds()
        {
            var plugin = StubApp.NewPlugin();
            Assert.Equal(LoginResult.Success, await plugin.AuthenticateTwoFA("123456"));
        }

        [Fact]
        public async Task StoreCredential_ReturnsStubCredential()
        {
            var plugin = StubApp.NewPlugin();
            await plugin.Authenticate(StubApp.Credential);
            var credential = await plugin.StoreCredential();
            Assert.Equal("stub", credential.Plugin);
            Assert.Equal("stub", credential.PasswordOrToken);
            Assert.Equal(AuthenticationMethod.Token, credential.AuthenticationType);
            Assert.True(credential.AutoLogin);
        }

        [Fact]
        public async Task GetQRCode_ReturnsEmptyString()
        {
            Assert.Equal(string.Empty, await StubApp.NewPlugin().GetQRCode());
        }

        [Fact]
        public void TypingSettings_AreFixedValues()
        {
            Assert.Equal(5000, StubApp.Plugin.TypingTimeout);
            Assert.Equal(9000, StubApp.Plugin.TypingRepeat);
        }

        [Fact]
        public void ClickableConfigurations_CoverMentionAndChannelPatterns()
        {
            var configs = StubApp.Plugin.ClickableConfigurations;
            Assert.Contains(configs, c => c.Type == ClickableItemType.User && c.DelimiterLeft == "<@!");
            Assert.Contains(configs, c => c.Type == ClickableItemType.ServerRole);
            Assert.Contains(configs, c => c.Type == ClickableItemType.ServerChannel && c.DelimiterLeft == "<#");
            Assert.All(configs, c => Assert.Equal(">", c.DelimiterRight));
        }

        [Fact]
        public async Task SetMood_ReturnsTrue()
        {
            Assert.True(await StubApp.NewPlugin().SetMood("busy"));
        }

        [Fact]
        public async Task SetConnectionStatus_UpdatesCurrentUser()
        {
            var plugin = StubApp.NewPlugin();
            await plugin.Authenticate(StubApp.Credential);
            Assert.True(await plugin.SetConnectionStatus(PresenceStatus.DoNotDisturb));
            var field = plugin.GetType().GetField(
                "Me",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
            );
            var me = Assert.IsType<User>(field.GetValue(plugin));
            Assert.Equal(PresenceStatus.DoNotDisturb, me.ConnectionStatus);
        }

        [Fact]
        public async Task SetTyping_ReturnsFalse()
        {
            Assert.False(await StubApp.NewPlugin().SetTyping("alice", true));
        }

        [Fact]
        public void Dispose_DoesNotThrow()
        {
            var plugin = StubApp.NewPlugin();
            var ex = Record.Exception(() => plugin.Dispose());
            Assert.Null(ex);
        }

        [Fact]
        public async Task FetchMessages_ReturnsHardcodedMessages()
        {
            var plugin = StubApp.NewPlugin();
            var messages = await plugin.FetchMessages(Make.DM(), Fetch.Newest, 16, null);
            Assert.NotEmpty(messages);
            Assert.All(messages, item => Assert.IsAssignableFrom<ConversationItem>(item));
            Assert.Contains(messages, item => item.Identifier == "20202");
        }

        [Fact]
        public async Task FetchMessages_ClearsTypingUsers()
        {
            var plugin = StubApp.NewPlugin();
            plugin.TypingUsersList.Add(Make.User());
            await plugin.FetchMessages(Make.DM(), Fetch.Newest, 16, null);
            Assert.Empty(plugin.TypingUsersList);
        }

        [Fact]
        public async Task FetchServers_ReturnsServerWithChannels()
        {
            var servers = await StubApp.NewPlugin().FetchServers();
            var server = Assert.Single(servers);
            Assert.Equal("Epic gamer soyciety", server.DisplayName);
            Assert.Equal(2, server.Channels.Count);
            Assert.Contains(server.Channels, c => c.ChannelType == ChannelType.ReadOnly);
        }

        [Fact]
        public async Task FetchContacts_ReturnsTwoDirectMessages()
        {
            var contacts = await StubApp.NewPlugin().FetchContacts();
            Assert.Equal(2, contacts.Count);
            Assert.All(contacts, contact => Assert.NotNull(contact.Partner));
        }

        [Fact]
        public async Task FetchConversations_ReturnsDirectMessagesAndGroup()
        {
            var conversations = await StubApp.NewPlugin().FetchConversations();
            Assert.NotEmpty(conversations.OfType<DirectMessage>());
            Assert.NotEmpty(conversations.OfType<Group>());
        }
    }
}
