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

using Discord.Helpers;
using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Yggdrasil.Models;

namespace Discord.Users
{
    internal static class UserStore
    {
        private const int MaxCachedUsers = 1000;

        private static readonly ConcurrentDictionary<string, User> _users = new ConcurrentDictionary<string, User>();
        private static readonly ConcurrentDictionary<string, long> _lastUsed =
            new ConcurrentDictionary<string, long>(System.StringComparer.Ordinal);
        private static long _clock;

        private static void Touch(string key)
        {
            if (key != null)
                _lastUsed[key] = Interlocked.Increment(ref _clock);
        }

        private static void Trim(string keepKey)
        {
            Touch(keepKey);
            while (_users.Count > MaxCachedUsers)
            {
                string victim = null;
                long oldest = long.MaxValue;
                foreach (var pair in _lastUsed)
                {
                    if (pair.Key == keepKey || pair.Value >= oldest)
                        continue;
                    victim = pair.Key;
                    oldest = pair.Value;
                }
                if (victim == null)
                {
                    foreach (var key in _users.Keys)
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
                User ignored;
                _users.TryRemove(victim, out ignored);
                long ignoredStamp;
                _lastUsed.TryRemove(victim, out ignoredStamp);
            }
        }

        public static Task<User> GetOrCreateWithAvatar(string userId, string displayName, string username, string avatarHash = null)
        {
            var user = GetOrCreate(userId, displayName, username);

            if (!string.IsNullOrEmpty(avatarHash) && user.AvatarHash != avatarHash)
                user.AvatarHash = avatarHash;

            return Task.FromResult(user);
        }

        public static User GetOrCreate(string userId, string displayName, string username)
        {
            var user = _users.GetOrAdd(userId, _ => new User(displayName, username, userId));
            Trim(userId);

            if (string.IsNullOrEmpty(user.DisplayName) && !string.IsNullOrEmpty(displayName))
                user.DisplayName = displayName;
            if (string.IsNullOrEmpty(user.Username) && !string.IsNullOrEmpty(username))
                user.Username = username;

            return user;
        }

        public static User Get(string userId)
        {
            if (!_users.TryGetValue(userId, out var u))
                return null;
            Touch(userId);
            return u;
        }

        public static User FindByUsername(string username)
        {
            if (string.IsNullOrWhiteSpace(username))
                return null;

            foreach (var pair in _users)
            {
                if (string.Equals(pair.Value.Username, username, StringComparison.OrdinalIgnoreCase))
                {
                    Touch(pair.Key);
                    return pair.Value;
                }
            }
            return null;
        }

        public static void Clear()
        {
            _users.Clear();
            _lastUsed.Clear();
        }

        public static void UpdatePresence(string userId, string status, string customStatus = null)
        {
            var user = _users.GetOrAdd(userId, _ => new User(null, null, userId));
            Trim(userId);
            user.ConnectionStatus = HelperMethods.MapStatus(status);
            user.Status = customStatus;
        }
    }
}
