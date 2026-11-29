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
using System.Threading;
using Yggdrasil.Models;

namespace Discord.Users
{
    internal static class GuildRoleStore
    {
        private const int MaxCachedGuilds = 1000;
        private const int MaxCachedRoles = 1000;
        private const int MaxCachedChannels = 1000;

        private static readonly ConcurrentDictionary<string, Dictionary<string, Role>> _rolesByGuild =
            new ConcurrentDictionary<string, Dictionary<string, Role>>(StringComparer.Ordinal);

        private static readonly ConcurrentDictionary<string, string> _guildByChannel =
            new ConcurrentDictionary<string, string>(StringComparer.Ordinal);

        private static readonly ConcurrentDictionary<string, long> _guildLastUsed =
            new ConcurrentDictionary<string, long>(StringComparer.Ordinal);
        private static readonly ConcurrentDictionary<string, long> _channelLastUsed =
            new ConcurrentDictionary<string, long>(StringComparer.Ordinal);
        private static long _guildClock;
        private static long _channelClock;

        private static void Touch<TKey>(ConcurrentDictionary<TKey, long> stamps, ref long clock, TKey key)
        {
            stamps[key] = Interlocked.Increment(ref clock);
        }

        private static TKey FindOldest<TKey>(ConcurrentDictionary<TKey, long> stamps, TKey keepKey)
        {
            TKey oldestKey = default;
            long oldest = long.MaxValue;
            foreach (var pair in stamps)
            {
                if (EqualityComparer<TKey>.Default.Equals(pair.Key, keepKey) || pair.Value >= oldest)
                    continue;
                oldestKey = pair.Key;
                oldest = pair.Value;
            }
            return oldestKey;
        }

        private static void TrimGuilds(string keepKey)
        {
            Touch(_guildLastUsed, ref _guildClock, keepKey);
            while (_rolesByGuild.Count >= MaxCachedGuilds && !_rolesByGuild.ContainsKey(keepKey))
            {
                string victim = FindOldest(_guildLastUsed, keepKey);
                if (victim == null)
                {
                    foreach (var key in _rolesByGuild.Keys)
                    {
                        if (key != keepKey)
                        {
                            victim = key;
                            break;
                        }
                    }
                }
                if (victim == null)
                    break;
                long ignoredStamp;
                _guildLastUsed.TryRemove(victim, out ignoredStamp);
                Dictionary<string, Role> ignored;
                if (!_rolesByGuild.TryRemove(victim, out ignored))
                    continue;
                foreach (var channel in _guildByChannel)
                {
                    if (channel.Value == victim)
                    {
                        string ignoredChannel;
                        _guildByChannel.TryRemove(channel.Key, out ignoredChannel);
                        long ignoredChannelStamp;
                        _channelLastUsed.TryRemove(channel.Key, out ignoredChannelStamp);
                    }
                }
            }
        }

        private static void TrimChannels(string keepKey)
        {
            Touch(_channelLastUsed, ref _channelClock, keepKey);
            while (_guildByChannel.Count >= MaxCachedChannels && !_guildByChannel.ContainsKey(keepKey))
            {
                string victim = FindOldest(_channelLastUsed, keepKey);
                if (victim == null)
                {
                    foreach (var key in _guildByChannel.Keys)
                    {
                        if (key != keepKey)
                        {
                            victim = key;
                            break;
                        }
                    }
                }
                if (victim == null)
                    break;
                string ignored;
                _guildByChannel.TryRemove(victim, out ignored);
                long ignoredStamp;
                _channelLastUsed.TryRemove(victim, out ignoredStamp);
            }
        }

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
                    {
                        byId[role.Identifier] = role;
                        if (byId.Count >= MaxCachedRoles) break;
                    }
                }
            }

            TrimGuilds(guildId);
            _rolesByGuild[guildId] = byId;

            if (channels != null)
            {
                foreach (var channel in channels)
                {
                    if (channel != null && !string.IsNullOrEmpty(channel.Identifier))
                    {
                        if (!_guildByChannel.ContainsKey(channel.Identifier))
                            TrimChannels(channel.Identifier);
                        _guildByChannel[channel.Identifier] = guildId;
                    }
                }
            }
        }

        public static string GetGuildId(string channelId)
        {
            if (string.IsNullOrEmpty(channelId))
                return null;

            string guildId;
            if (!_guildByChannel.TryGetValue(channelId, out guildId))
                return null;
            if (!_rolesByGuild.ContainsKey(guildId))
            {
                string ignored;
                _guildByChannel.TryRemove(channelId, out ignored);
                long ignoredStamp;
                _channelLastUsed.TryRemove(channelId, out ignoredStamp);
                return null;
            }
            Touch(_channelLastUsed, ref _channelClock, channelId);
            return guildId;
        }

        public static uint ResolveColor(string guildId, IEnumerable<string> roleIds)
        {
            if (string.IsNullOrWhiteSpace(guildId) || roleIds == null)
                return 0;

            Dictionary<string, Role> byId;
            if (!_rolesByGuild.TryGetValue(guildId, out byId))
                return 0;
            Touch(_guildLastUsed, ref _guildClock, guildId);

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
            _guildLastUsed.Clear();
            _channelLastUsed.Clear();
        }
    }
}
