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
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Discord.Networking.Managers
{
    internal class WebSocketManager
    {
        // We reuse this to avoid creating more WebSocket instances, which is quite heavy
        // Also, marked as static so WebSocketManager helper classes can be called throughout the app
        internal static WebSocket Socket;

        public static void EnsureConnected(string token, EventHandler<HelperClasses.DiscordMessageReceivedEventArgs> handler, Core core)
        {
            if (Socket != null)
                return;

            Socket = new WebSocket(token, core);
            SubscribeMessageReceived(handler);
        }

        public static void Disconnect()
        {
            var socket = Socket;
            if (socket is null) return;
            Socket = null;
            socket.WSDispose();
        }

        public static Task<bool> WaitUntilReady()
        {
            return WaitUntilReady(TimeSpan.FromSeconds(30));
        }

        public static async Task<bool> WaitUntilReady(TimeSpan timeout)
        {
            var socket = Socket;
            if (socket is null) return false;

            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            EventHandler readyHandler = (s, e) => tcs.TrySetResult(true);
            EventHandler disposedHandler = (s, e) => tcs.TrySetResult(false);
            socket.Ready += readyHandler;
            socket.Disposed += disposedHandler;

            try
            {
                using (var cts = new CancellationTokenSource(timeout))
                {
                    var timeoutTask = Task.Delay(Timeout.Infinite, cts.Token);
                    var completed = await Task.WhenAny(tcs.Task, timeoutTask, socket.ShutdownTask).ConfigureAwait(false);
                    cts.Cancel();
                    if (completed == tcs.Task) return await tcs.Task.ConfigureAwait(false);
                    return false;
                }
            }
            finally
            {
                socket.Ready -= readyHandler;
                socket.Disposed -= disposedHandler;
            }
        }

        public static async Task SendPayload(string payload)
        {
            if (Socket is null) return;
            await Socket.SendPayload(payload);
        }

        public static void SubscribeMessageReceived(EventHandler<HelperClasses.DiscordMessageReceivedEventArgs> handler)
        {
            if (Socket is null)
                return;

            Socket.MessageReceived -= handler;
            Socket.MessageReceived += handler;
        }

        public static void UnsubscribeMessageReceived(EventHandler<HelperClasses.DiscordMessageReceivedEventArgs> handler)
        {
            if (Socket is null) return;
            Socket.MessageReceived -= handler;
        }

        public static void SubscribeVoiceServerUpdated(EventHandler<WebSocket.VoiceServerUpdateEventArgs> handler)
        {
            if (Socket is null)
                return;

            Socket.VoiceServerUpdateCompleted -= handler;
            Socket.VoiceServerUpdateCompleted += handler;
        }

        public static void UnsubscribeVoiceServerUpdated(EventHandler<WebSocket.VoiceServerUpdateEventArgs> handler)
        {
            if (Socket is null) return;
            Socket.VoiceServerUpdateCompleted -= handler;
        }

        public static void SubscribeIncomingCall(EventHandler<JsonNode> handler)
        {
            if (Socket is null) return;
            Socket.IncomingCall -= handler;
            Socket.IncomingCall += handler;
        }

        public static void UnsubscribeIncomingCall(EventHandler<JsonNode> handler)
        {
            if (Socket is null) return;
            Socket.IncomingCall -= handler;
        }

        public static JsonArray GetPrivateChannels()
        {
            return Socket?.PrivateChannels?.DeepClone() as JsonArray ?? new JsonArray();
        }

        public static bool IsUnread(string channelId, string lastMessageId)
        {
            return Socket?.IsUnread(channelId, lastMessageId) ?? false;
        }

        public static void MarkRead(string channelId, string lastMessageId)
        {
            Socket?.MarkRead(channelId, lastMessageId);
        }

        public static string GetLastReadId(string channelId)
        {
            return Socket?.GetLastReadId(channelId);
        }

        public static JsonArray GetGuilds()
        {
            return Socket?.Guilds?.DeepClone() as JsonArray ?? new JsonArray();
        }
    }
}
