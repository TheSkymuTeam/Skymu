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
using Yggdrasil.Models;

namespace Discord.Helpers
{
    public enum MessageEventType
    {
        Create,
        Delete,
        BulkDelete,
        Update,
        ReactionAdd,
        ReactionRemove
    }

    internal class HelperClasses
    {
        public class DiscordMessageReceivedEventArgs : EventArgs
        {
            public MessageEventType EventType { get; set; }

            public string ChannelId { get; set; }
            public string Identifier { get; set; }
            public IEnumerable<string> BulkIdentifiers { get; set; }

            public User Sender { get; set; }
            public DateTime Timestamp { get; set; }
            public string Text { get; set; }
            public Attachment[] Attachments { get; set; }
            public Message ParentMessage { get; set; } = null;
            public uint RoleColor { get; set; }
            public ConversationItem Item { get; set; }
            public MessageReaction Reaction { get; set; }
            public string ReactionUserId { get; set; }
        }
    }
}
