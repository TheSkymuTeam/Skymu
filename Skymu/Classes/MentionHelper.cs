/*==========================================================*/
// Copyright c The Skymu Team and other contributors.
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
using System.Linq;
using System.Text;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Skymu.Helpers
{
    public static class MentionHelper
    {
        public const int MaxSuggestions = 8;

        public static bool ConversationSupportsMentions(Conversation conversation)
        {
            return conversation is Group || conversation is DirectMessage;
        }

        public static IReadOnlyList<User> GetConversationUsers(Conversation conversation)
        {
            if (conversation is Group group)
                return group.Members ?? Array.Empty<User>();

            if (conversation is DirectMessage dm)
                return dm.Partner != null ? new[] { dm.Partner } : Array.Empty<User>();

            return Array.Empty<User>();
        }

        public static bool TryGetActiveMention(string text, int caretIndex, out int atIndex, out string query)
        {
            atIndex = -1;
            query = string.Empty;

            if (string.IsNullOrEmpty(text))
                return false;

            if (caretIndex < 0)
                caretIndex = 0;
            if (caretIndex > text.Length)
                caretIndex = text.Length;

            int i = caretIndex - 1;
            while (i >= 0)
            {
                char c = text[i];
                if (c == '@')
                    break;
                if (char.IsWhiteSpace(c) || c == '@')
                    return false;
                i--;
            }

            if (i < 0)
                return false;

            if (i > 0 && !char.IsWhiteSpace(text[i - 1]))
                return false;

            string candidate = text.Substring(i + 1, caretIndex - (i + 1));
            if (candidate.IndexOfAny(new[] { ' ', '\t', '\r', '\n' }) >= 0)
                return false;

            atIndex = i;
            query = candidate;
            return true;
        }

        public static List<User> FindMatches(string query, IEnumerable<User> users, int max = MaxSuggestions)
        {
            if (users == null)
                return new List<User>();

            string q = (query ?? string.Empty).Trim().ToLowerInvariant();

            var scored = new List<(User user, int score)>();
            foreach (User user in users)
            {
                if (user == null)
                    continue;

                int score = Score(q, user);
                if (score < 0)
                    continue;

                scored.Add((user, score));
            }

            return scored
                .OrderByDescending(s => s.score)
                .ThenBy(s => (s.user.DisplayName ?? string.Empty).ToLowerInvariant())
                .ThenBy(s => (s.user.Username ?? string.Empty).ToLowerInvariant())
                .Take(max)
                .Select(s => s.user)
                .ToList();
        }

        private static int Score(string q, User user)
        {
            string displayName = (user.DisplayName ?? string.Empty).ToLowerInvariant();
            string username = (user.Username ?? string.Empty).ToLowerInvariant();

            if (q.Length == 0)
                return 1;

            int best = -1;
            best = Math.Max(best, FieldScore(q, username));
            best = Math.Max(best, FieldScore(q, displayName));
            return best;
        }

        private static int FieldScore(string q, string field)
        {
            if (string.IsNullOrEmpty(field))
                return -1;

            if (field == q)
                return 100;

            if (field.StartsWith(q, StringComparison.Ordinal))
                return 80 - Math.Min(19, field.Length - q.Length);

            int wordIdx = IndexOfWordStart(field, q);
            if (wordIdx >= 0)
                return 60 - Math.Min(19, wordIdx);

            int idx = field.IndexOf(q, StringComparison.Ordinal);
            if (idx >= 0)
                return 40 - Math.Min(19, idx);

            if (IsSubsequence(q, field))
                return 10;

            return -1;
        }

        private static int IndexOfWordStart(string field, string q)
        {
            for (int i = 1; i < field.Length; i++)
            {
                if (!IsWordBoundary(field[i - 1]))
                    continue;

                if (i + q.Length <= field.Length &&
                    string.CompareOrdinal(field, i, q, 0, q.Length) == 0)
                    return i;
            }
            return -1;
        }

        private static bool IsWordBoundary(char c)
        {
            return char.IsWhiteSpace(c) || c == '_' || c == '-' || c == '.';
        }

        private static bool IsSubsequence(string q, string field)
        {
            if (q.Length == 0)
                return true;

            int qi = 0;
            for (int i = 0; i < field.Length && qi < q.Length; i++)
            {
                if (field[i] == q[qi])
                    qi++;
            }
            return qi == q.Length;
        }

        public static string MentionToken(User user)
        {
            if (user == null)
                return string.Empty;

            string name = !string.IsNullOrWhiteSpace(user.Username) ? user.Username : (user.DisplayName ?? string.Empty);
            return "@" + name;
        }

        public static string MentionTokenForDisplay(User user)
        {
            return user == null ? string.Empty : "@" + (user.DisplayName ?? user.Username ?? string.Empty);
        }

        public static ClickableConfiguration GetUserClickableConfiguration(IEnumerable<ClickableConfiguration> configurations)
        {
            if (configurations == null)
                return null;

            var userConfigs = configurations.Where(c => c != null && c.Type == ClickableItemType.User).ToList();
            if (userConfigs.Count == 0)
                return null;

            return userConfigs.FirstOrDefault(c => c.DelimiterLeft == "<@")
                ?? userConfigs.FirstOrDefault(c => c.DelimiterLeft == "<@!")
                ?? userConfigs.FirstOrDefault();
        }

        public static string BuildClickable(ClickableConfiguration config, string userId)
        {
            string left = config?.DelimiterLeft ?? string.Empty;
            string right = config?.DelimiterRight ?? string.Empty;
            return left + (userId ?? string.Empty) + right;
        }

        public static string ApplyMentionClickables(
            string message,
            Conversation conversation,
            IEnumerable<ClickableConfiguration> configurations,
            IEnumerable<(string token, User user)> recordedMentions)
        {
            if (string.IsNullOrEmpty(message))
                return message;

            ClickableConfiguration config = GetUserClickableConfiguration(configurations);
            if (config == null)
                return message;

            var users = GetConversationUsers(conversation);

            var knownTokens = new List<(string token, string userId)>();

            if (recordedMentions != null)
            {
                foreach (var (token, user) in recordedMentions)
                {
                    if (string.IsNullOrEmpty(token) || user == null || string.IsNullOrEmpty(user.Identifier))
                        continue;
                    knownTokens.Add((token, user.Identifier));
                }
            }

            var result = new StringBuilder(message);

            var tokens = knownTokens
                .Select(k => k.token)
                .Distinct(StringComparer.Ordinal)
                .OrderByDescending(t => t.Length)
                .ToList();

            foreach (string token in tokens)
            {
                string userId = knownTokens.First(k => string.Equals(k.token, token, StringComparison.Ordinal)).userId;
                string replacement = BuildClickable(config, userId);
                ReplaceToken(result, token, replacement);
            }

            string current = result.ToString();
            var scanned = ScanMentionTokens(current, users);
            result = new StringBuilder(current);
            foreach (var (token, user) in scanned.OrderByDescending(s => s.token.Length))
            {
                if (knownTokens.Any(k => string.Equals(k.token, token, StringComparison.Ordinal)))
                    continue;

                string replacement = BuildClickable(config, user.Identifier);
                ReplaceToken(result, token, replacement);
            }

            return result.ToString();
        }

        private static void ReplaceToken(StringBuilder sb, string token, string replacement)
        {
            if (string.IsNullOrEmpty(token))
                return;

            string current = sb.ToString();
            int idx = 0;
            while (true)
            {
                int found = current.IndexOf(token, idx, StringComparison.Ordinal);
                if (found < 0)
                    break;

                bool leftOk = found == 0 || char.IsWhiteSpace(current[found - 1]);
                int after = found + token.Length;
                bool rightOk = after >= current.Length || char.IsWhiteSpace(current[after]) || current[after] == '<';

                if (leftOk && rightOk)
                {
                    current = current.Substring(0, found) + replacement + current.Substring(after);
                    idx = found + replacement.Length;
                }
                else
                {
                    idx = after;
                }
            }

            sb.Clear();
            sb.Append(current);
        }

        private static List<(string token, User user)> ScanMentionTokens(string message, IEnumerable<User> users)
        {
            var found = new List<(string token, User user)>();
            var userList = users?.Where(u => u != null).ToList() ?? new List<User>();
            if (userList.Count == 0)
                return found;

            int i = 0;
            while (i < message.Length)
            {
                int at = message.IndexOf('@', i);
                if (at < 0)
                    break;

                bool leftOk = at == 0 || char.IsWhiteSpace(message[at - 1]);
                if (!leftOk)
                {
                    i = at + 1;
                    continue;
                }

                int end = at + 1;
                while (end < message.Length && !char.IsWhiteSpace(message[end]))
                    end++;

                string token = message.Substring(at, end - at);
                string name = token.Substring(1);

                if (name.Length > 0)
                {
                    User match = MatchUserByName(name, userList);
                    if (match != null && !string.IsNullOrEmpty(match.Identifier))
                        found.Add((token, match));
                }

                i = end;
            }

            return found;
        }

        public static User MatchUserByName(string name, IEnumerable<User> users)
        {
            if (string.IsNullOrEmpty(name) || users == null)
                return null;

            var list = users.Where(u => u != null).ToList();

            User exact = list.FirstOrDefault(u =>
                string.Equals(u.Username, name, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(u.DisplayName, name, StringComparison.OrdinalIgnoreCase));
            if (exact != null)
                return exact;

            return list.FirstOrDefault(u =>
                (u.Username != null && u.Username.StartsWith(name, StringComparison.OrdinalIgnoreCase)) ||
                (u.DisplayName != null && u.DisplayName.StartsWith(name, StringComparison.OrdinalIgnoreCase)));
        }
    }
}

