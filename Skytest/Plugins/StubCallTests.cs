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
    public class StubCallTests
    {
        private static (Core plugin, List<CallBottle> calls) Capture()
        {
            var plugin = StubApp.NewPlugin();
            var calls = new List<CallBottle>();
            plugin.IncomingCallTube += (sender, bottle) => calls.Add(bottle);
            plugin.Authenticate(StubApp.Credential).GetAwaiter().GetResult();
            return (plugin, calls);
        }

        [Fact]
        public async Task SendMessage_CallMe_WithoutConversation_ReturnsFalse()
        {
            var (plugin, calls) = Capture();
            Assert.False(await plugin.SendMessage(Make.DM(), "Call me!", null, null, false));
            Assert.Empty(calls);
        }

        [Fact]
        public async Task SendMessage_CallMe_WithDirectMessage_RaisesIncomingCall()
        {
            var (plugin, calls) = Capture();
            var conversation = Make.DM("call-dm", "mario");
            await plugin.FetchMessages(conversation, Fetch.Newest, 16, null);

            Assert.True(await plugin.SendMessage(conversation, "Call me!", null, null, false));
            var call = Assert.Single(calls);
            Assert.Equal(CallState.Ringing, call.State);
            var caller = Assert.IsType<DirectMessage>(call.Caller);
            Assert.Equal("mario", caller.Partner.Identifier);
        }

        [Fact]
        public async Task SendMessage_CallMe_WithGroup_CallsFirstMember()
        {
            var (plugin, calls) = Capture();
            var conversation = Make.Group("call-group", "Test Group", 0, "peach", "bowser");
            await plugin.FetchMessages(conversation, Fetch.Newest, 16, null);

            await plugin.SendMessage(conversation, "Call me!", null, null, false);
            var caller = Assert.IsType<DirectMessage>(Assert.Single(calls).Caller);
            Assert.Equal("peach", caller.Partner.Identifier);
        }

        [Fact]
        public async Task EndCall_ReturnsTrue()
        {
            var (plugin, _) = Capture();
            var call = new ActiveCall("STUBCALL", Make.DM(), false, new User[0]);
            Assert.True(await plugin.EndCall(call));
        }

        [Fact]
        public async Task DeclineCall_ReturnsFalse()
        {
            Assert.False(await StubApp.NewPlugin().DeclineCall(Make.DM()));
        }

        [Fact]
        public async Task SetMuted_ReturnsFalse()
        {
            var plugin = StubApp.NewPlugin();
            var call = new ActiveCall("STUBCALL", Make.DM(), false, new User[0]);
            Assert.False(await plugin.SetMuted(call, true));
        }

        [Fact]
        public async Task SetVideoEnabled_ReturnsFalse()
        {
            var plugin = StubApp.NewPlugin();
            var call = new ActiveCall("STUBCALL", Make.DM(), false, new User[0]);
            Assert.False(await plugin.SetVideoEnabled(call, true));
        }

        [Fact]
        public void SupportsVideoCalls_IsFalse()
        {
            Assert.False(StubApp.Plugin.SupportsVideoCalls);
        }
    }
}
