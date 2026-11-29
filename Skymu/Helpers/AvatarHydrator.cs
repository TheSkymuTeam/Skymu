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
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Yggdrasil.Models;

namespace Skymu.Helpers
{
    public static class AvatarHydrator
    {
        public static bool HydrateCached(DatabaseManager database, Metadata owner)
        {
            if (database?.Avatars == null || owner == null)
                return false;

            AvatarKind? kind = GetKind(owner);
            if (kind == null || string.IsNullOrEmpty(owner.Identifier) || string.IsNullOrEmpty(owner.AvatarHash))
                return false;

            try
            {
                AvatarRecord cached = database.Avatars.Read(kind.Value, owner.Identifier);
                if (cached == null || cached.Hash != owner.AvatarHash || cached.Image == null || cached.Image.Length == 0)
                    return false;

                owner.Avatar = cached.Image;
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Cached avatar hydration failed for {kind} {owner.Identifier}: {ex.Message}");
                return false;
            }
        }

        public static void HydrateCached(DatabaseManager database, IEnumerable<Metadata> owners)
        {
            if (owners == null)
                return;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (Metadata owner in owners.Where(o => o != null))
            {
                AvatarKind? kind = GetKind(owner);
                if (kind == null || string.IsNullOrEmpty(owner.Identifier))
                    continue;

                string key = kind.Value + ":" + owner.Identifier;
                if (!seen.Add(key))
                    continue;

                HydrateCached(database, owner);
            }
        }

        public static void HydrateCachedDirectMessages(
            DatabaseManager database,
            IEnumerable<DirectMessage> conversations
        )
        {
            if (conversations == null)
                return;

            foreach (
                var group in conversations
                    .Where(dm => dm?.Partner != null)
                    .GroupBy(dm => dm.Partner.Identifier, StringComparer.Ordinal)
            )
            {
                User partner = group.First().Partner;
                HydrateCached(database, partner);

                foreach (DirectMessage dm in group)
                {
                    if (dm.Partner != partner)
                    {
                        dm.Partner.AvatarHash = partner.AvatarHash;
                        dm.Partner.Avatar = partner.Avatar;
                    }

                    dm.AvatarHash = partner.AvatarHash;
                    dm.Avatar = partner.Avatar;
                }
            }
        }

        public static async Task Hydrate(DatabaseManager database, Metadata owner)
        {
            if (database?.Avatars == null || owner == null)
                return;

            AvatarKind? kind = GetKind(owner);
            if (kind == null || string.IsNullOrEmpty(owner.Identifier))
                return;

            if (HydrateCached(database, owner))
                return;

            if (string.IsNullOrEmpty(owner.AvatarHash))
                return;

            string hash = owner.AvatarHash;
            string identity = owner.Identifier;

            try
            {
                if (Universal.Plugin == null)
                    return;

                await Universal.Plugin.PopulateAvatarImage(owner);

                if (owner.Avatar != null && owner.Avatar.Length > 0)
                    database.Avatars.Write(kind.Value, identity, hash, owner.Avatar);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Avatar hydration failed for {kind} {identity}: {ex.Message}");
            }
        }

        public static async Task HydrateMany(DatabaseManager database, IEnumerable<Metadata> owners)
        {
            if (owners == null)
                return;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var tasks = new List<Task>();

            foreach (Metadata owner in owners.Where(o => o != null))
            {
                AvatarKind? kind = GetKind(owner);
                if (kind == null || string.IsNullOrEmpty(owner.Identifier))
                    continue;

                string key = kind.Value + ":" + owner.Identifier;
                if (!seen.Add(key))
                    continue;

                tasks.Add(Hydrate(database, owner));
            }

            await Task.WhenAll(tasks);
        }

        public static Task HydrateContacts(DatabaseManager database, IEnumerable<DirectMessage> contacts)
        {
            return HydrateDirectMessages(database, contacts);
        }

        public static Task HydrateConversations(DatabaseManager database, IEnumerable<Conversation> conversations)
        {
            if (conversations == null)
                return Task.CompletedTask;

            List<Conversation> all = conversations.Where(c => c != null).ToList();
            List<DirectMessage> dms = all.OfType<DirectMessage>().ToList();
            IEnumerable<Metadata> others = all.Where(c => !(c is DirectMessage)).Cast<Metadata>();

            return Task.WhenAll(
                HydrateMany(database, others),
                HydrateDirectMessages(database, dms)
            );
        }

        public static async Task HydrateDirectMessages(DatabaseManager database, IEnumerable<DirectMessage> conversations)
        {
            if (conversations == null)
                return;

            List<DirectMessage> dms = conversations.Where(dm => dm?.Partner != null).ToList();
            if (dms.Count == 0)
                return;

            var tasks = dms
                .GroupBy(dm => dm.Partner.Identifier, StringComparer.Ordinal)
                .Select(group => HydratePartnerAndSync(database, group));

            await Task.WhenAll(tasks);
        }

        private static async Task HydratePartnerAndSync(
            DatabaseManager database,
            IGrouping<string, DirectMessage> group
        )
        {
            User partner = group.First().Partner;
            await Hydrate(database, partner);

            foreach (DirectMessage dm in group)
            {
                if (dm.Partner != partner)
                {
                    dm.Partner.AvatarHash = partner.AvatarHash;
                    dm.Partner.Avatar = partner.Avatar;
                }

                dm.AvatarHash = partner.AvatarHash;
                dm.Avatar = partner.Avatar;
            }
        }

        public static Task HydrateServers(DatabaseManager database, IEnumerable<Server> servers)
        {
            return HydrateMany(database, servers?.Where(s => s != null).Cast<Metadata>());
        }

        public static Task HydrateGroup(DatabaseManager database, Group group)
        {
            if (group == null)
                return Task.CompletedTask;

            IEnumerable<Metadata> owners = new[] { (Metadata)group }
                .Concat(group.Members?.Where(m => m != null).Cast<Metadata>()
                    ?? Enumerable.Empty<Metadata>());
            return HydrateMany(database, owners);
        }

        private static AvatarKind? GetKind(Metadata owner)
        {
            if (owner is User)
                return AvatarKind.User;
            if (owner is Group)
                return AvatarKind.Group;
            if (owner is Server)
                return AvatarKind.Server;
            return null;
        }
    }
}
