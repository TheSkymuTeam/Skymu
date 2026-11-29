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

using Skymu.Databases;
using Skymu.Helpers;
using System;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using Yggdrasil.Models;

namespace Skytest
{
    public class AvatarCacheTests
    {
        private static byte[] Png(params byte[] tail)
            => new byte[] { 0x89, 0x50, 0x4E, 0x47 }.Concat(tail).ToArray();

        [Fact]
        public void Avatars_Write_ReadsBackHashAndImage()
        {
            using var db = new TempDatabase();
            byte[] image = Png(1, 2, 3);

            Assert.True(db.Db.Avatars.Write(AvatarKind.User, "alice", "hash-one", image));

            AvatarRecord record = db.Db.Avatars.Read(AvatarKind.User, "alice");
            Assert.NotNull(record);
            Assert.Equal("hash-one", record.Hash);
            Assert.Equal(image, record.Image);
        }

        [Fact]
        public void Avatars_Write_MirrorsAllThreeKindsIntoLegacyColumns()
        {
            using var db = new TempDatabase();

            var partner = Make.User("carol", "carol_u", "Carol");
            var dm = new DirectMessage(partner, 0, "dm-carol", DateTime.UtcNow);
            Group group = Make.Group("grp-avatar", "Group Avatar");
            var server = new Server("Server", "srv-avatar", null, null, null);
            db.Db.Conversations.Write(new Conversation[] { dm, group });
            db.Db.Contacts.Write(new[] { dm });
            db.Db.Servers.Write(new[] { server });

            byte[] userImage = Png(10);
            byte[] groupImage = Png(20);
            byte[] serverImage = Png(30);
            db.Db.Avatars.Write(AvatarKind.User, "carol", "u-hash", userImage);
            db.Db.Avatars.Write(AvatarKind.Group, "grp-avatar", "g-hash", groupImage);
            db.Db.Avatars.Write(AvatarKind.Server, "srv-avatar", "s-hash", serverImage);

            Assert.Equal(userImage, db.Db.Contacts.Read("carol").Avatar);
            Assert.Equal(userImage, ((DirectMessage)db.Db.Conversations.Read("dm-carol")).Partner.Avatar);
            Assert.Equal(groupImage, db.Db.Conversations.Read("grp-avatar").Avatar);
            Assert.Equal(serverImage, db.Db.Servers.Read().Single().Avatar);
        }

        [Fact]
        public void LegacyWriters_NullAvatar_DoesNotClearCachedBytes()
        {
            using var db = new TempDatabase();
            byte[] image = Png(40);
            var withAvatar = Make.User("dave", "dave_u", "Dave", avatar: image);
            var dmWithAvatar = new DirectMessage(withAvatar, 0, "dm-dave", DateTime.UtcNow);
            db.Db.Conversations.Write(new[] { dmWithAvatar });
            db.Db.Contacts.Write(new[] { dmWithAvatar });

            var withoutAvatar = Make.User("dave", "dave_u", "Dave");
            var dmWithoutAvatar = new DirectMessage(withoutAvatar, 0, "dm-dave", DateTime.UtcNow);
            db.Db.Conversations.Write(new[] { dmWithoutAvatar });
            db.Db.Contacts.Write(new[] { dmWithoutAvatar });

            Assert.Equal(image, db.Db.Contacts.Read("dave").Avatar);
            Assert.Equal(image, ((DirectMessage)db.Db.Conversations.Read("dm-dave")).Partner.Avatar);
        }

        [Fact]
        public void Backfill_LegacyColumns_SeedsAvatarRows()
        {
            using var db = new TempDatabase();
            byte[] image = Png(50);
            var partner = Make.User("erin", "erin_u", "Erin", avatar: image);
            var dm = new DirectMessage(partner, 0, "dm-erin", DateTime.UtcNow);
            db.Db.Conversations.Write(new[] { dm });
            db.Db.Contacts.Write(new[] { dm });

            var reopened = new DatabaseManager(user: null, custom_db_folder: db.Folder);
            AvatarRecord record = reopened.Avatars.Read(AvatarKind.User, "erin");

            Assert.NotNull(record);
            Assert.Equal(image, record.Image);
            Assert.True(string.IsNullOrEmpty(record.Hash));
        }

        [Fact]
        public async Task Hydrator_MatchingHash_LoadsCachedImage()
        {
            using var db = new TempDatabase();
            byte[] image = Png(70);
            db.Db.Avatars.Write(AvatarKind.User, "grace", "cached-hash", image);

            var user = new User(
                "Grace",
                "grace_u",
                "grace",
                avatar_hash: "cached-hash"
            );

            await AvatarHydrator.Hydrate(db.Db, user);

            Assert.Equal(image, user.Avatar);
        }

        [Fact]
        public void HydrateCached_MatchingHash_LoadsCachedImage()
        {
            using var db = new TempDatabase();
            byte[] image = Png(75);
            db.Db.Avatars.Write(AvatarKind.User, "grace-cached", "cached-hash", image);

            var user = new User(
                "Grace",
                "grace-cached_u",
                "grace-cached",
                avatar_hash: "cached-hash"
            );

            Assert.True(AvatarHydrator.HydrateCached(db.Db, user));
            Assert.Equal(image, user.Avatar);
        }

        [Fact]
        public void HydrateCachedDirectMessages_CopiesPartnerAvatarIntoConversation()
        {
            using var db = new TempDatabase();
            byte[] image = Png(95);
            db.Db.Avatars.Write(AvatarKind.User, "ivan-cached", "ivan-hash", image);

            var partner = new User("Ivan", "ivan-cached_u", "ivan-cached", avatar_hash: "ivan-hash");
            var dm = new DirectMessage(partner, 0, "dm-ivan-cached", DateTime.UtcNow);

            AvatarHydrator.HydrateCachedDirectMessages(db.Db, new[] { dm });

            Assert.Equal(image, partner.Avatar);
            Assert.Equal(image, dm.Avatar);
            Assert.Equal("ivan-hash", dm.AvatarHash);
        }

        [Fact]
        public async Task HydrateDirectMessages_CopiesPartnerAvatarIntoConversation()
        {
            using var db = new TempDatabase();
            byte[] image = Png(90);
            db.Db.Avatars.Write(AvatarKind.User, "ivan", "ivan-hash", image);

            var partner = new User("Ivan", "ivan_u", "ivan", avatar_hash: "ivan-hash");
            var dm = new DirectMessage(partner, 0, "dm-ivan", DateTime.UtcNow);

            await AvatarHydrator.HydrateDirectMessages(db.Db, new[] { dm });

            Assert.Equal(image, partner.Avatar);
            Assert.Equal(image, dm.Avatar);
            Assert.Equal("ivan-hash", dm.AvatarHash);
        }

        [Fact]
        public async Task Hydrator_MissingHash_DoesNotResetAvatar()
        {
            using var db = new TempDatabase();
            byte[] original = Png(80);
            var user = new User(
                "Heidi",
                "heidi_u",
                "heidi",
                avatar: original,
                avatar_hash: null
            );

            await AvatarHydrator.Hydrate(db.Db, user);

            Assert.Equal(original, user.Avatar);
        }
    }
}
