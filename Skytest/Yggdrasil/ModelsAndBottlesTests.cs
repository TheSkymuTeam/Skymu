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
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Skymu;
using Xunit;
using Yggdrasil.Bottles;
using Skymu.UI;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;
using Skytest.ViewModels;

namespace Skytest.YggdrasilTests
{
    public class ModelsAndBottlesTests
    {
        [Fact]
        public void User_PropertyChanges_AreRaised()
        {
            var user = Make.User();
            var changed = new List<string>();
            ((INotifyPropertyChanged)user).PropertyChanged += (sender, e) => changed.Add(e.PropertyName);
            user.DisplayName = "Alice Updated";
            user.Status = "busy";
            user.ConnectionStatus = PresenceStatus.Online;
            Assert.Equal(
                new[] { nameof(Metadata.DisplayName), nameof(User.Status), nameof(User.ConnectionStatus) },
                changed
            );
        }

        [Fact]
        public void User_SettingSameValue_DoesNotRaiseChange()
        {
            var user = Make.User();
            var count = 0;
            user.PropertyChanged += (sender, e) => count++;
            user.DisplayName = user.DisplayName;
            Assert.Equal(0, count);
        }

        [Fact]
        public void DirectMessage_DerivesMetadataFromPartner()
        {
            var partner = Make.User("mario", display: "Mario");
            var dm = new DirectMessage(partner, 3, "dm-1", new DateTime(2025, 1, 2));
            Assert.Same(partner, dm.Partner);
            Assert.Equal("Mario", dm.DisplayName);
            Assert.Equal(3, dm.UnreadCount);
            Assert.Equal(new DateTime(2025, 1, 2), dm.LastMessageTime);
        }

        [Fact]
        public void Group_DefaultsLastMessageTime()
        {
            var group = new Group("group", "g1", 0, new[] { Make.User() });
            Assert.Single(group.Members);
            Assert.NotEqual(default, group.LastMessageTime);
        }

        [Fact]
        public void Server_UsesMemberCountWhenNotSupplied()
        {
            var server = new Server(
                "server",
                "s1",
                new List<ServerMember> { new ServerMember(Make.User()) },
                new List<Role>(),
                new List<ServerChannel>()
            );
            Assert.Equal(1, server.MemberCount);
            Assert.Empty(server.GroupedChannels);
            Assert.Empty(server.CategoryMap);
        }

        [Fact]
        public void Role_HighestColor_UsesPriorityAndSkipsUncolored()
        {
            var roles = new[]
            {
                new Role("low", "1", 0xFF0000, position: 1),
                new Role("high", "2", 0x00FF00, position: 5),
                new Role("uncolored", "3", 0, position: 10),
                new Role("mid", "4", 0x0000FF, position: 3)
            };

            Assert.Equal(0x00FF00u, Role.GetHighestColor(roles));
            Assert.Equal(0u, Role.GetHighestColor(new[] { roles[2] }));
            Assert.Equal(0u, Role.GetHighestColor(null));
        }

        [Fact]
        public void ServerMember_UsesHighestPriorityRoleColor()
        {
            var member = new ServerMember(Make.User(), new List<Role>
            {
                new Role("low", "1", 0xFF0000, position: 1),
                new Role("high", "2", 0x00FF00, position: 5)
            });

            Assert.Equal(0x00FF00u, member.GetRoleColor());

            member.Roles.Add(new Role("higher", "3", 0x0000FF, position: 20, permissions: 8));
            Assert.Equal(0x0000FFu, member.GetRoleColor());
            Assert.Equal(8ul, member.Roles[2].Permissions);
        }

        [Fact]
        public void ServerChannel_ExposesTypeAndParent()
        {
            var channel = new ServerChannel("general", "c1", "s1", 2, ChannelType.Voice, position: 3);
            Assert.Equal("s1", channel.ParentServerID);
            Assert.Equal(ChannelType.Voice, channel.ChannelType);
            Assert.Equal(3, channel.Position);
        }

        [Fact]
        public void Attachments_PreserveKindAndPayload()
        {
            var bytes = new byte[] { 1, 2, 3 };
            var file = new Attachment(bytes, "file.bin");
            var remote = new Attachment("https://example.invalid/a.png", "remote.png");
            var remoteFile = new Attachment("https://example.invalid/report.pdf", "report.pdf", AttachmentType.File, 4096);
            Assert.Equal(AttachmentType.File, file.Type);
            Assert.Equal(bytes, file.File);
            Assert.Equal(3, file.Size);
            Assert.True(file.IsDownloaded);
            Assert.Equal("remote.png", remote.Name);
            Assert.Equal("https://example.invalid/a.png", remote.Url);
            Assert.Equal(AttachmentType.File, remoteFile.Type);
            Assert.Equal(4096, remoteFile.Size);
            Assert.False(remoteFile.IsDownloaded);
        }

        [Fact]
        public void SavedCredential_DefaultsToAutoLogin()
        {
            var credential = new SavedCredential(Make.User(), "token", AuthenticationMethod.Token, "stub");
            Assert.True(credential.AutoLogin);
            Assert.Equal("token", credential.PasswordOrToken);
        }

        [Fact]
        public void Messages_ExposeParentAndForwarding()
        {
            var parent = Make.TextMessage("parent");
            var reply = new Message(
                "reply",
                Make.User(),
                DateTime.UtcNow,
                "reply text",
                parent_message: parent,
                is_forwarded: true
            );
            Assert.Same(parent, reply.ParentMessage);
            Assert.True(reply.IsForwarded);
            Assert.IsType<ActionMessage>(
                new ActionMessage("action", Make.User(), DateTime.UtcNow, "acted")
            );
        }

        [Fact]
        public void CallNotices_CarryMetadata()
        {
            var started = Make.CallStarted();
            var ended = Make.CallEnded(durationSecs: 90, video: true);
            Assert.False(started.IsVideoCall);
            Assert.Equal(TimeSpan.FromSeconds(90), ended.Duration);
            Assert.True(ended.IsVideoCall);
        }

        [Fact]
        public void DialogBottle_Overloads_PreserveArguments()
        {
            Func<bool, object> action = result => result;
            var simple = new DialogBottle(DialogType.Warning, "message");
            var copyable = new DialogBottle(DialogType.Information, "message", "copied");
            var actionable = new DialogBottle(DialogType.Choice, "message", action);
            Assert.Equal(DialogType.Warning, simple.Type);
            Assert.Null(simple.CopyToClipboardText);
            Assert.Equal("copied", copyable.CopyToClipboardText);
            Assert.Same(action, actionable.Action);
        }

        [Fact]
        public void MessageBottles_ExposeIdentifiers()
        {
            var item = Make.TextMessage("m1");
            var received = new MessageRecievedBottle("c1", item, true);
            var edited = new MessageEditedBottle("c1", "old", item);
            var deleted = new MessageDeletedBottle("c1", "m1");
            Assert.Equal("c1", received.ConversationId);
            Assert.Same(item, received.Item);
            Assert.True(received.SentInServerChannel);
            Assert.Equal("old", edited.OldItemId);
            Assert.Equal("m1", deleted.DeletedItemId);
        }

        [Fact]
        public void ListBottles_ExposeListAndItem()
        {
            var dm = Make.DM();
            var updated = new ListItemUpdatedBottle(ListType.Contacts, dm);
            var removed = new ListItemRemovedBottle(ListType.Conversations, "c1");
            Assert.Equal(ListType.Contacts, updated.List);
            Assert.Same(dm, updated.Item);
            Assert.Equal("c1", removed.Identifier);
        }

        [Fact]
        public void CallBottle_ExposeStateAndFailure()
        {
            var dm = Make.DM();
            var ringing = new CallBottle(dm, CallState.Ringing);
            var failed = new CallBottle(dm, CallState.Failed, "no device");
            Assert.Equal(CallState.Ringing, ringing.State);
            Assert.Null(ringing.FailReason);
            Assert.Equal("no device", failed.FailReason);
        }

        [Fact]
        public void ActiveCall_HasInitialState()
        {
            var conversation = Make.DM();
            var call = new ActiveCall("id", conversation, true, new[] { Make.User() });
            Assert.Equal("id", call.CallId);
            Assert.Same(conversation, call.Conversation);
            Assert.True(call.IsVideo);
            Assert.Equal(CallState.Ringing, call.State);
            Assert.NotEqual(default, call.StartedAt);
        }

        [Fact]
        public void ClickableConfiguration_PreservesDelimiters()
        {
            var config = new ClickableConfiguration(ClickableItemType.User, "<@", ">");
            Assert.Equal("<@", config.DelimiterLeft);
            Assert.Equal(">", config.DelimiterRight);
            Assert.Equal(ClickableItemType.User, config.Type);
        }

        [Fact]
        public void AuthTypeInfo_PreservesCustomLabels()
        {
            var info = new AuthTypeInfo(
                AuthenticationMethod.Password,
                "username",
                "password kind",
                "secret"
            );
            Assert.Equal("username", info.CustomTextUsername);
            Assert.Equal("password kind", info.CustomTextAuthType);
            Assert.Equal("secret", info.CustomTextPassword);
        }

        [Fact]
        public void GroupByDate_PreservesFilteredOrderWithinHeaders()
        {
            var today = DateTime.Today.AddHours(12);
            var yesterday = DateTime.Today.AddDays(-1).AddHours(12);
            var conversations = new[]
            {
                new DirectMessage(Make.User("bob", display: "Bob"), 0, "dm-bob", yesterday),
                new DirectMessage(Make.User("alice", display: "Alice"), 0, "dm-alice", today),
                new DirectMessage(Make.User("alicia", display: "Alicia"), 0, "dm-alicia", today)
            };

            // making a new instance of the VM just for unit tests is better than making this
            // method and all it depends on static LOL
            var grouped = MainViewModelTests.NewViewModel().GroupByDate(conversations, true);

            Assert.Equal(5, grouped.Count);
            Assert.IsType<DateHeaderItem>(grouped[0]);
            Assert.Same(conversations[1], grouped[1]);
            Assert.Same(conversations[2], grouped[2]);
            Assert.IsType<DateHeaderItem>(grouped[3]);
            Assert.Same(conversations[0], grouped[4]);
        }
    }
}
