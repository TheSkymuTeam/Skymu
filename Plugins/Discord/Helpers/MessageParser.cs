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

using Discord.Users;
using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Yggdrasil.Models;
using Yggdrasil.Enumerations;

namespace Discord.Helpers
{
    internal class MessageParser
    {
        private const int MaxCachedStickers = 64;
        private static readonly ConcurrentDictionary<string, byte[]> StickerCache = new ConcurrentDictionary<string, byte[]>();

        public static async Task<ConversationItem> ParseMessage(JsonNode message, bool isForwarded = false, CancellationToken cancellationToken = default)
        {
            if (message is null)
                return null;

            if (message["message_snapshots"] != null)
                return await ParseMessage(message["message_snapshots"][0]["message"], true, cancellationToken);

            int messageType = message["type"]?.GetValue<int>() ?? 0;
            string messageId = message["id"]?.GetValue<string>() ?? "0";
            string authorId = message["author"]?["id"]?.GetValue<string>() ?? "0";
            string content = HelperMethods.ReplaceIDWithName(
                message["mentions"] as JsonArray,
                message["content"]?.GetValue<string>() ?? string.Empty
            );
            DateTime timestamp = ParseTimestamp(message["timestamp"]?.GetValue<string>());
            uint roleColor = ResolveRoleColor(message, isForwarded);
            Attachment[] attachments = await ParseAttachments(message, cancellationToken).ConfigureAwait(false);
            Attachment[] stickers = await ParseStickers(message, cancellationToken).ConfigureAwait(false);
            Attachment[] media = new Attachment[stickers.Length + attachments.Length];
            Array.Copy(stickers, 0, media, 0, stickers.Length);
            Array.Copy(attachments, 0, media, stickers.Length, attachments.Length);
            foreach (Attachment attachment in media)
                attachment.MessageIdentifier = messageId;
            Message parent = ParseReply(message["referenced_message"]);
            User sender = UserStore.Get(authorId);
            var (displayName, username) = GetAuthorInfo(message);
            string avatarHash = message["author"]?["avatar"]?.GetValue<string>();
            if (sender is null)
            {
                sender = await UserStore.GetOrCreateWithAvatar(authorId, displayName, username, avatarHash);
            }
            else if (
                string.IsNullOrEmpty(sender.DisplayName) || string.IsNullOrEmpty(sender.Username)
            )
            {
                sender = await UserStore.GetOrCreateWithAvatar(authorId, displayName, username, avatarHash);
            }
            else if (!string.IsNullOrEmpty(avatarHash) && sender.AvatarHash != avatarHash)
            {
                sender = await UserStore.GetOrCreateWithAvatar(authorId, displayName, username, avatarHash);
            }

            if (!isForwarded && messageType == 3)
                return BuildCallNotice(message, messageId, sender, timestamp);
            if (!isForwarded && messageType == 46)
                return BuildPollClosedNotice(message, messageId, sender, timestamp);

            return new Message(messageId, sender, timestamp, content, media, parent, isForwarded, roleColor, ParseReactions(message), ParsePoll(message));
        }

        private static ConversationItem BuildCallNotice(JsonNode message, string messageId, User sender, DateTime timestamp)
        {
            bool isVideoCall = message["call"]?["is_video"]?.GetValue<bool>() ?? false;
            string endedRaw = message["call"]?["ended_timestamp"]?.GetValue<string>();
            if (!string.IsNullOrEmpty(endedRaw) && DateTime.TryParse(endedRaw, out DateTime ended))
            {
                TimeSpan duration = ended > timestamp ? ended - timestamp : TimeSpan.Zero;
                return new CallEndedNotice(sender, duration, isVideoCall, ended)
                {
                    Identifier = messageId,
                    Time = ended
                };
            }

            return new CallStartedNotice(sender, isVideoCall, timestamp)
            {
                Identifier = messageId,
                Time = timestamp
            };
        }


        private static uint ResolveRoleColor(JsonNode message, bool isForwarded)
        {
            if (isForwarded)
                return 0;

            string guildId = message["guild_id"]?.GetValue<string>()
                ?? GuildRoleStore.GetGuildId(message["channel_id"]?.GetValue<string>());
            var member = message["member"] as JsonObject;
            if (guildId == null || member == null || !(member["roles"] is JsonArray roleIds))
                return 0;

            var ids = new List<string>();
            foreach (var roleIdNode in roleIds)
            {
                string roleId = roleIdNode?.GetValue<string>();
                if (roleId != null)
                    ids.Add(roleId);
            }

            return GuildRoleStore.ResolveColor(guildId, ids);
        }

        public static Message ParseReply(JsonNode refMsg)
        {
            if (refMsg is null)
                return null;
            string replyContent = HelperMethods.ReplaceIDWithName(
                refMsg["mentions"] as JsonArray,
                refMsg["content"]?.GetValue<string>() ?? "[unavailable]"
            );
            var (displayName, username) = GetAuthorInfo(refMsg);
            string authorId = refMsg["author"]?["id"]?.GetValue<string>() ?? "0";
            string avatarHash = refMsg["author"]?["avatar"]?.GetValue<string>();
            User author = UserStore.GetOrCreate(authorId, displayName, username);
            if (!string.IsNullOrEmpty(avatarHash) && author.AvatarHash != avatarHash)
                author.AvatarHash = avatarHash;
            return new Message(
                refMsg["id"]?.GetValue<string>() ?? "0",
                author,
                ParseTimestamp(refMsg["timestamp"]?.GetValue<string>()),
                replyContent
            );
        }

        public static (string displayName, string username) GetAuthorInfo(JsonNode node)
        {
            var author = node?["author"];

            string displayName =
                author?["global_name"]?.GetValue<string>()
                ?? author?["username"]?.GetValue<string>()
                ?? "Anonymous";
            string username = author?["username"]?.GetValue<string>() ?? "Anonymous";

            return (displayName, username);
        }

        public static async Task<Attachment[]> ParseAttachments(JsonNode message, CancellationToken cancellationToken = default)
        {
            if (!(message?["attachments"] is JsonArray attachments) || attachments.Count == 0)
                return Array.Empty<Attachment>();

            var result = new List<Attachment>();
            foreach (JsonNode attachmentNode in attachments)
            {
                if (!(attachmentNode is JsonObject obj))
                    continue;

                string url = obj["url"]?.GetValue<string>() ?? obj["proxy_url"]?.GetValue<string>();
                if (string.IsNullOrWhiteSpace(url))
                    continue;

                string name = obj["filename"]?.GetValue<string>() ?? "discord-file";
                long.TryParse(obj["size"]?.ToString(), out long size);
                string contentType = obj["content_type"]?.GetValue<string>();

                if (!string.IsNullOrEmpty(contentType) && contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                {
                    byte[] data = await DownloadImageBytes(url, obj, cancellationToken).ConfigureAwait(false);
                    result.Add(new Attachment(data, name, url, AttachmentType.ThumbnailImage, size));
                }
                else
                {
                    result.Add(new Attachment(url, name, AttachmentType.File, size));
                }
            }

            return result.ToArray();
        }

        public static async Task<Attachment[]> ParseStickers(JsonNode message, CancellationToken cancellationToken = default)
        {
            JsonArray stickerItems = message?["sticker_items"] as JsonArray;
            JsonArray stickers = message?["stickers"] as JsonArray;
            if ((stickerItems == null || stickerItems.Count == 0) && (stickers == null || stickers.Count == 0))
                return Array.Empty<Attachment>();

            var result = new List<Attachment>();
            var seen = new HashSet<string>();
            await AddStickers(stickerItems, seen, result, cancellationToken).ConfigureAwait(false);
            await AddStickers(stickers, seen, result, cancellationToken).ConfigureAwait(false);
            return result.ToArray();
        }

        private static async Task AddStickers(
            JsonArray stickerNodes,
            HashSet<string> seen,
            List<Attachment> result,
            CancellationToken cancellationToken
        )
        {
            if (stickerNodes == null)
                return;

            foreach (JsonNode stickerNode in stickerNodes)
            {
                if (!(stickerNode is JsonObject obj))
                    continue;

                string stickerId = obj["id"]?.GetValue<string>();
                if (string.IsNullOrWhiteSpace(stickerId) || !seen.Add(stickerId))
                    continue;

                Attachment sticker = await CreateStickerAttachment(
                    stickerId, obj, cancellationToken).ConfigureAwait(false);
                if (sticker != null)
                    result.Add(sticker);
            }
        }

        private static async Task<Attachment> CreateStickerAttachment(
            string stickerId,
            JsonObject obj,
            CancellationToken cancellationToken
        )
        {
            foreach ((string url, string extension) in GetStickerSources(stickerId, obj))
            {
                byte[] data = await FetchSticker(url, extension, cancellationToken).ConfigureAwait(false);
                if (data == null || data.Length == 0)
                    continue;

                string name = obj["name"]?.GetValue<string>();
                if (string.IsNullOrWhiteSpace(name))
                    name = "sticker";
                if (!name.EndsWith("." + extension, StringComparison.OrdinalIgnoreCase))
                    name = name + "." + extension;

                return new Attachment(data, name, url, AttachmentType.ThumbnailImage, data.Length);
            }

            return null;
        }

        private static IEnumerable<(string Url, string Extension)> GetStickerSources(string stickerId, JsonObject obj)
        {
            int formatType = 1;
            if (obj["format_type"] != null)
                int.TryParse(obj["format_type"].ToString(), out formatType);

            yield return (
                "https://cdn.discordapp.com/stickers/" + stickerId + ".png?size=96",
                "png"
            );

            if (formatType == 4)
            {
                yield return (
                    "https://media.discordapp.net/stickers/" + stickerId + ".gif",
                    "gif"
                );
            }
        }

        private static bool IsSupportedStickerData(byte[] data, string extension)
        {
            if (data == null || data.Length < 8)
                return false;

            if (extension == "png")
            {
                return data[0] == 0x89
                    && data[1] == 0x50
                    && data[2] == 0x4E
                    && data[3] == 0x47
                    && data[4] == 0x0D
                    && data[5] == 0x0A
                    && data[6] == 0x1A
                    && data[7] == 0x0A;
            }

            return extension == "gif"
                && data[0] == (byte)'G'
                && data[1] == (byte)'I'
                && data[2] == (byte)'F'
                && (data[3] == (byte)'8' || data[3] == (byte)'9');
        }

        private static async Task<byte[]> FetchSticker(string url, string extension, CancellationToken cancellationToken)
        {
            byte[] cached;
            if (StickerCache.TryGetValue(url, out cached))
                return cached;

            byte[] data = await DownloadBytes(url, cancellationToken).ConfigureAwait(false);
            if (!IsSupportedStickerData(data, extension))
                return null;

            if (StickerCache.Count >= MaxCachedStickers)
                StickerCache.Clear();
            StickerCache[url] = data;
            return data;
        }

        private static async Task<byte[]> DownloadImageBytes(string originalUrl, JsonObject obj, CancellationToken cancellationToken)
        {
            int maxSize = 400;
            int? width = obj["width"]?.GetValue<int>();
            int? height = obj["height"]?.GetValue<int>();
            if (width.HasValue && height.HasValue)
            {
                if (width > height)
                {
                    height = (int)((float)height / width * maxSize);
                    width = maxSize;
                }
                else
                {
                    width = (int)((float)width / height * maxSize);
                    height = maxSize;
                }
            }

            string sizeParams = (width.HasValue && height.HasValue) ? $"&width={width}&height={height}" : string.Empty;
            string url = originalUrl.Replace("cdn.discordapp.com", "media.discordapp.net") + $"&=&format=png{sizeParams}";

            return await DownloadBytes(url, cancellationToken).ConfigureAwait(false);
        }

        private static async Task<byte[]> DownloadBytes(string url, CancellationToken cancellationToken)
        {
            try
            {
                using (var response = await Core.Client.InternalHttpClient.GetAsync(
                    url, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    using (var stream = await response.Content.ReadAsStreamAsync())
                    using (var ms = new MemoryStream())
                    {
                        byte[] buffer = ArrayPool<byte>.Shared.Rent(81920);
                        try
                        {
                            int read;
                            while ((read = await stream.ReadAsync(
                                buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false)) > 0)
                            {
                                ms.Write(buffer, 0, read);
                            }
                            return ms.ToArray();
                        }
                        finally
                        {
                            ArrayPool<byte>.Shared.Return(buffer);
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                return null;
            }
        }

        public static Poll ParsePoll(JsonNode message)
        {
            if (!(message?["poll"] is JsonObject pollObj)) return null;
            var poll = new Poll();
            poll.Question = pollObj["question"]?["text"]?.GetValue<string>();
            poll.AllowMultiselect = pollObj["allow_multiselect"]?.GetValue<bool>() ?? false;
            var results = pollObj["results"] as JsonObject;
            poll.IsClosed = results?["is_finalized"]?.GetValue<bool>() ?? false;
            if (!poll.IsClosed)
            {
                string expiry = pollObj["expiry"]?.GetValue<string>();
                if (!string.IsNullOrEmpty(expiry) && DateTime.TryParse(expiry, out DateTime exp) && exp <= DateTime.UtcNow)
                    poll.IsClosed = true;
            }
            var counts = new Dictionary<int, (int count, bool me)>();
            if (results?["answer_counts"] is JsonArray answerCounts)
            {
                foreach (JsonNode n in answerCounts)
                {
                    if (!(n is JsonObject o)) continue;
                    int id = o["id"]?.GetValue<int>() ?? 0;
                    int count = o["count"]?.GetValue<int>() ?? 0;
                    bool me = o["me_voted"]?.GetValue<bool>() ?? false;
                    counts[id] = (count, me);
                }
            }
            if (pollObj["answers"] is JsonArray answers)
            {
                foreach (JsonNode n in answers)
                {
                    if (!(n is JsonObject o)) continue;
                    int id = o["answer_id"]?.GetValue<int>() ?? 0;
                    string text = o["poll_media"]?["text"]?.GetValue<string>();
                    counts.TryGetValue(id, out var c);
                    poll.Answers.Add(new PollAnswer { Id = id, Text = text, Votes = c.count, MeVoted = c.me });
                }
            }
            return poll;
        }

        private static ConversationItem BuildPollClosedNotice(JsonNode message, string messageId, User sender, DateTime timestamp)
        {
            string pollName = null;
            string winner = null;
            int pct = 0;
            Poll poll = ParsePoll(message);
            if (poll != null)
            {
                pollName = poll.Question;
                int total = 0;
                foreach (var a in poll.Answers) total += a.Votes;
                PollAnswer best = null;
                foreach (var a in poll.Answers) { if (best == null || a.Votes > best.Votes) best = a; }
                if (best != null)
                {
                    winner = best.Text;
                    pct = total > 0 ? (int)Math.Round(best.Votes * 100.0 / total) : 0;
                }
            }
            if (string.IsNullOrEmpty(pollName))
                pollName = message["content"]?.GetValue<string>();
            return new PollClosedNotice(sender, pollName, winner, pct, timestamp) { Identifier = messageId, Time = timestamp };
        }

        public static ObservableCollection<MessageReaction> ParseReactions(JsonNode message)
        {
            var result = new ObservableCollection<MessageReaction>();
            if (!(message?["reactions"] is JsonArray reactions) || reactions.Count == 0)
                return result;
            foreach (JsonNode reactionNode in reactions)
            {
                if (!(reactionNode is JsonObject obj))
                    continue;
                JsonObject emoji = obj["emoji"] as JsonObject;
                string name = emoji?["name"]?.GetValue<string>();
                string id = emoji?["id"]?.GetValue<string>();
                int count = 0;
                int.TryParse(obj["count"]?.ToString(), out count);
                bool me = obj["me"]?.GetValue<bool>() ?? false;
                bool isCustom = !string.IsNullOrEmpty(id);
                if (string.IsNullOrEmpty(name) && string.IsNullOrEmpty(id))
                    continue;
                result.Add(new MessageReaction
                {
                    Emoji = name,
                    EmojiName = name,
                    EmojiId = id,
                    IsCustom = isCustom,
                    Count = count,
                    Me = me
                });
            }
            return result;
        }

        public static DateTime ParseTimestamp(string ts) =>
            DateTime.TryParse(ts, out var dt) ? dt : DateTime.UtcNow;
    }
}
