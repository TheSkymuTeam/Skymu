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
using Stub;
using Xunit;
using Yggdrasil.Bottles;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Skytest.Plugins
{
    public class StubMessagingTests
    {
        private static (Core plugin, List<DialogBottle> dialogs, List<MessageBottle> messages) Capture()
        {
            var plugin = StubApp.NewPlugin();
            var dialogs = new List<DialogBottle>();
            var messages = new List<MessageBottle>();
            plugin.DialogTube += (sender, bottle) => dialogs.Add(bottle);
            plugin.MessageTube += (sender, bottle) => messages.Add(bottle);
            plugin.Authenticate(StubApp.Credential).GetAwaiter().GetResult();
            return (plugin, dialogs, messages);
        }

        [Fact]
        public async Task Authenticate_EmitsWelcomeMessage()
        {
            var plugin = StubApp.NewPlugin();
            var messages = new List<MessageBottle>();
            plugin.MessageTube += (sender, bottle) => messages.Add(bottle);
            await plugin.Authenticate(AuthenticationMethod.Token, "tester");
            var received = Assert.IsType<MessageRecievedBottle>(Assert.Single(messages));
            Assert.Equal("13414", received.ConversationId);
            Assert.Equal("Hello", Assert.IsType<Message>(received.Item).Text);
        }

        [Fact]
        public async Task SendMessage_TextOnly_EmitsDialog()
        {
            var (plugin, dialogs, _) = Capture();
            Assert.True(await plugin.SendMessage(Make.DM(), "hello", null, null, false));
            Assert.Contains(dialogs, d => d.Type == DialogType.Warning && d.Message.StartsWith("Text-only"));
        }

        [Fact]
        public async Task SendMessage_Action_EmitsActionDialog()
        {
            var (plugin, dialogs, _) = Capture();
            await plugin.SendMessage(Make.DM(), "waves", null, null, true);
            Assert.Contains(dialogs, d => d.Message == "Text-only action message sent.");
        }

        [Fact]
        public async Task SendMessage_TextAndAttachment_EmitsDialog()
        {
            var (plugin, dialogs, _) = Capture();
            var attachment = new Attachment(new byte[] { 1, 2 }, "file.bin");
            await plugin.SendMessage(Make.DM(), "hello", attachment, null, false);
            Assert.Contains(dialogs, d => d.Message == "Message with text and attachment sent.");
        }

        [Fact]
        public async Task SendMessage_AttachmentOnly_EmitsDialog()
        {
            var (plugin, dialogs, _) = Capture();
            var attachment = new Attachment(new byte[] { 1, 2 }, "file.bin");
            await plugin.SendMessage(Make.DM(), null, attachment, null, false);
            Assert.Contains(dialogs, d => d.Message == "Attachment-only message sent.");
        }

        [Fact]
        public async Task SendMessage_WithParent_EmitsParentDialog()
        {
            var (plugin, dialogs, _) = Capture();
            await plugin.SendMessage(Make.DM(), "reply", null, "parent-1", false);
            Assert.Contains(dialogs, d => d.Message == "Message references a parent.");
        }

        [Fact]
        public async Task SendMessage_PopulatesTypingUsers()
        {
            var (plugin, _, _) = Capture();
            await plugin.SendMessage(Make.DM(), "hello", null, null, false);
            Assert.Equal(5, plugin.TypingUsersList.Count);
            Assert.Contains(plugin.TypingUsersList, u => u.DisplayName == "Among us");
        }

        [Fact]
        public async Task SendMessage_EchoesMessageThroughTube()
        {
            var plugin = StubApp.NewPlugin();
            var completion = new TaskCompletionSource<MessageRecievedBottle>();
            plugin.MessageTube += (sender, bottle) =>
            {
                if (bottle is MessageRecievedBottle received)
                    completion.TrySetResult(received);
            };
            plugin.Authenticate(StubApp.Credential).GetAwaiter().GetResult();
            var conversation = Make.DM("echo-conversation");
            await plugin.SendMessage(conversation, "echo", null, null, false);

            var winner = await Task.WhenAny(completion.Task, Task.Delay(6000));
            Assert.Same(completion.Task, winner);
            var echoed = await completion.Task;
            Assert.Equal(conversation.Identifier, echoed.ConversationId);
            Assert.Equal("echo", Assert.IsType<Message>(echoed.Item).Text);
        }

        [Fact]
        public async Task EditMessage_IsNotImplemented()
        {
            var (plugin, dialogs, _) = Capture();
            Assert.False(await plugin.EditMessage(Make.DM(), "msg-1", "new text"));
            Assert.Contains(dialogs, d => d.Message == "Message editing is not implemented.");
        }

        [Fact]
        public async Task DeleteMessage_IsNotImplemented()
        {
            var (plugin, dialogs, _) = Capture();
            Assert.False(await plugin.DeleteMessage(Make.DM(), "msg-1"));
            Assert.Contains(dialogs, d => d.Message == "Message deletion is not implemented.");
        }
    }
}
