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

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Avalonia.Threading;
using Skymu.Managers.Database;
using Yggdrasil;
using Yggdrasil.Bottles;
using Yggdrasil.Models;

namespace Skymu.Infrastructure
{
    public sealed class UnreadCoordinator : IDisposable
    {
        // server unread is buggy in the UI and coordinator for now, so we'll turn it off. It can be re-enabled in the future if we fix the issues.
        public bool DisableServerUnread = true;

        // instance methods
        private bool SuppressUnread(Conversation c) => DisableServerUnread && (c is ServerChannel);

        private readonly object _gate = new object();
        private readonly Dictionary<string, string> _lastSeen = new Dictionary<string, string>(
            StringComparer.Ordinal
        );

        private IUnread _unreadPlugin;
        private DatabaseManager _database;
        private Func<Conversation> _selected;
        private Func<string, bool> _isOpen;
        private Func<string, Conversation> _resolveConversation;
        private Func<string, DirectMessage> _resolveContact;
        private bool _disposed;

        public void Configure(
            DatabaseManager database,
            Func<Conversation> selected,
            Func<string, bool> isOpen
        )
        {
            _database = database;
            _selected = selected;
            _isOpen = isOpen;
        }

        public void Attach(
            ICore plugin,
            Func<string, Conversation> resolveConversation,
            Func<string, DirectMessage> resolveContact
        )
        {
            Detach();

            if (_disposed)
                return;

            _unreadPlugin = plugin as IUnread;
            _resolveConversation = resolveConversation;
            _resolveContact = resolveContact;

            if (_unreadPlugin != null)
                _unreadPlugin.UnreadTube += OnUnreadTube;
        }

        public void Detach()
        {
            if (_unreadPlugin != null)
            {
                _unreadPlugin.UnreadTube -= OnUnreadTube;
                _unreadPlugin = null;
            }
            _resolveConversation = null;
            _resolveContact = null;
        }

        public void OnSessionLoaded(IEnumerable<Conversation> conversations)
        {
            if (conversations == null || _disposed)
                return;

            if (_unreadPlugin != null)
            {
                foreach (Conversation conversation in conversations)
                    Persist(conversation);
                return;
            }

            if (_database == null)
                return;

            Dictionary<string, int> stored;
            try
            {
                stored = _database.Conversations.ReadUnreadCounts();
            }
            catch (Exception ex)
            {
                Trace.WriteLine("[Skymu.Unread] Could not restore cached counts: " + ex.Message);
                return;
            }

            foreach (Conversation conversation in conversations)
            {
                if (conversation == null || string.IsNullOrEmpty(conversation.Identifier))
                    continue;
                if (SuppressUnread(conversation))
                    continue;
                if (stored.TryGetValue(conversation.Identifier, out int count) && count > 0)
                    conversation.UnreadCount = count;
            }
        }

        public void OnConversationOpened(Conversation conversation)
        {
            MarkRead(conversation, null);
        }

        public void OnWindowActivated()
        {
            Conversation selected = _selected?.Invoke();
            if (
                selected != null
                && selected.UnreadCount > 0
                && _isOpen?.Invoke(selected.Identifier) == true
            )
                MarkRead(selected, null);
        }

        public void OnMessageReceived(Conversation conversation, string messageId, bool fromSelf)
        {
            if (conversation == null || fromSelf || _disposed)
                return;

            bool viewing = _isOpen?.Invoke(conversation.Identifier) == true;

            if (viewing)
            {
                MarkRead(conversation, messageId);
                return;
            }

            if (SuppressUnread(conversation))
                return;

            conversation.UnreadCount = Math.Max(0, conversation.UnreadCount) + 1;
            Persist(conversation);
        }

        public void ApplyReported(
            string conversationId,
            int count,
            DateTime? lastMessageTime = null
        )
        {
            if (_disposed || string.IsNullOrEmpty(conversationId))
                return;

            Conversation conversation = _resolveConversation?.Invoke(conversationId);
            if (conversation == null)
                return;

            ApplyReported(conversation, count, lastMessageTime);

            DirectMessage contact = _resolveContact?.Invoke(conversationId);
            if (contact != null && !ReferenceEquals(contact, conversation))
            {
                contact.UnreadCount = SuppressUnread(contact) ? 0 : Math.Max(0, count);
                if (lastMessageTime.HasValue)
                    contact.LastMessageTime = lastMessageTime.Value;
            }
        }

        public void ApplyReported(
            Conversation conversation,
            int count,
            DateTime? lastMessageTime = null
        )
        {
            if (conversation == null || _disposed)
                return;

            conversation.UnreadCount = SuppressUnread(conversation) ? 0 : Math.Max(0, count);
            if (lastMessageTime.HasValue)
                conversation.LastMessageTime = lastMessageTime.Value;
            Persist(conversation);
        }

        public void MarkRead(Conversation conversation, string seenUpToMessageId)
        {
            if (conversation == null || _disposed)
                return;

            bool hadUnread = conversation.UnreadCount > 0;
            conversation.UnreadCount = 0;
            Persist(conversation);

            IUnread plugin = _unreadPlugin;
            if (plugin == null)
                return;

            if (!string.IsNullOrEmpty(seenUpToMessageId))
            {
                lock (_gate)
                {
                    if (
                        _lastSeen.TryGetValue(conversation.Identifier, out string previous)
                        && previous == seenUpToMessageId
                    )
                        return;
                    _lastSeen[conversation.Identifier] = seenUpToMessageId;
                }
            }
            else if (!hadUnread)
            {
                return;
            }

            _ = MarkReadCore(plugin, conversation, seenUpToMessageId);
        }

        public void Persist(Conversation conversation)
        {
            if (
                _database == null
                || conversation == null
                || string.IsNullOrEmpty(conversation.Identifier)
            )
                return;

            if (SuppressUnread(conversation))
                return;

            try
            {
                _database.Conversations.SetUnread(
                    conversation.Identifier,
                    Math.Max(0, conversation.UnreadCount)
                );
            }
            catch (Exception ex)
            {
                Trace.WriteLine("[Skymu.Unread] Could not persist count: " + ex.Message);
            }
        }

        private static async Task MarkReadCore(
            IUnread plugin,
            Conversation conversation,
            string seenUpToMessageId
        )
        {
            try
            {
                await plugin.MarkAsRead(conversation, seenUpToMessageId).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Trace.WriteLine("[Skymu.Unread] MarkAsRead failed: " + ex.Message);
            }
        }

        private void OnUnreadTube(object sender, UnreadBottle e)
        {
            if (_disposed || e == null || string.IsNullOrEmpty(e.ConversationId))
                return;

            Dispatcher.UIThread.Post(() =>
            {
                if (!_disposed)
                    ApplyReported(e.ConversationId, e.UnreadCount, e.LastMessageTime);
            });
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            Detach();
            _database = null;
            _selected = null;
            _isOpen = null;
            lock (_gate)
                _lastSeen.Clear();
        }
    }
}
