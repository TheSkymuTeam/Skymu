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
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Skymu;
using Skymu.ViewModels;
using Xunit;
using Yggdrasil;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Skytest.ViewModels
{
    public class MainViewModelTests
    {
        private static MainViewModel NewViewModel()
        {
            StubApp.Ensure();
            return new MainViewModel();
        }

        [Fact]
        public void Constructor_SetsSharedStateAndCollections()
        {
            var vm = NewViewModel();
            Assert.Same(vm, Universal.ActiveViewModel);
            Assert.NotNull(vm.ActiveConversation);
            Assert.NotNull(vm.DisplayConversation);
            Assert.NotNull(vm.ContactList);
            Assert.NotNull(vm.ServerList);
            Assert.NotNull(vm.ConversationList);
            Assert.Empty(vm.ActiveConversation);
            Assert.Empty(vm.DisplayConversation);
        }

        [Fact]
        public void DisplayConversation_GroupsMessagesByDate()
        {
            var vm = NewViewModel();
            var firstDate = new DateTime(2022, 1, 2, 10, 0, 0);
            var messages = new[]
            {
                Make.TextMessage("msg-1", time: firstDate),
                Make.TextMessage("msg-2", time: firstDate.AddHours(1)),
                Make.TextMessage("msg-3", time: firstDate.AddDays(1))
            };

            foreach (var message in messages)
                vm.ActiveConversation.Add(message);

            var firstHeader = Assert.IsType<DateHeaderItem>(vm.DisplayConversation[0]);
            Assert.Equal(firstDate.ToString("dddd, MMMM d, yyyy"), firstHeader.DateText);
            Assert.Same(messages[0], vm.DisplayConversation[1]);
            Assert.Same(messages[1], vm.DisplayConversation[2]);
            var secondHeader = Assert.IsType<DateHeaderItem>(vm.DisplayConversation[3]);
            Assert.Equal(messages[2].Time.ToString("dddd, MMMM d, yyyy"), secondHeader.DateText);
            Assert.Same(messages[2], vm.DisplayConversation[4]);
            Assert.Equal(5, vm.DisplayConversation.Count);

            vm.ActiveConversation.Remove(messages[0]);
            Assert.Same(messages[1], vm.DisplayConversation[1]);
            Assert.Equal(secondHeader.DateText, Assert.IsType<DateHeaderItem>(vm.DisplayConversation[2]).DateText);

            vm.ClearActiveConversation();
            Assert.Empty(vm.DisplayConversation);
        }

        [Fact]
        public void GetIntFromStatus_MapsKnownValues()
        {
            Assert.Equal(2, MainViewModel.GetIntFromStatus(PresenceStatus.Online));
            Assert.Equal(3, MainViewModel.GetIntFromStatus(PresenceStatus.Away));
            Assert.Equal(5, MainViewModel.GetIntFromStatus(PresenceStatus.DoNotDisturb));
            Assert.Equal(14, MainViewModel.GetIntFromStatus(PresenceStatus.Offline));
        }

        [Fact]
        public void GetStatusFromInt_MapsKnownValues()
        {
            Assert.Equal(PresenceStatus.Online, MainViewModel.GetStatusFromInt(2));
            Assert.Equal(PresenceStatus.Away, MainViewModel.GetStatusFromInt(3));
            Assert.Equal(PresenceStatus.Offline, MainViewModel.GetStatusFromInt(14));
        }

        [Fact]
        public void GetIntFromChannelType_MapsKnownValues()
        {
            Assert.Equal(1, MainViewModel.GetIntFromChannelType(ChannelType.Voice));
            Assert.Equal(2, MainViewModel.GetIntFromChannelType(ChannelType.Standard));
            Assert.Equal(6, MainViewModel.GetIntFromChannelType(ChannelType.Announcement));
        }

        [Fact]
        public void SelectConversation_SetsConversationAndRaisesEvent()
        {
            var vm = NewViewModel();
            var conversation = Make.DM("select-conversation");
            var raised = new List<Conversation>();
            vm.ConversationChanged += (sender, e) => raised.Add((Conversation)sender);

            vm.SelectConversation(conversation);

            Assert.Same(conversation, vm.SelectedConversation);
            Assert.Same(conversation, Assert.Single(raised));
        }

        [Fact]
        public void MarkConversationRead_WhileWindowInactive_DefersUntilActivated()
        {
            var vm = NewViewModel();
            vm.IsChatOpen = true;
            vm.IsWindowActive = false;
            var conversation = Make.DM("deferred-read", unread: 3);

            vm.SelectConversation(conversation);

            Assert.Equal(3, conversation.UnreadCount);

            vm.OnWindowActivated();

            Assert.True(vm.IsWindowActive);
            Assert.Equal(0, conversation.UnreadCount);
        }

        [Fact]
        public void MarkConversationRead_WhileWindowActive_ClearsUnreadImmediately()
        {
            var vm = NewViewModel();
            vm.IsChatOpen = true;
            vm.IsWindowActive = true;
            var conversation = Make.DM("immediate-read", unread: 2);

            vm.SelectConversation(conversation);

            Assert.Equal(0, conversation.UnreadCount);
        }

        [Fact]
        public void OnWindowActivated_LeavesUnreadWhenChatIsClosed()
        {
            var vm = NewViewModel();
            vm.IsChatOpen = false;
            vm.IsWindowActive = false;
            var conversation = Make.DM("closed-chat", unread: 4);

            vm.SelectConversation(conversation);
            vm.OnWindowActivated();

            Assert.Equal(4, conversation.UnreadCount);
        }

        [Fact]
        public void ClearActiveConversation_RemovesItems()
        {
            var vm = NewViewModel();
            var message = Make.TextMessage();
            vm.ActiveConversation.Add(message);
            StubApp.Plugin.TypingUsersList.Add(Make.User());

            vm.ClearActiveConversation();

            Assert.Empty(vm.ActiveConversation);
            Assert.Empty(StubApp.Plugin.TypingUsersList);
        }

        [Fact]
        public void CheckCallEligibility_AllowsDirectMessagesGroupsAndVoiceChannels()
        {
            var vm = NewViewModel();
            Assert.True(vm.CheckCallEligibility(Make.DM()));
            Assert.True(vm.CheckCallEligibility(Make.Group()));
            Assert.True(vm.CheckCallEligibility(
                new ServerChannel("voice", "voice-1", "server-1", 0, ChannelType.Voice)));
        }

        [Fact]
        public void CheckCallEligibility_ReturnsFalseWithoutCallPlugin()
        {
            var vm = NewViewModel();
            var callPlugin = Universal.CallPlugin;
            Universal.CallPlugin = null;
            try
            {
                Assert.False(vm.CheckCallEligibility(Make.DM()));
            }
            finally
            {
                Universal.CallPlugin = callPlugin;
            }
        }

        [Theory]
        [InlineData("online", PresenceStatus.Online)]
        [InlineData("offline", PresenceStatus.Offline)]
        [InlineData("invisible", PresenceStatus.Invisible)]
        [InlineData("away", PresenceStatus.Away)]
        [InlineData("dnd", PresenceStatus.DoNotDisturb)]
        [InlineData("unknown", PresenceStatus.Unknown)]
        public void GetConnectionStatusFromName_MapsMenuItem(string name, PresenceStatus expected)
        {
            Assert.Equal(expected, NewViewModel().GetConnectionStatusFromName(name));
        }

        [Fact]
        public void GetUniqueEmojiList_ReturnsDistinctNames()
        {
            var entries = new List<(string key, string filename)>(NewViewModel().GetUniqueEmojiList());
            Assert.NotEmpty(entries);
            var names = new List<string>();
            foreach (var entry in entries)
                names.Add(entry.filename);
            Assert.Equal(names.Count, names.Distinct().Count());
            Assert.Contains(entries, entry => entry.filename == "smile");
        }

        [Fact]
        public async Task RunSpeedTest_PublishesFailureIconWithoutThrowing()
        {
            var vm = NewViewModel();
            using var client = new HttpClient(new FailingHandler());
            var icons = new List<string>();
            vm.SpeedTestIconUpdated += icons.Add;

            await vm.RunSpeedTest(client);

            Assert.Equal("Themeable/main_network-none.png", icons.Last());
        }

        private sealed class FailingHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                throw new HttpRequestException();
            }
        }
    }
}
