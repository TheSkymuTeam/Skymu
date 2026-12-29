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

// This is a very early implementation of the Websockets.
// This was made with the help of the documentation from discord.sex
// Without them, I never would've gotten the right implementation of it.

// Copied from an older Naticord commit that was more finished than before.
// This is done by, and with permission from, the original creator (patricktbp).

#pragma warning disable 4014

using Discord.Helpers;
using Discord.Networking.Managers;
using Discord.Users;
using ICSharpCode.SharpZipLib.Zip.Compression;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.WebSockets;
using System.Security.Authentication;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Yggdrasil.Bottles;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;
using managed_ws = System.Net.WebSockets.Managed;

namespace Discord.Networking
{
    class WebSocket
    {
        public WebSocketState State => WSClient?.State ?? WebSocketState.None;
        private const SslProtocols Tls12 = SslProtocols.Tls12;

        // Discord's WebSocket / Gateway URL
        private string gatewayUrl;

        // The Discord token used by the user
        private string DscToken;

        // Used in functions outside of WebSocket.cs to see if we can parse the data right now or not. (Changed to event OmegaAOL)
        internal event EventHandler Ready;
        internal event EventHandler Disposed;
        internal Task ShutdownTask => _shutdownTcs.Task;

        internal JsonArray PrivateChannels { get; private set; } = new JsonArray();

        internal Dictionary<string, string> ReadStates { get; private set; } = new Dictionary<string, string>(StringComparer.Ordinal);

        internal bool IsUnread(string channelId, string lastMessageId)
        {
            if (channelId == null || lastMessageId == null)
                return false;
            if (!ReadStates.TryGetValue(channelId, out string lastRead))
                return false;
            if (lastRead == null)
                return true;
            if (!ulong.TryParse(lastMessageId, out ulong last) || !ulong.TryParse(lastRead, out ulong read))
                return false;
            return last > read;
        }

        internal void MarkRead(string channelId, string lastMessageId)
        {
            if (string.IsNullOrEmpty(channelId))
                return;
            ReadStates[channelId] = lastMessageId;
        }

        internal string GetLastReadId(string channelId)
        {
            if (channelId == null)
                return null;
            return ReadStates.TryGetValue(channelId, out string lastRead) ? lastRead : null;
        }

        internal int GetPrivateChannelType(string channelId)
        {
            if (string.IsNullOrEmpty(channelId))
                return -1;

            foreach (var node in PrivateChannels.OfType<JsonObject>())
            {
                if (node["id"]?.GetValue<string>() == channelId)
                    return node["type"]?.GetValue<int>() ?? -1;
            }
            return -1;
        }

        internal static Dictionary<string, string> ParseReadStates(JsonNode ready)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            JsonNode node = ready?["read_state"];
            if (node is JsonObject wrapped)
                node = wrapped["entries"] ?? ready?["read_states"];
            if (node == null)
                node = ready?["read_states"];

            if (node is JsonArray entries)
            {
                foreach (var entry in entries.OfType<JsonObject>())
                {
                    try
                    {
                        string id = entry["id"]?.GetValue<string>();
                        string last = entry["last_message_id"]?.GetValue<string>();
                        if (!string.IsNullOrEmpty(id))
                            map[id] = last;
                    }
                    catch { }
                }
            }
            return map;
        }
        internal JsonArray Guilds { get; private set; } = new JsonArray();

        // Used for sending the first payload required
        private string identifyPayloadJson;

        // Used for the heartbeat payloads
        private readonly string heartbeatPayloadJson = JsonSerializer.Serialize(new { op = 1, d = (object)null });
        private Task heartbeatTask;
        private CancellationTokenSource heartbeatCts;

        // The interval Discord sends back to us from WebSocket
        private int heartbeatInterval;

        public managed_ws.ClientWebSocket WSClient { get; private set; }
        private readonly Core _core;

        // Reusable buffers for memory efficiency
        private readonly byte[] _receiveBuffer = new byte[8192];
        private readonly ArraySegment<byte> _heartbeatBuffer;
        private readonly ArraySegment<byte> _identifyBuffer;

        private CancellationTokenSource _receiveCts;
        private readonly CancellationTokenSource _shutdownCts = new CancellationTokenSource();
        private readonly TaskCompletionSource<bool> _shutdownTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        private volatile bool _isShutdown;

        private CancellationToken ShutdownToken => _isShutdown ? new CancellationToken(true) : _shutdownCts.Token;

        private void UnsubscribeAll()
        {
            Ready = null;
            Disposed = null;
            IncomingCall = null;
            VoiceServerUpdateCompleted = null;
            MessageReceived = null;
        }

        private void TrackMessageTask(Task task)
        {
            lock (_parseTaskGate)
            {
                _parseTasks.RemoveWhere(t => t.IsCompleted);
                _parseTasks.Add(task);
            }
            _ = task.ContinueWith(t =>
            {
                var ignored = t.Exception;
                lock (_parseTaskGate)
                    _parseTasks.Remove(t);
            }, TaskScheduler.Default);
        }

        // Some portions originally ported from DiscordDAVECalling - omega
        public class VoiceServerUpdateEventArgs : EventArgs
        {
            public string UserId;
            public string SessionId;
            public string VoiceToken;
            public string VoiceEndpoint;

            public VoiceServerUpdateEventArgs(string userId, string sessionId, string token, string endpoint)
            {
                UserId = userId;
                SessionId = sessionId;
                VoiceToken = token;
                VoiceEndpoint = endpoint;
            }
        }
        public event EventHandler<JsonNode> IncomingCall;
        private VoiceServerUpdateEventArgs voice_details;

        public event EventHandler<VoiceServerUpdateEventArgs> VoiceServerUpdateCompleted;

        // Event for new messages
        public event EventHandler<HelperClasses.DiscordMessageReceivedEventArgs> MessageReceived;
        // Event for new guilds
        public event EventHandler<JsonNode> GuildCreated;
        // Provides a method for asynchronous background processing of messages, makes the app smoother.
        private readonly Channel<HelperClasses.DiscordMessageReceivedEventArgs> _messageQueue =
    Channel.CreateBounded<HelperClasses.DiscordMessageReceivedEventArgs>(
        new BoundedChannelOptions(256) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true }
    );
        private readonly object _parseTaskGate = new object();
        private readonly HashSet<Task> _parseTasks = new HashSet<Task>();

        public WebSocket(string token, Core core)
        {
            _core = core;
            DscToken = token;
            var config = new ConfigManager();

            gatewayUrl = "wss://gateway.discord.gg/?encoding=json&v=9&compress=zlib-stream"; // omega add compression
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;

            identifyPayloadJson = JsonSerializer.Serialize(new
            {
                op = 2,
                d = new
                {
                    token = token,
                    properties = new
                    {
                        os = config.OperatingSystem,
                        browser = config.BrowserName,
                        device = string.Empty,
                        system_locale = config.SystemLocale,
                        has_client_mods = config.HasClientMods,
                        browser_user_agent = config.BrowserUA,
                        browser_version = config.BrowserVer,
                        os_version = config.OSVersion,
                        referrer = config.DCReferrer,
                        referring_domain = config.DCReferringDomain,
                        referrer_current = config.DCReferringCurrent,
                        referring_domain_current = config.DCReferringCurrentDomain,
                        release_channel = config.DCClientState,
                        client_event_source = config.DCClientEvtSrc,
                        client_launch_id = config.ClientLaunchId,
                        is_fast_connect = true
                    }
                },
                client_state = new { guild_versions = new { } }
            });

            // Trace.WriteLine($"The generated payload is: {identifyPayloadJson}");

            _heartbeatBuffer = new ArraySegment<byte>(Encoding.UTF8.GetBytes(heartbeatPayloadJson));
            _identifyBuffer = new ArraySegment<byte>(Encoding.UTF8.GetBytes(identifyPayloadJson));
            identifyPayloadJson = null;

            _ = ConnectAsync();
            StartMessageProcessor();
        }

        public async Task ConnectAsync()
        {
            await InitWS().ConfigureAwait(false);
        }

        private async Task InitWS()
        {
            var token = ShutdownToken;
            token.ThrowIfCancellationRequested();
            DisposeSocket();
            WSClient = new managed_ws.ClientWebSocket();
            _inflater = new Inflater();
            var uri = new Uri(gatewayUrl);
            try
            {
                await WSClient.ConnectAsync(uri, token).ConfigureAwait(false);
                await SendPayload().ConfigureAwait(false);
            }
            catch
            {
                DisposeSocket();
                throw;
            }

            _receiveCts = CancellationTokenSource.CreateLinkedTokenSource(token);
            _ = Task.Run(() => ReceiveLoop(_receiveCts.Token));
        }

        internal async Task SendPayload(string payload = null)
        {
            if (WSClient?.State != WebSocketState.Open) return;

            if (payload is null)
            {
                await WSClient.SendAsync(_identifyBuffer, WebSocketMessageType.Text, true, ShutdownToken);
                return;
            }

            var byteCount = Encoding.UTF8.GetByteCount(payload);
            byte[] buffer = ArrayPool<byte>.Shared.Rent(byteCount);

            try
            {
                int bytesWritten = Encoding.UTF8.GetBytes(payload, 0, payload.Length, buffer, 0);
                await WSClient.SendAsync(new ArraySegment<byte>(buffer, 0, bytesWritten), WebSocketMessageType.Text, true, ShutdownToken);
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        private async Task ReceiveLoop(CancellationToken cancellationToken)
        {
            using (var ms = new MemoryStream())
            {
                try
                {
                    while (WSClient != null && WSClient.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
                    {
                        var result = await WSClient.ReceiveAsync(new ArraySegment<byte>(_receiveBuffer), cancellationToken);
                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            Trace.WriteLine($"Server closed connection: {result.CloseStatus}");
                            int closeCode = (int)(result.CloseStatus ?? WebSocketCloseStatus.NormalClosure);
                            if (closeCode == 4006)
                            {
                                _core?.ShowDialog(new DialogBottle(
                                    DialogType.Warning,
                                    "You have been logged in on another device."));
                                WebSocketManager.Disconnect();
                                return;
                            }
                            if (closeCode == 4004 || closeCode == 4014)
                            {
                                WebSocketManager.Disconnect();
                                return;
                            }
                            await ReconnectWithDelay(1).ConfigureAwait(false);
                            return;
                        }

                        if (result.Count > 0)
                        {
                            ms.Write(_receiveBuffer, 0, result.Count);
                        }

                        if (result.EndOfMessage)
                        {
                            string message = DecodeZStream(ms.ToArray());
                            ms.SetLength(0);
                            if (message != null)
                                await HandleMessage(message).ConfigureAwait(false);
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    // Expected during shutdown
                }
                catch (WebSocketException ex)
                {
                    Trace.WriteLine($"WebSocket error: {ex.Message}");
                    if (!cancellationToken.IsCancellationRequested)
                        await ReconnectWithDelay().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    Trace.WriteLine($"WebSocket error: {ex.Message}");
                    if (!cancellationToken.IsCancellationRequested)
                        await ReconnectWithDelay().ConfigureAwait(false);
                }
            }
        }

        private Inflater _inflater;

        public string DecodeZStream(byte[] data)
        {

            if (_inflater == null || !EndsWithFlushSuffix(data)) return null;

            _inflater.SetInput(data);
            using (var output = new MemoryStream())
            {
                int read;
                while ((read = _inflater.Inflate(_receiveBuffer)) > 0)
                    output.Write(_receiveBuffer, 0, read);
                return Encoding.UTF8.GetString(output.ToArray());
            }
        }

        private bool EndsWithFlushSuffix(byte[] data)
        {
            if (data.Length < 4) return false;
            return data[data.Length - 4] == 0x00 && data[data.Length - 3] == 0x00 &&
                   data[data.Length - 2] == 0xFF && data[data.Length - 1] == 0xFF;
        }

        private void HandleVoiceStateUpdate(JsonNode data)
        {
            if (data is null) return;
            voice_details = new VoiceServerUpdateEventArgs(string.Empty, string.Empty, string.Empty, string.Empty);
            voice_details.UserId = data["user_id"]?.GetValue<string>();
            voice_details.SessionId = data["session_id"]?.GetValue<string>();
        }

        private void HandleVoiceServerUpdate(JsonNode data)
        {
            if (data is null) return;
            voice_details.VoiceToken = data["token"]?.GetValue<string>();
            voice_details.VoiceEndpoint = data["endpoint"]?.GetValue<string>();
            VoiceServerUpdateCompleted?.Invoke(this, voice_details);
        }

        private void HandleCallUpdate(JsonNode data)
        {
            if (data is null) return;
            IncomingCall?.Invoke(this, data);
        }


        private async Task HandleMessage(string data)
        {
            try
            {
                //Trace.WriteLine("[WS-RESPONSE] " + data);
                var json = JsonNode.Parse(data);
                int opCode = json["op"]?.GetValue<int>() ?? -1;

                switch (opCode)
                {
                    case 0:
                        string eventType = json["t"]?.GetValue<string>() ?? string.Empty;

                        switch (eventType)
                        {
                            case "READY":
                                // Only uncomment this if you need to debug the READY event from Discord.
                                // Trace.WriteLine(json["d"]?.ToJsonString());
                                StatusManager.HandleUserStatus(json["d"]);

                                var readyData = json["d"];

                                PrivateChannels = readyData?["private_channels"]?.DeepClone() as JsonArray ?? new JsonArray();
                                ReadStates = ParseReadStates(readyData);
                                Guilds = readyData?["guilds"]?.DeepClone() as JsonArray ?? new JsonArray();
                                Ready?.Invoke(this, EventArgs.Empty);
                                break;
                            case "READY_SUPPLEMENTAL":
                                Trace.WriteLine($"[WebSocket] READY_SUPPLEMENTAL received: {json["d"]?.ToJsonString()}");
                                break;
                            case "MESSAGE_CREATE":
                                TrackMessageTask(HandleMessageCreate(json["d"]?.DeepClone(), ShutdownToken));
                                break;
                            case "MESSAGE_UPDATE":
                                TrackMessageTask(HandleMessageUpdate(json["d"]?.DeepClone(), ShutdownToken));
                                break;
                            case "MESSAGE_DELETE":
                                await HandleMessageDelete(json["d"]).ConfigureAwait(false);
                                break;
                            case "MESSAGE_DELETE_BULK":
                                await HandleMessageDeleteBulk(json["d"]).ConfigureAwait(false);
                                break;
                            case "MESSAGE_REACTION_ADD":
                                HandleMessageReaction(json["d"], MessageEventType.ReactionAdd);
                                break;
                            case "MESSAGE_REACTION_REMOVE":
                                HandleMessageReaction(json["d"], MessageEventType.ReactionRemove);
                                break;
                            case "TYPING_START":
                                HandleTypingEvent(json["d"]);
                                break;
                            case "USER_SETTINGS_UPDATE":
                                Trace.WriteLine($"[WebSocket] USER_SETTINGS_UPDATE received: {json["d"]?.ToJsonString()}");
                                break;
                            case "PRESENCE_UPDATE":
                                StatusManager.HandleUserStatus(json["d"]);
                                break;
                            case "VOICE_STATE_UPDATE":
                                HandleVoiceStateUpdate(json["d"]);
                                break;
                            case "VOICE_SERVER_UPDATE":
                                HandleVoiceServerUpdate(json["d"]);
                                break;
                            case "CALL_UPDATE":
                                HandleCallUpdate(json["d"]);
                                break;
                        }
                        break;

                    case 10: // Hello from the gateway (Op 10)
                        heartbeatInterval = json["d"]?["heartbeat_interval"]?.GetValue<int>() ?? 41250;
                        StartHeartbeat();
                        break;

                    default:
                        break;
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"Error processing message: {ex.Message}");
            }
        }

        private async Task HandleMessageCreate(JsonNode messageData, CancellationToken cancellationToken)
        {
            if (messageData is null) return;

            ConversationItem messageItem = null;
            try
            {
                messageItem = await MessageParser.ParseMessage(messageData, cancellationToken: cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { return; }
            if (messageItem is null || cancellationToken.IsCancellationRequested) return;

            string channelId = messageData["channel_id"]?.GetValue<string>() ?? "0";

            var args = new HelperClasses.DiscordMessageReceivedEventArgs
            {
                EventType = MessageEventType.Create,
                ChannelId = channelId,
                Identifier = messageItem.Identifier,
                Sender = GetItemSender(messageItem),
                Timestamp = messageItem.Time,
                Text = (messageItem as Message)?.Text,
                Attachments = (messageItem as Message)?.Attachments,
                ParentMessage = (messageItem as Message)?.ParentMessage,
                RoleColor = (messageItem as Message)?.RoleColor ?? 0,
                Item = messageItem
            };

            _messageQueue.Writer.TryWrite(args);
        }

        private async Task HandleMessageUpdate(JsonNode messageData, CancellationToken cancellationToken)
        {
            if (messageData is null) return;
            ConversationItem messageItem = null;
            try
            {
                messageItem = await MessageParser.ParseMessage(messageData, cancellationToken: cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { return; }
            if (messageItem is null || cancellationToken.IsCancellationRequested) return;
            string channelId = messageData["channel_id"]?.GetValue<string>() ?? "0";
            var args = new HelperClasses.DiscordMessageReceivedEventArgs
            {
                EventType = MessageEventType.Update,
                ChannelId = channelId,
                Identifier = messageItem.Identifier,
                Sender = GetItemSender(messageItem),
                Timestamp = messageItem.Time,
                Text = (messageItem as Message)?.Text,
                Attachments = (messageItem as Message)?.Attachments,
                ParentMessage = (messageItem as Message)?.ParentMessage,
                RoleColor = (messageItem as Message)?.RoleColor ?? 0,
                Item = messageItem
            };
            _messageQueue.Writer.TryWrite(args);
        }

        private static User GetItemSender(ConversationItem item)
        {
            if (item is Message message)
                return message.Author;
            if (item is CallStartedNotice started)
                return started.StartedBy;
            if (item is CallEndedNotice ended)
                return ended.StartedBy;
            return null;
        }

        private Task HandleMessageDelete(JsonNode data) // omega
        {
            var messageId = data?["id"]?.GetValue<string>();
            var channelId = data?["channel_id"]?.GetValue<string>();

            if (messageId is null || channelId is null)
                return Task.CompletedTask;

            var args = new HelperClasses.DiscordMessageReceivedEventArgs
            {
                EventType = MessageEventType.Delete,
                ChannelId = channelId,
                Identifier = messageId
            };

            _messageQueue.Writer.TryWrite(args);

            return Task.CompletedTask;
        }

        private Task HandleMessageDeleteBulk(JsonNode data) // omega
        {
            var ids = data?["ids"]?.AsArray();
            var channelId = data?["channel_id"]?.GetValue<string>();

            if (ids is null || channelId is null)
                return Task.CompletedTask;

            var args = new HelperClasses.DiscordMessageReceivedEventArgs
            {
                EventType = MessageEventType.BulkDelete,
                ChannelId = channelId,
                BulkIdentifiers = ids
                    .Select(x => x?.GetValue<string>())
                    .Where(x => x != null)
                    .ToList()
            };

            _messageQueue.Writer.TryWrite(args);

            return Task.CompletedTask;
        }

        private void HandleMessageReaction(JsonNode data, MessageEventType eventType)
        {
            if (data is null) return;
            string channelId = data["channel_id"]?.GetValue<string>();
            string messageId = data["message_id"]?.GetValue<string>();
            string userId = data["user_id"]?.GetValue<string>();
            JsonObject emoji = data["emoji"] as JsonObject;
            string name = emoji?["name"]?.GetValue<string>();
            string id = emoji?["id"]?.GetValue<string>();
            if (string.IsNullOrEmpty(channelId) || string.IsNullOrEmpty(messageId) || (string.IsNullOrEmpty(name) && string.IsNullOrEmpty(id)))
                return;
            bool isCustom = !string.IsNullOrEmpty(id);
            var args = new HelperClasses.DiscordMessageReceivedEventArgs
            {
                EventType = eventType,
                ChannelId = channelId,
                Identifier = messageId,
                ReactionUserId = userId,
                Reaction = new MessageReaction
                {
                    Emoji = name,
                    EmojiName = name,
                    EmojiId = id,
                    IsCustom = isCustom,
                    Count = 1,
                    Me = false
                }
            };
            _messageQueue.Writer.TryWrite(args);
        }



        private void StartMessageProcessor()
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    while (await _messageQueue.Reader.WaitToReadAsync(ShutdownToken).ConfigureAwait(false))
                    {
                        while (_messageQueue.Reader.TryRead(out var msg))
                        {
                            try { MessageReceived?.Invoke(this, msg); }
                            catch (Exception ex) { Trace.WriteLine(ex.Message); }
                        }
                    }
                }
                catch (OperationCanceledException) { }
            });
        }

        private void HandleTypingEvent(JsonNode typingData)
        {
            string userId = typingData["user_id"]?.GetValue<string>();
            string channelId = typingData["channel_id"]?.GetValue<string>();

            if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(channelId)) return;

            if (channelId != _core.GetActiveChannelID())
                return;

            var token = ShutdownToken;
            _ = Task.Run(async () =>
            {
                try
                {
                    string globalName = await HelperMethods.ReplaceIDWithNameForTyping(userId, DscToken, token).ConfigureAwait(false);
                    if (token.IsCancellationRequested) return;

                    var typingUser = UserStore.GetOrCreate(userId, globalName, globalName);

                    _core?._uiContext?.Post(_ =>
                    {
                        if (!token.IsCancellationRequested)
                            _core.AddTypingUser(channelId, userId, typingUser);
                    }, null);
                }
                catch (OperationCanceledException) { }
            }, token);
        }

        private void StartHeartbeat()
        {
            StopHeartbeat();
            heartbeatCts = CancellationTokenSource.CreateLinkedTokenSource(ShutdownToken);
            var token = heartbeatCts.Token;
            heartbeatTask = Task.Run(async () =>
            {
                try
                {
                    while (!token.IsCancellationRequested && WSClient != null && WSClient.State == WebSocketState.Open)
                    {
                        await Task.Delay(heartbeatInterval, token).ConfigureAwait(false);
                        if (WSClient != null && WSClient.State == WebSocketState.Open)
                            await WSClient.SendAsync(_heartbeatBuffer, WebSocketMessageType.Text, true, token).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException) { }
            }, token);
        }

        private void StopHeartbeat()
        {
            heartbeatCts?.Cancel();
            heartbeatCts?.Dispose();
            heartbeatCts = null;
        }

        private void DisposeSocket()
        {
            StopHeartbeat();
            _receiveCts?.Cancel();
            _receiveCts?.Dispose();
            _receiveCts = null;
            try
            {
                WSClient?.Abort();
            }
            catch { /* This ignores any abort errors */ }
            WSClient?.Dispose();
            WSClient = null;
            _inflater = null;
        }

        private async Task ReconnectWithDelay(int attempt = 1)
        {
            var token = ShutdownToken;
            DisposeSocket();

            while (!token.IsCancellationRequested)
            {
                int delayMs = Math.Min(1000 * (int)Math.Pow(2, Math.Min(attempt, 5)), 30000);
                try
                {
                    await Task.Delay(delayMs, token).ConfigureAwait(false);
                    await InitWS().ConfigureAwait(false);
                    return;
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch
                {
                    attempt++;
                }
            }
        }

        public void WSDispose()
        {
            if (_isShutdown) return;
            _isShutdown = true;
            _shutdownCts.Cancel();
            DisposeSocket();
            _messageQueue.Writer.TryComplete();
            lock (_parseTaskGate)
                _parseTasks.Clear();
            Disposed?.Invoke(this, EventArgs.Empty);
            UnsubscribeAll();
            _shutdownTcs.TrySetResult(true);
        }
    }
}
