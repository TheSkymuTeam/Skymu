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
using System.Collections.Concurrent;
using System.Collections.Generic;
using Yggdrasil.Models;

namespace Discord.Users
{
    internal static class GuildRoleStore
    {
        private static readonly ConcurrentDictionary<string, Dictionary<string, Role>> _rolesByGuild =
            new ConcurrentDictionary<string, Dictionary<string, Role>>(StringComparer.Ordinal);

        private static readonly ConcurrentDictionary<string, string> _guildByChannel =
            new ConcurrentDictionary<string, string>(StringComparer.Ordinal);

        public static void CacheGuild(string guildId, IEnumerable<Role> roles, IEnumerable<ServerChannel> channels)
        {
            if (string.IsNullOrWhiteSpace(guildId))
                return;

            var byId = new Dictionary<string, Role>(StringComparer.Ordinal);
            if (roles != null)
            {
                foreach (var role in roles)
                {
                    if (role != null && !string.IsNullOrEmpty(role.Identifier))
                        byId[role.Identifier] = role;
                }
            }

            _rolesByGuild[guildId] = byId;

            if (channels != null)
            {
                foreach (var channel in channels)
                {
                    if (channel != null && !string.IsNullOrEmpty(channel.Identifier))
                        _guildByChannel[channel.Identifier] = guildId;
                }
            }
        }

        public static string GetGuildId(string channelId)
        {
            if (string.IsNullOrEmpty(channelId))
                return null;

            string guildId;
            return _guildByChannel.TryGetValue(channelId, out guildId) ? guildId : null;
        }

        public static uint ResolveColor(string guildId, IEnumerable<string> roleIds)
        {
            if (string.IsNullOrWhiteSpace(guildId) || roleIds == null)
                return 0;

            Dictionary<string, Role> byId;
            if (!_rolesByGuild.TryGetValue(guildId, out byId))
                return 0;

            var roles = new List<Role>();
            foreach (string roleId in roleIds)
            {
                Role role;
                if (!string.IsNullOrEmpty(roleId) && byId.TryGetValue(roleId, out role))
                    roles.Add(role);
            }

            return Role.GetHighestColor(roles);
        }

        public static void Clear()
        {
            _rolesByGuild.Clear();
            _guildByChannel.Clear();
        }
    }
}
