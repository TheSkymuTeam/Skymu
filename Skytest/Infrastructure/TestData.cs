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
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Skytest
{
    internal static class Make
    {
        internal static User User(
            string id = "alice",
            string username = "alice_user",
            string display = "Alice",
            string status = null,
            byte[] avatar = null)
            => new User(display, username, id, status, avatar: avatar);

        internal static DirectMessage DM(string convoId = "dm-alice", string partnerId = "alice", int unread = 0)
            => new DirectMessage(User(partnerId), unread, convoId, DateTime.UtcNow);

        internal static Group Group(
            string convoId = "grp-1",
            string name = "Test Group",
            int unread = 0,
            params string[] memberIds)
        {
            var members = memberIds.Length > 0
                ? memberIds.Select(id => User(id)).ToArray()
                : new[] { User("bob"), User("charlie") };
            return new Group(name, convoId, unread, members, last_message_time: DateTime.UtcNow);
        }

        internal static Message TextMessage(
            string id = "msg-1",
            string authorId = "alice",
            string text = "Hello!",
            DateTime? time = null)
            => new Message(id, User(authorId), time ?? DateTime.UtcNow, text: text);

        internal static Message MessageWithImage(
            string id = "msg-img-1",
            string authorId = "alice",
            byte[] imageBytes = null,
            string imageName = "photo.jpg")
        {
            var message = new Message(id, User(authorId), DateTime.UtcNow, text: null);
            message.Attachments = new[]
            {
                new Attachment(imageBytes ?? new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x01, 0x02 }, imageName, null, AttachmentType.Image)
            };
            return message;
        }

        internal static CallStartedNotice CallStarted(string authorId = "alice")
            => new CallStartedNotice(User(authorId), false, DateTime.UtcNow);

        internal static CallEndedNotice CallEnded(
            string authorId = "alice",
            double durationSecs = 120,
            bool video = false)
            => new CallEndedNotice(
                User(authorId),
                TimeSpan.FromSeconds(durationSecs),
                video,
                DateTime.UtcNow);
    }
}
