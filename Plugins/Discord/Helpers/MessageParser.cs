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

using Discord.Users;
using System;
using System.Buffers;
using System.Collections.Generic;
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
        public static async Task<Message> ParseMessage(JsonNode message, bool isForwarded = false, CancellationToken cancellationToken = default)
        {
            if (message is null)
                return null;

            if (message["message_snapshots"] != null)
                return await ParseMessage(message["message_snapshots"][0]["message"], true, cancellationToken);

            string messageId = message["id"]?.GetValue<string>() ?? "0";
            string authorId = message["author"]?["id"]?.GetValue<string>() ?? "0";
            string content = HelperMethods.ReplaceIDWithName(
                message["mentions"] as JsonArray,
                message["content"]?.GetValue<string>() ?? string.Empty
            );
            DateTime timestamp = ParseTimestamp(message["timestamp"]?.GetValue<string>());
            uint roleColor = ResolveRoleColor(message, isForwarded);
            Attachment[] media = await ParseAttachments(message, cancellationToken).ConfigureAwait(false);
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

            return new Message(messageId, sender, timestamp, content, media, parent, isForwarded, roleColor);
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

        public static DateTime ParseTimestamp(string ts) =>
            DateTime.TryParse(ts, out var dt) ? dt : DateTime.UtcNow;
    }
}
