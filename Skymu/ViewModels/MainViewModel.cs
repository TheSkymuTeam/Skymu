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

using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Skymu.Avalonia;
using Skymu.Controls;
using Skymu.Crossplatform;
using Skymu.Enumerations;
using Skymu.Forms;
using Skymu.Forms.Pages;
using Skymu.Infrastructure;
using Skymu.Managers.Credentials;
using Skymu.Managers.Database;
using Skymu.Managers.Settings;
using Skymu.Managers.Sounds;
using Skymu.UI;
using Skymu.WebServices;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using Yggdrasil;
using Yggdrasil.Bottles;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

// TODO call button might be triggering when not an ICall, fix that

namespace Skymu.ViewModels
{
    public partial class MainViewModel : ObservableObject, IDisposable
    {
        #region Shared state

        // this is an OC for now because only one conversation is loaded at any given time, must rework once "Split Window Mode"
        // is added and obviously we'll have multiple conversations loaded at the same time then
        public ObservableCollection<ConversationItem> ActiveConversation { get; }
        public ObservableCollection<object> DisplayConversation { get; }

        // OC's for the three types of lists shown in the UI that can be bound to in Avalonia
        public ObservableCollection<DirectMessage> ContactList;
        public ObservableCollection<Server> ServerList;
        public ObservableCollection<Conversation> ConversationList;

        // since the servers list is lazy-loaded, we need a TCS to handle the clicks on the "Servers" 
        // tab before the list has actually been populated
        private readonly TaskCompletionSource<bool> _serversLoadedSource = new TaskCompletionSource<bool>();

        // Constants
        private const string VONAGE = "Hahahahaha... nice try. Get a damn Vonage.";
        private const string VONAGE_CONTACT = "This plugin does not support adding contacts.";
        private const string VONAGE_CAPTION = "Can't you just use your smartphone?";

        // for the database, TODO change list loading so it attempts to load from DB first
        internal DatabaseManager Database
        {
            get => _database;
        }

        // this is different from ActiveConversation because in Yggdrasil "Conversation" is not a container of "ConversationItem"
        // even though the naming may imply that
        private Conversation _selectedConversation;
        public Conversation SelectedConversation
        {
            get => _selectedConversation;
            set => SetProperty(ref _selectedConversation, value);
        }

        public ObservableCollection<ForumPost> ForumPosts { get; } = new ObservableCollection<ForumPost>();

        private ForumPost _selectedForumPost;
        public ForumPost SelectedForumPost
        {
            get => _selectedForumPost;
            set
            {
                if (ReferenceEquals(_selectedForumPost, value)) return;
                _selectedForumPost = value;
                OnPropertyChanged(nameof(SelectedForumPost));
                if (value != null)
                    _ = OpenForumPost(value);
            }
        }

        private ServerChannel _currentForumChannel;
        public ServerChannel CurrentForumChannel
        {
            get => _currentForumChannel;
            set
            {
                _currentForumChannel = value;
                OnPropertyChanged(nameof(CurrentForumChannel));
                OnPropertyChanged(nameof(IsForumContext));
            }
        }

        public bool IsForumContext => CurrentForumChannel != null;

        public Conversation ContextMenuConversation { get; set; }

        private bool _isLoadingConversation;
        public bool IsLoadingConversation
        {
            get => _isLoadingConversation;
            set => SetProperty(ref _isLoadingConversation, value);
        }

        private string _userCountText;
        public string UserCountText
        {
            get => _userCountText;
            set => SetProperty(ref _userCountText, value);
        }

        private string _typingText = string.Empty;
        public string TypingText
        {
            get => _typingText;
            private set => SetProperty(ref _typingText, value);
        }

        private bool _isTypingVisible;
        public bool IsTypingVisible
        {
            get => _isTypingVisible;
            private set => SetProperty(ref _isTypingVisible, value);
        }

        private bool _isCallActive;
        public bool IsCallActive
        {
            get => _isCallActive;
            set => SetProperty(ref _isCallActive, value);
        }

        private Message _replyTarget;
        public Message ReplyTarget
        {
            get => _replyTarget;
            set
            {
                if (!SetProperty(ref _replyTarget, value))
                    return;

                OnPropertyChanged(nameof(HasReplyTarget));
                OnPropertyChanged(nameof(ReplyHeaderText));
                OnPropertyChanged(nameof(ComposerSliceIndex));
            }
        }

        public bool HasReplyTarget => _replyTarget != null;

        private Message _flashTarget;
        public Message FlashTarget
        {
            get => _flashTarget;
            set
            {
                if (!SetProperty(ref _flashTarget, value))
                    return;
                OnPropertyChanged(nameof(ReplyTarget));
            }
        }

        private Message _editTarget;
        public Message EditTarget
        {
            get => _editTarget;
            set
            {
                if (!SetProperty(ref _editTarget, value))
                    return;

                OnPropertyChanged(nameof(HasEditTarget));
                OnPropertyChanged(nameof(ComposerSliceIndex));
            }
        }

        public bool HasEditTarget => _editTarget != null;

        public int ComposerSliceIndex => _editTarget != null ? 2 : (_replyTarget != null ? 4 : 0);

        public string ReplyHeaderText
        {
            get
            {
                if (_replyTarget == null)
                    return string.Empty;

                string author = _replyTarget.Author?.DisplayName;
                if (string.IsNullOrWhiteSpace(author))
                    author = _replyTarget.Author?.Identifier;

                return string.IsNullOrWhiteSpace(author)
                    ? "Replying to message"
                    : "Replying to " + author;
            }
        }

        public bool IsWindowActive = false;
        public bool IsChatOpen = false;

        #endregion

        #region Events for the View
        public event EventHandler Ready;

        public event EventHandler ConversationLoaded;

        public event EventHandler ConversationOpened;

        public event EventHandler ConversationItemChanged;

        public event EventHandler ConversationChanged;

        public event EventHandler CompactRecentsRefreshRequested;

        public event EventHandler SignOutRequested;

        public event Action<string> UserCountUpdated;

        public event Action<string> SpeedTestIconUpdated;

        public event Action<bool> CallActiveChanged;

        #endregion

        #region Commands

        // Generic context menu stuff

        public IRelayCommand<string> NotImplementedCommand { get; }

        public IRelayCommand ViewProfileCommand { get; }

        public IRelayCommand<Message> ViewSenderProfileCommand { get; }

        // Status context menu stuff
        public IAsyncRelayCommand<string> SetStatusCommand { get; }

        // Message context menu stuff
        public IAsyncRelayCommand<Message> DeleteMessageCommand { get; }
        public IAsyncRelayCommand<Message> EditMessageCommand { get; }
        public IAsyncRelayCommand<Message> ReplyToMessageCommand { get; }
        public IRelayCommand<Message> MoveBookmarkCommand { get; }
        public IRelayCommand<Message> CopyMessageCommand { get; }
        // End message context menu stuff
        public IAsyncRelayCommand<string> SendMessageCommand { get; }
        public IAsyncRelayCommand RunSpeedTestCommand { get; }
        private bool _isDownloading = false;
        public ICommand OpenImageCommand =>
            new RelayCommand<Attachment[]>(async attachments =>
            {
                if (attachments == null || attachments.Length == 0 || _isDownloading)
                    return;
                _isDownloading = true;
                try
                {
                    string url = attachments[0].Url;
                    string tempPath = Path.Combine(Path.GetTempPath(), $"{Universal.NAME.ToLowerInvariant()}_attachment_temp");
                    using (var response = await Universal.SkymuHttpClient.GetStreamAsync(url))
                    using (var fileStream = File.Create(tempPath))
                    {
                        await response.CopyToAsync(fileStream);
                    }

                    byte[] bytes = File.ReadAllBytes(tempPath);
                    string resolvedName = ImageHelper.ResolveExtension(bytes, attachments[0].Name ?? "image");
                    string ext = Path.GetExtension(resolvedName)?.ToLowerInvariant();
                    if (string.IsNullOrEmpty(ext))
                    {
                        if (File.Exists(tempPath))
                            File.Delete(tempPath);
                        return;
                    }

                    string finalPath = tempPath + ext;
                    if (File.Exists(finalPath))
                        File.Delete(finalPath);
                    File.Move(tempPath, finalPath);
                    Universal.OpenURL(finalPath);
                }
                finally
                {
                    _isDownloading = false;
                }
            });
        public IRelayCommand VideoCallCommand { get; }
        public IAsyncRelayCommand CallCommand { get; }
        public IAsyncRelayCommand CallToggleCommand { get; }
        public IAsyncRelayCommand<string> SelectConversationCommand { get; }

        #endregion

        #region Private state

        private DatabaseManager _database;
        private readonly UnreadCoordinator _unread = new UnreadCoordinator();
        private readonly object _backgroundGate = new object();
        private readonly object _avatarGate = new object();
        private readonly HashSet<string> _hydratedAvatars = new HashSet<string>(StringComparer.Ordinal);
        private Action<int> _userCountHandler;
        private PropertyChangedEventHandler _currentUserHandler;
        private EventHandler<ListBottle> _listTubeHandler;
        private ICore _listTubePlugin;
        private NotifyCollectionChangedEventHandler _conversationCollectionHandler;
        private NotifyCollectionChangedEventHandler _displayConversationHandler;
        private readonly Dictionary<string, Message> _pendingPreviewMessages;
        private bool _synchronizing;
        private bool _typingIndicatorSubscribed;
        private bool _typingActive;
        private volatile bool _disposed;
        private Timer _typingTimer;
        private Timer _typingRepeatTimer;
        private CancellationTokenSource _pingCts;
        private CancellationTokenSource _typingLoopCts;
        private NotifyCollectionChangedEventHandler _typingUsersHandler;
        private ICore _typingUsersPlugin;

        private const int MaxPendingPreviews = 16;
        private const string SKYMU_PREFIX = "@skymu/";
        private const string SKYMU_SENDING = SKYMU_PREFIX + "sending";

        #endregion

        #region Icon dictionaries

        private static readonly Dictionary<PresenceStatus, int> StatusMap = new Dictionary<
            PresenceStatus,
            int
        >
        {
            { PresenceStatus.Online, 2 },
            { PresenceStatus.OnlineMobile, 2 },
            { PresenceStatus.Away, 3 },
            { PresenceStatus.AwayMobile, 3 },
            { PresenceStatus.DoNotDisturb, 5 },
            { PresenceStatus.DoNotDisturbMobile, 5 },
            { PresenceStatus.Invisible, 19 },
            { PresenceStatus.Blocked, 9 },
            { PresenceStatus.Offline, 14 },
            { PresenceStatus.Unknown, 0 },
        };

        private static readonly Dictionary<ChannelType, int> ChannelTypeMap = new Dictionary<
            ChannelType,
            int
        >
        {
            { ChannelType.Standard, 2 },
            { ChannelType.ReadOnly, 2 },
            { ChannelType.Announcement, 6 },
            { ChannelType.Voice, 1 },
            { ChannelType.Restricted, 2 },
            { ChannelType.Forum, 9 },
            { ChannelType.NoAccess, 4 },
        };

        public static int GetIntFromStatus(PresenceStatus status) =>
            StatusMap.TryGetValue(status, out int v) ? v : 0;

        public static int GetIntFromChannelType(ChannelType channel) =>
            ChannelTypeMap.TryGetValue(channel, out int v) ? v : 0;

        public static PresenceStatus GetStatusFromInt(int value) =>
            StatusMap.FirstOrDefault(x => x.Value == value).Key;

        #endregion

        #region RDict context menu functions


        private async Task SetStatusAsync(string name)
        {
            if (name == "dnd")
                InformDND();

            PresenceStatus status = GetConnectionStatusFromName(name);
            if (status == PresenceStatus.Unknown) return;

            await Universal.Plugin.SetConnectionStatus(status);
        }

        public async Task DeleteMessage(Message message)
        {
            if (message?.Identifier == null || SelectedConversation == null)
                return;

            // previews that are still sending don't exist on the server yet
            if (message.Identifier.StartsWith(SKYMU_SENDING))
                return;

            bool ok = await Universal.Plugin.DeleteMessage(SelectedConversation, message.Identifier);
            if (!ok)
                Universal.ShowMessage("Could not delete the message.");
        }

        public async Task EditMessage(Message message)
        {
            if (message == null || SelectedConversation == null)
                return;

            if (!string.IsNullOrEmpty(message.Identifier) && message.Identifier.StartsWith(SKYMU_SENDING))
                return;

            ReplyTarget = null;
            EditTarget = message;

            await Task.CompletedTask;
        }

        public async void CopyMessage(Message message)
        {
            if (!string.IsNullOrEmpty(message?.Text)) await AvaloniaHelpers.SetClipboardText(message.Text);
        }

        public async Task ReplyToMessage(Message message)
        {
            if (message == null || SelectedConversation == null)
                return;

            if (
                !string.IsNullOrEmpty(message.Identifier)
                && message.Identifier.StartsWith(SKYMU_SENDING)
            )
                return;

            EditTarget = null;
            ReplyTarget = message;
            await Task.CompletedTask;
        }

        public void CancelReply()
        {
            ReplyTarget = null;
            EditTarget = null;
        }

        public void MoveBookmark(Message message)
        {
            Universal.NotImplemented("Message bookmarking");
        }

        public async Task ToggleReaction(Message message, MessageReaction reaction)
        {
            if (message == null || reaction == null || SelectedConversation == null)
                return;
            if (string.IsNullOrEmpty(message.Identifier) || message.Identifier.StartsWith(SKYMU_SENDING))
                return;
            if (!(Universal.Plugin is IReactions reactions))
                return;
            if (reaction.Me)
                await reactions.RemoveReaction(SelectedConversation, message.Identifier, reaction);
            else
                await reactions.AddReaction(SelectedConversation, message.Identifier, reaction);
        }

        #endregion

        #region Init

        public MainViewModel()
        {
            Universal.ActiveViewModel = this;

            ActiveConversation = new ObservableCollection<ConversationItem>();
            DisplayConversation = new ObservableCollection<object>();
            _displayConversationHandler = (sender, args) => SyncDisplayConversation(args);
            ActiveConversation.CollectionChanged += _displayConversationHandler;

            // just in case something tries to use these lists before they've been populated, don't crash the app with NullReferenceException
            ContactList = new ObservableCollection<DirectMessage>();
            ServerList = new ObservableCollection<Server>();
            ConversationList = new ObservableCollection<Conversation>();

            _unread.Configure(null, () => SelectedConversation, IsConversationOpen);

            _pendingPreviewMessages = new Dictionary<string, Message>();
            _typingActive = false;
            _typingTimer = new Timer(
                _ =>
                {
                    if (_disposed)
                        return;
                    Universal.Plugin.SetTyping(SelectedConversation?.Identifier, false);
                    _typingRepeatTimer?.Change(Timeout.Infinite, Timeout.Infinite);
                    _typingActive = false;
                },
                null,
                Timeout.Infinite,
                Timeout.Infinite
            );

            _typingRepeatTimer = new Timer(
                _ =>
                {
                    if (_disposed)
                        return;
                    Universal.Plugin.SetTyping(SelectedConversation?.Identifier, true);
                    _typingActive = false;
                },
                null,
                Timeout.Infinite,
                Timeout.Infinite
            );

            // message context menu stuff
            DeleteMessageCommand = new AsyncRelayCommand<Message>(DeleteMessage);
            EditMessageCommand = new AsyncRelayCommand<Message>(EditMessage);
            ReplyToMessageCommand = new AsyncRelayCommand<Message>(ReplyToMessage);
            MoveBookmarkCommand = new RelayCommand<Message>(MoveBookmark);
            CopyMessageCommand = new RelayCommand<Message>(CopyMessage);
            SetStatusCommand = new AsyncRelayCommand<string>(SetStatusAsync);
            NotImplementedCommand = new RelayCommand<string>(name => Universal.NotImplemented(name));
            ViewProfileCommand = new RelayCommand(() =>
            {
                Conversation conversation = Universal.ActiveViewModel?.ContextMenuConversation
                    ?? Universal.ActiveViewModel?.SelectedConversation;
                if (conversation == null)
                    return;
                new Profile(conversation).Show(AvaloniaHelpers.GetMainWindow());
            });
            ViewSenderProfileCommand = new RelayCommand<Message>(message =>
            {
                User author = message?.Author;
                if (author == null)
                    return;
                new Profile(new DirectMessage(author, 0, author.Identifier)).Show(AvaloniaHelpers.GetMainWindow());
            });
            // end stuff

            SendMessageCommand = new AsyncRelayCommand<string>(SendMessage);
            RunSpeedTestCommand = new AsyncRelayCommand(RunSpeedTest);
            VideoCallCommand = new RelayCommand(HandleVideoCall);
        }

        private void StopBackgroundWork()
        {
            Action<int> userCountHandler;
            CancellationTokenSource pingCts;
            CancellationTokenSource typingLoopCts;
            NotifyCollectionChangedEventHandler typingUsersHandler;
            ICore typingUsersPlugin;
            lock (_backgroundGate)
            {
                userCountHandler = _userCountHandler;
                _userCountHandler = null;
                pingCts = _pingCts;
                _pingCts = null;
                typingLoopCts = _typingLoopCts;
                _typingLoopCts = null;
                typingUsersHandler = _typingUsersHandler;
                typingUsersPlugin = _typingUsersPlugin;
                _typingUsersHandler = null;
                _typingUsersPlugin = null;
            }

            if (userCountHandler != null)
                DirectoryAPI.UserCountUpdated -= userCountHandler;
            pingCts?.Cancel();
            pingCts?.Dispose();
            typingLoopCts?.Cancel();
            typingLoopCts?.Dispose();
            if (typingUsersHandler != null && typingUsersPlugin?.TypingUsersList != null)
                typingUsersPlugin.TypingUsersList.CollectionChanged -= typingUsersHandler;
            _typingIndicatorSubscribed = false;
        }

        public void Dispose()
        {
            PropertyChangedEventHandler currentUserHandler;
            EventHandler<ListBottle> listTubeHandler;
            ICore listTubePlugin;
            NotifyCollectionChangedEventHandler typingUsersHandler;
            ICore typingUsersPlugin;

            lock (_backgroundGate)
            {
                if (_disposed)
                    return;
                _disposed = true;
                FileAttachmentControl.DownloadCompleted = null;
                currentUserHandler = _currentUserHandler;
                _currentUserHandler = null;
                listTubeHandler = _listTubeHandler;
                listTubePlugin = _listTubePlugin;
                _listTubeHandler = null;
                _listTubePlugin = null;
                typingUsersHandler = _typingUsersHandler;
                typingUsersPlugin = _typingUsersPlugin;
                _typingUsersHandler = null;
                _typingUsersPlugin = null;
            }

            StopBackgroundWork();

            if (typingUsersHandler != null && typingUsersPlugin?.TypingUsersList != null)
                typingUsersPlugin.TypingUsersList.CollectionChanged -= typingUsersHandler;
            _typingIndicatorSubscribed = false;

            if (_displayConversationHandler != null)
                ActiveConversation.CollectionChanged -= _displayConversationHandler;
            _displayConversationHandler = null;

            ClearActiveConversation();

            if (listTubeHandler != null && listTubePlugin != null)
                listTubePlugin.ListTube -= listTubeHandler;

            _unread.Dispose();

            if (currentUserHandler != null && Universal.CurrentUser != null)
                Universal.CurrentUser.PropertyChanged -= currentUserHandler;

            _typingTimer?.Dispose();
            _typingTimer = null;
            _typingRepeatTimer?.Dispose();
            _typingRepeatTimer = null;

            if (Universal.ActiveViewModel == this)
                Universal.ActiveViewModel = null;
        }

        private void SyncDisplayConversation(NotifyCollectionChangedEventArgs args = null)
        {
            if (_disposed)
                return;
            if (
                args.Action == NotifyCollectionChangedAction.Add
                && args.NewItems != null
                && args.NewStartingIndex >= 0
                && args.NewStartingIndex + args.NewItems.Count == ActiveConversation.Count
            )
            {
                ConversationItem previous = null;
                for (int i = DisplayConversation.Count - 1; i >= 0; i--)
                {
                    if (DisplayConversation[i] is ConversationItem item)
                    {
                        previous = item;
                        break;
                    }
                }

                foreach (ConversationItem item in args.NewItems)
                {
                    AppendDisplayItem(item, previous);
                    previous = item;
                }
                return;
            }

            DisplayConversation.Clear();
            ConversationItem last = null;
            foreach (ConversationItem item in ActiveConversation)
            {
                AppendDisplayItem(item, last);
                last = item;
            }
        }

        private void AppendDisplayItem(ConversationItem item, ConversationItem previous)
        {
            if (previous == null || item.Time.Date != previous.Time.Date)
            {
                var full = item.Time.ToString("dddd, MMMM d, yyyy", CultureInfo.CurrentCulture);
                var today = DateTime.Today;
                string relative = null;
                if (item.Time.Date == today)
                    relative = Universal.Lang["sTODAY"];
                else if (item.Time.Date == today.AddDays(-1))
                    relative = Universal.Lang["sYESTERDAY"];

                DisplayConversation.Add(new DateHeaderItem
                {
                    DateText = relative ?? full,
                    BoldText = relative ?? full,
                    NormalText = relative != null ? " " + full : string.Empty,
                });
            }
            DisplayConversation.Add(item);
        }

        public void ApplySession(SkymuSession session)
        {
            if (session == null)
                return;

            Universal.CurrentUser = session.User;
            _database = session.Database;
            _unread.Configure(
                session.Database,
                () => SelectedConversation,
                IsConversationOpen
            );
            FileAttachmentControl.DownloadCompleted = (attachment, path) =>
                _database.Messages.MarkAttachmentDownloaded(attachment, path);
            EnsureAvatarHydrated(session.User);

            ContactList.Clear();
            foreach (DirectMessage contact in session.Contacts)
                ContactList.Add(contact);

            ConversationList.Clear();
            foreach (Conversation conversation in session.Conversations)
                ConversationList.Add(conversation);

            SubscribePluginListeners();
            _unread.OnSessionLoaded(session.Conversations);

            UserCountText = Universal.Lang["sCALLPHONES_RATES_LOADING"];
            UserCountUpdated?.Invoke(UserCountText);

            _ = LoadAndCacheServers();
            _ = SkymuApiStatusHandler();
        }

        private void SubscribePluginListeners()
        {
            var curContext = SynchronizationContext.Current;
            lock (_backgroundGate)
            {
                if (_disposed)
                    return;
                _currentUserHandler = (o, e) =>
                {
                    if (_disposed || e.PropertyName != nameof(User.ConnectionStatus))
                        return;
                    curContext.Post(_ =>
                    {
                        if (!_disposed)
                            Tray.SetStatus(Universal.CurrentUser.ConnectionStatus);
                    }, null);
                };
                Universal.CurrentUser.PropertyChanged += _currentUserHandler;

                var listPlugin = Universal.Plugin;
                _listTubePlugin = listPlugin;
                _listTubeHandler = (o, e) =>
                {
                    if (_disposed)
                        return;

                    if (e is ListItemUpdatedBottle ubot)
                    {
                        Dispatcher.UIThread.Post(() =>
                        {
                            if (_disposed)
                                return;
                            switch (ubot.List)
                            {
                                case ListType.Contacts:
                                    UpsertContact(ubot.Item as DirectMessage);
                                    break;
                                case ListType.Conversations:
                                    UpsertConversation(ubot.Item as Conversation);
                                    break;
                            }
                        });
                    }
                    else if (e is ListItemRemovedBottle rbot)
                    {
                        Dispatcher.UIThread.Post(() =>
                        {
                            if (_disposed)
                                return;
                            switch (rbot.List)
                            {
                                case ListType.Contacts:
                                    var toRemove = ContactList.FirstOrDefault(c => c.Identifier == rbot.Identifier);
                                    if (toRemove != null)
                                        ContactList.Remove(toRemove);
                                    break;
                                case ListType.Conversations:
                                    var toRemoveConv = ConversationList.FirstOrDefault(c => c.Identifier == rbot.Identifier);
                                    if (toRemoveConv != null)
                                        ConversationList.Remove(toRemoveConv);
                                    break;
                            }
                        });
                    }
                };
                listPlugin.ListTube += _listTubeHandler;

                _unread.Attach(
                    listPlugin,
                    ResolveConversation,
                    id =>
                        ContactList.FirstOrDefault(c =>
                            c.Identifier == id || c.Partner?.Identifier == id
                        )
                );
            }
        }

        private Conversation ResolveConversation(string identifier)
        {
            if (string.IsNullOrEmpty(identifier))
                return null;

            Conversation conversation = ConversationList?.FirstOrDefault(c =>
                c.Identifier == identifier
            );
            if (conversation != null)
                return conversation;

            return ServerList
                ?.SelectMany(s => s.Channels ?? Enumerable.Empty<ServerChannel>())
                .FirstOrDefault(c => c.Identifier == identifier);
        }

        private void UpsertContact(DirectMessage updated)
        {
            if (updated == null || string.IsNullOrEmpty(updated.Identifier))
                return;

            DirectMessage existing = ContactList.FirstOrDefault(c =>
                c.Identifier == updated.Identifier
            );
            if (existing == null)
            {
                ContactList.Add(updated);
                try
                {
                    _database?.Contacts.Write(new[] { updated });
                }
                catch (Exception ex)
                {
                    Trace.WriteLine("[Skymu.Contacts] Could not cache contact: " + ex.Message);
                }
                return;
            }

            if (!ReferenceEquals(existing, updated))
            {
                CopyMetadata(existing, updated);
                CopyUser(existing.Partner, updated.Partner);
            }

            EnsureAvatarHydrated(existing);
            try
            {
                _database?.Contacts.Write(new[] { existing });
            }
            catch (Exception ex)
            {
                Trace.WriteLine("[Skymu.Contacts] Could not cache contact: " + ex.Message);
            }
        }

        private void UpsertConversation(Conversation updated)
        {
            if (updated == null || string.IsNullOrEmpty(updated.Identifier))
                return;

            Conversation existing = ConversationList.FirstOrDefault(c =>
                c.Identifier == updated.Identifier
            );
            if (existing == null && updated is ServerChannel)
            {
                existing = ServerList
                    ?.SelectMany(s => s.Channels ?? Enumerable.Empty<ServerChannel>())
                    .FirstOrDefault(c => c.Identifier == updated.Identifier);
            }

            if (existing == null)
            {
                if (updated is ServerChannel channel)
                {
                    Server parent = ServerList?.FirstOrDefault(s =>
                        s.Identifier == channel.ParentServerID
                    );
                    if (parent == null)
                        return;

                    parent.Channels ??= new List<ServerChannel>();
                    parent.Channels.Add(channel);
                    parent.GroupedChannels = GroupByCategory(
                        parent.Channels,
                        parent.CategoryMap
                    );
                }
                else
                {
                    ConversationList.Add(updated);
                }

                try
                {
                    _database?.Conversations.Write(new[] { updated });
                }
                catch (Exception ex)
                {
                    Trace.WriteLine("[Skymu.Conversations] Could not cache conversation: " + ex.Message);
                }

                EnsureAvatarHydrated(updated);
                _unread.OnSessionLoaded(new[] { updated });
                CompactRecentsRefreshRequested?.Invoke(this, EventArgs.Empty);
                return;
            }

            if (!ReferenceEquals(existing, updated))
            {
                CopyMetadata(existing, updated);
                if (existing is Group existingGroup && updated is Group updatedGroup)
                    existingGroup.Members = updatedGroup.Members;
                if (
                    existing is DirectMessage existingDirect
                    && updated is DirectMessage updatedDirect
                )
                    CopyUser(existingDirect.Partner, updatedDirect.Partner);
            }

            EnsureAvatarHydrated(existing);
            try
            {
                _database?.Conversations.Write(new[] { existing });
            }
            catch (Exception ex)
            {
                Trace.WriteLine("[Skymu.Conversations] Could not cache conversation: " + ex.Message);
            }
            CompactRecentsRefreshRequested?.Invoke(this, EventArgs.Empty);
        }

        private static void CopyMetadata(Metadata target, Metadata source)
        {
            if (target == null || source == null)
                return;

            if (!string.IsNullOrEmpty(source.DisplayName))
                target.DisplayName = source.DisplayName;
            if (source.Description != null)
                target.Description = source.Description;
            if (source.Avatar != null && source.Avatar.Length > 0)
                target.Avatar = source.Avatar;
            if (!string.IsNullOrEmpty(source.AvatarHash))
                target.AvatarHash = source.AvatarHash;
        }

        private static void CopyUser(User target, User source)
        {
            if (target == null || source == null)
                return;

            CopyMetadata(target, source);
            if (!string.IsNullOrEmpty(source.Username))
                target.Username = source.Username;
            if (source.Status != null)
                target.Status = source.Status;
            target.ConnectionStatus = source.ConnectionStatus;
        }

        public void EnsureAvatarHydrated(Metadata owner)
        {
            if (_disposed || owner == null || string.IsNullOrEmpty(owner.AvatarHash))
                return;

            string key = owner.GetType().Name + ":" + owner.Identifier;
            lock (_avatarGate)
            {
                if (!_hydratedAvatars.Add(key))
                    return;
            }

            _ = HydrateAvatar(owner);
        }

        public void EnsureDirectMessageAvatarHydrated(DirectMessage conversation)
        {
            User partner = conversation?.Partner;
            if (_disposed || partner == null || string.IsNullOrEmpty(partner.AvatarHash))
                return;

            string key = nameof(User) + ":" + partner.Identifier;
            lock (_avatarGate)
            {
                if (!_hydratedAvatars.Add(key))
                    return;
            }

            _ = HydrateDirectMessageAvatar(conversation);
        }

        private async Task HydrateAvatar(Metadata owner)
        {
            try
            {
                await AvatarHydrator.Hydrate(_database, owner);
            }
            catch { }
        }

        private async Task HydrateDirectMessageAvatar(DirectMessage conversation)
        {
            try
            {
                await AvatarHydrator.HydrateDirectMessages(_database, new[] { conversation });
            }
            catch { }
        }

        private async Task LoadAndCacheServers()
        {
            try
            {
                var servers = await Universal.Plugin.FetchServers() ?? new List<Server>();
                if (_disposed)
                    return;
                _database?.Servers.Write(servers);
                if (_disposed)
                    return;
                ServerList = new ObservableCollection<Server>(servers);
            }
            catch (Exception ex) { Universal.ExceptionHandler(ex); }
            finally { _serversLoadedSource.TrySetResult(true); }
        }

        #endregion

        #region Conversation handling

        /// <summary> For external usages </summary>
        public void SelectConversation(Conversation conversation)
        {
            ClearForumContext();
            SelectedConversation = conversation;
            MarkConversationRead(conversation);
            ConversationChanged?.Invoke(conversation, EventArgs.Empty);
        }

        public async void HandleConversationSelected(object selectedItem)
        {
            if (selectedItem == null)
                return;
            ClearForumContext();
            SelectedConversation = (Conversation)selectedItem;
            MarkConversationRead(SelectedConversation);
            await SetConversation();
        }

        public async Task HandleServerItemSelected(ServerChannel channel)
        {
            if (channel == null)
                return;
            if (channel is ForumPost post)
            {
                CurrentForumChannel = ResolveForumChannel(post);
                await LoadForumPosts(CurrentForumChannel, post.Identifier);
                return;
            }
            if (channel.ChannelType == ChannelType.Forum)
            {
                CurrentForumChannel = channel;
                SelectedConversation = channel;
                MarkConversationRead(channel);
                await LoadForumPosts(channel, null);
                return;
            }
            ClearForumContext();
            SelectedConversation = channel;
            MarkConversationRead(channel);
            await SetConversation();
        }

        public void MarkConversationRead(Conversation conversation)
        {
            if (conversation == null || !IsWindowActive)
                return;

            _unread.OnConversationOpened(conversation);
        }

        public bool IsConversationOpen(string conversationId)
        {
            return IsChatOpen
                && IsWindowActive
                && !string.IsNullOrEmpty(conversationId)
                && SelectedConversation?.Identifier == conversationId;
        }

        public void OnWindowActivated()
        {
            IsWindowActive = true;
            _unread.OnWindowActivated();
        }

        private void HydrateMessageAuthors(IEnumerable<ConversationItem> items)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (ConversationItem item in items)
            {
                if (item is Message msg
                    && msg.Author != null
                    && !string.IsNullOrEmpty(msg.Author.Identifier)
                    && seen.Add(msg.Author.Identifier))
                {
                    EnsureAvatarHydrated(msg.Author);
                }
            }
        }

        private void ClearForumContext()
        {
            if (ForumPosts.Count > 0)
                ForumPosts.Clear();
            _selectedForumPost = null;
            OnPropertyChanged(nameof(SelectedForumPost));
            CurrentForumChannel = null;
        }

        private ServerChannel ResolveForumChannel(ForumPost post)
        {
            if (post == null || ServerList == null)
                return null;
            return ServerList
                .SelectMany(s => s.Channels ?? Enumerable.Empty<ServerChannel>())
                .FirstOrDefault(c => c.Identifier == post.ForumChannelID);
        }

        private async Task LoadForumPosts(ServerChannel forumChannel, string preferredPostId)
        {
            ForumPosts.Clear();
            _selectedForumPost = null;
            OnPropertyChanged(nameof(SelectedForumPost));

            if (forumChannel == null || Universal.Plugin is not IForum forum)
            {
                CurrentForumChannel = null;
                OnPropertyChanged(nameof(IsForumContext));
                await SetConversation();
                return;
            }

            try
            {
                List<ForumPost> posts = await forum.FetchForumPosts(forumChannel) ?? new List<ForumPost>();
                foreach (ForumPost post in posts
                    .OrderByDescending(p => p.LastMessageTime == DateTime.MinValue ? p.CreatedAt : p.LastMessageTime)
                    .ThenByDescending(p => p.CreatedAt))
                {
                    ForumPosts.Add(post);
                }
            }
            catch (Exception ex)
            {
                Universal.ExceptionHandler(ex);
            }

            ForumPost selected = null;
            if (!string.IsNullOrWhiteSpace(preferredPostId))
                selected = ForumPosts.FirstOrDefault(p => p.Identifier == preferredPostId);
            selected ??= ForumPosts.FirstOrDefault();

            if (selected != null)
            {
                _selectedForumPost = selected;
                OnPropertyChanged(nameof(SelectedForumPost));
                SelectedConversation = selected;
                MarkConversationRead(selected);
                await SetConversation();
            }
            else
            {
                SelectedConversation = forumChannel;
                await SetConversation();
            }
        }

        private async Task OpenForumPost(ForumPost post)
        {
            if (post == null)
                return;
            if (SelectedConversation?.Identifier != post.Identifier)
            {
                SelectedConversation = post;
                MarkConversationRead(post);
            }
            await SetConversation();
        }

        public async Task SetConversation()
        {
            if (SelectedConversation == null)
                return;

            if (SelectedConversation is DirectMessage dm)
                EnsureDirectMessageAvatarHydrated(dm);
            else if (SelectedConversation is Group group)
                EnsureAvatarHydrated(group);
            else if (SelectedConversation is ServerChannel channel)
            {
                Server server = ServerList?.FirstOrDefault(s => s.Identifier == channel.ParentServerID);
                if (server != null)
                    EnsureAvatarHydrated(server);
            }

            ClearActiveConversation();
            ConversationOpened?.Invoke(this, EventArgs.Empty);
            IsLoadingConversation = true;

            List<ConversationItem> cached = _database?.Messages.Read(
                SelectedConversation,
                SettingsManager.MessagesToFetch
            );
            List<ConversationItem> items;

            if (cached != null && cached.Count > 0)
            {
                items = cached;
                IsLoadingConversation = false;
                _ = SyncMessagesInBackground(
                    SelectedConversation,
                    cached[cached.Count - 1].Identifier
                );
            }
            else
            {
                items = await Universal.Plugin.FetchMessages(
                    SelectedConversation,
                    Fetch.Newest,
                    SettingsManager.MessagesToFetch,
                    null
                );
                _database?.Messages.Write(items, SelectedConversation);
            }

            if (SelectedConversation == null)
                return;

            if (items != null && items.Count > 0)
            {
                foreach (ConversationItem item in items)
                    ActiveConversation.Add(item);

                HydrateMessageAuthors(items);

                // Back-fill PreviousMessageIdentifier
                for (int i = 0; i < ActiveConversation.Count; i++)
                {
                    if (ActiveConversation[i] is Message msg)
                    {
                        for (int j = i - 1; j >= 0; j--)
                        {
                            if (ActiveConversation[j] is Message prev)
                            {
                                msg.PreviousMessageIdentifier = prev.Author.Identifier;
                                msg.PreviousMessageIsAction = prev is ActionMessage;
                                break;
                            }
                        }
                    }
                }
            }

            SubscribeConversationCollectionChanges();

            IsLoadingConversation = false;
            ConversationLoaded?.Invoke(this, EventArgs.Empty);
        }

        private void SubscribeConversationCollectionChanges()
        {
            if (_conversationCollectionHandler != null)
                ActiveConversation.CollectionChanged -= _conversationCollectionHandler;

            Conversation currentConv = SelectedConversation;

            _conversationCollectionHandler = (s, args) =>
            {
                if (IsLoadingConversation)
                    return;
                if (args.Action != NotifyCollectionChangedAction.Add)
                    return;

                foreach (var addedItem in args.NewItems)
                {
                    if (!(addedItem is Message message))
                        continue;

                    if (
                        message.Author.Identifier == Universal.CurrentUser?.Identifier
                        && message.Identifier != null
                        && !message.Identifier.StartsWith(SKYMU_SENDING)
                    )
                    {
                        var match = FindPendingPreviewMatch(message);

                        if (match != null)
                        {
                            _pendingPreviewMessages.Remove(match.Identifier);
                            Dispatcher.UIThread.Post(() =>
                            {
                                ActiveConversation.Remove(match);
                            });
                        }
                    }

                    int idx = ActiveConversation.IndexOf(message);
                    for (int i = idx - 1; i >= 0; i--)
                    {
                        if (
                            ActiveConversation[i] is Message prev
                            && !prev.Identifier.StartsWith(SKYMU_SENDING)
                        )
                        {
                            message.PreviousMessageIdentifier = prev.Author.Identifier;
                            message.PreviousMessageIsAction = prev is ActionMessage;
                            break;
                        }
                    }

                    if (
                        message.Author.Identifier != Universal.CurrentUser?.Identifier
                        && IsWindowActive
                        && !_synchronizing
                    )
                    {

                    }
                }

                ConversationItemChanged?.Invoke(this, EventArgs.Empty);
            };

            ActiveConversation.CollectionChanged += _conversationCollectionHandler;
        }

        private static void ApplyReactionUpdate(Message message, MessageReaction reaction, bool added)
        {
            if (message == null || reaction == null)
                return;
            if (message.Reactions == null)
                message.Reactions = new ObservableCollection<MessageReaction>();

            MessageReaction existing = message.Reactions.FirstOrDefault(r =>
                string.Equals(r.EmojiId, reaction.EmojiId, StringComparison.Ordinal)
                && string.Equals(r.Emoji, reaction.Emoji, StringComparison.Ordinal)
                && r.IsCustom == reaction.IsCustom);

            if (added)
            {
                if (existing == null)
                {
                    reaction.Count = Math.Max(1, reaction.Count);
                    message.Reactions.Add(reaction);
                }
                else
                {
                    existing.Count = existing.Count + Math.Max(1, reaction.Count);
                    if (reaction.Me)
                        existing.Me = true;
                }
            }
            else
            {
                if (existing != null)
                {
                    existing.Count = Math.Max(0, existing.Count - Math.Max(1, reaction.Count));
                    if (reaction.Me)
                        existing.Me = false;
                    if (existing.Count <= 0)
                        message.Reactions.Remove(existing);
                }
            }
        }

        private Message FindPendingPreviewMatch(Message message)
        {
            return _pendingPreviewMessages.Values.LastOrDefault(p =>
                    p.Text == message.Text && HasSameFirstAttachment(p, message)
                ) ?? _pendingPreviewMessages.Values.LastOrDefault(p =>
                    HasSameFirstAttachment(p, message)
                ) ?? _pendingPreviewMessages.Values.LastOrDefault();
        }

        private bool TryReplacePendingPreview(Message message)
        {
            if (message.Author?.Identifier != Universal.CurrentUser?.Identifier)
                return false;

            Message match = FindPendingPreviewMatch(message);
            if (match == null)
                return false;

            _pendingPreviewMessages.Remove(match.Identifier);
            int index = ActiveConversation.IndexOf(match);
            if (index < 0)
                return false;

            message.PreviousMessageIdentifier = null;
            message.PreviousMessageIsAction = false;
            for (int i = index - 1; i >= 0; i--)
            {
                if (
                    ActiveConversation[i] is Message prev
                    && !prev.Identifier.StartsWith(SKYMU_SENDING)
                )
                {
                    message.PreviousMessageIdentifier = prev.Author.Identifier;
                    message.PreviousMessageIsAction = prev is ActionMessage;
                    break;
                }
            }

            ActiveConversation[index] = message;
            ConversationItemChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }

        private void AddIncomingConversationItem(ConversationItem item)
        {
            if (item is Message message && TryReplacePendingPreview(message))
                return;
            ActiveConversation.Add(item);
        }

        private static bool HasSameFirstAttachment(Message left, Message right)
        {
            Attachment leftAttachment = left?.Attachments?.FirstOrDefault();
            Attachment rightAttachment = right?.Attachments?.FirstOrDefault();
            return leftAttachment != null && rightAttachment != null && leftAttachment.Name == rightAttachment.Name;
        }

        public void ClearActiveConversation()
        {
            ReplyTarget = null;
            FlashTarget = null;
            _pendingPreviewMessages.Clear();
            Universal.Plugin?.TypingUsersList?.Clear();

            if (_conversationCollectionHandler != null)
                ActiveConversation.CollectionChanged -= _conversationCollectionHandler;

            ActiveConversation.Clear();
            DisplayConversation.Clear();
            _conversationCollectionHandler = null;
        }

        public async Task FlashMessage(string messageId)
        {
            if (string.IsNullOrEmpty(messageId))
                return;
            Message target = null;
            for (int i = ActiveConversation.Count - 1; i >= 0; i--)
            {
                if (ActiveConversation[i] is Message m && m.Identifier == messageId)
                {
                    target = m;
                    break;
                }
            }
            if (target == null)
                return;
            for (int i = 0; i < 5; i++)
            {
                FlashTarget = target;
                await Task.Delay(120);
                FlashTarget = null;
                if (i < 4)
                    await Task.Delay(120);
            }
        }

        private async Task SyncMessagesInBackground(Conversation conversation, string afterId)
        {
            List<ConversationItem> items = await Universal.Plugin.FetchMessages(
                conversation,
                Fetch.NewestAfterIdentifier,
                SettingsManager.MessagesToFetch,
                afterId
            );

            if (items == null || items.Count == 0)
                return;
            _database?.Messages.Write(items, conversation);

            if (SelectedConversation != conversation)
                return;

            _synchronizing = true;
            foreach (ConversationItem item in items)
                ActiveConversation.Add(item);
            _synchronizing = false;
        }

        #endregion

        #region Incoming item handler

        public void HandleIncoming(MessageBottle e)
        {
            if (e is MessageRecievedBottle eR)
            {
                var conversation = ConversationList.FirstOrDefault(c =>
                    c.Identifier == eR.ConversationId
                );
                if (conversation != null)
                    Database.Messages.WriteRow(eR.Item, conversation);

                // TODO: have editing and deletion persist in database
                if (SelectedConversation?.Identifier == eR.ConversationId)
                {
                    AddIncomingConversationItem(eR.Item);
                    if (eR.Item is Message m && m.Author?.Identifier != Universal.CurrentUser?.Identifier && Universal.ActiveViewModel.IsWindowActive) SoundManager.Play("IM");
                }
                if (eR.Item is Message message)
                {
                    UpdateRecentsListOnNewMessage(
                        e.ConversationId,
                        message.Time,
                        message.Author?.Identifier == Universal.CurrentUser?.Identifier,
                        message.Identifier
                    );
                    if (message.Author?.Identifier == Universal.CurrentUser?.Identifier) return;
                    if ((SettingsManager.NotificationTrigger & NotificationTriggerType.ALL) != 0)
                    {
                        new Notification(eR);
                        return;
                    }
                    if (eR.SentInServerChannel)
                    {
                        if ((SettingsManager.NotificationTrigger & NotificationTriggerType.PING) == 0)
                            return;

                        // for server channels (guild channels), only notify if:
                        // 1. replied to
                        // 2. pinged
                        bool isReply =
                            message.ParentMessage?.Author?.Identifier
                            == Universal.CurrentUser?.Identifier;
                        bool isPing =
                            !string.IsNullOrEmpty(message.Text)
                            && !string.IsNullOrEmpty(Universal.CurrentUser?.DisplayName)
                            && message.Text.Contains($"<@{Universal.CurrentUser.DisplayName}>");

                        if (isReply || isPing)
                            new Notification(eR);
                        return;
                    }

                    if ((SettingsManager.NotificationTrigger & NotificationTriggerType.DM) != 0)
                    {
                        if (!IsConversationOpen(eR.ConversationId))
                            new Notification(eR);
                    }
                }
            }
            else if (
                e is MessageDeletedBottle eD
                && SelectedConversation?.Identifier == e.ConversationId
            )
            {
                var item = ActiveConversation.FirstOrDefault(x => x.Identifier == eD.DeletedItemId);
                if (item is Message deleted_msg)
                {
                    int index = ActiveConversation.IndexOf(deleted_msg);
                    ActiveConversation.RemoveAt(index);
                    if (SettingsManager.MessageLogger)
                    {
                        deleted_msg.Text += " ==[deleted]==";
                        ActiveConversation.Insert(index, deleted_msg);
                    }
                }
            }
            else if (
                e is MessageEditedBottle eE
                && SelectedConversation?.Identifier == e.ConversationId
            )
            {
                var index =
                    ActiveConversation
                        .Select((item, i) => new { item, i })
                        .LastOrDefault(x => x.item.Identifier == eE.OldItemId)
                        ?.i
                    ?? -1;

                if (index != -1)
                {
                    if (eE.NewItem == null)
                        return;

                    Message edited_msg = eE.NewItem as Message;
                    if (!SettingsManager.MessageLogger)
                    {
                        ActiveConversation.RemoveAt(index);
                    }

                    if (edited_msg != null)
                        edited_msg.Text += " ==[edited]==";

                    int insertIndex = Math.Min(
                        index + (SettingsManager.MessageLogger ? 1 : 0),
                        ActiveConversation.Count
                    );

                    ActiveConversation.Insert(insertIndex, eE.NewItem);
                }
            }
            else if (e is MessageReactionUpdatedBottle eReact)
            {
                Message msg = null;
                if (SelectedConversation?.Identifier == e.ConversationId)
                {
                    msg = ActiveConversation.FirstOrDefault(x => x.Identifier == eReact.MessageId) as Message;
                }
                if (msg != null)
                {
                    ApplyReactionUpdate(msg, eReact.Reaction, eReact.Added);
                    var conversation = ConversationList.FirstOrDefault(c => c.Identifier == eReact.ConversationId);
                    if (conversation != null)
                        Database.Messages.UpdateReactions(eReact.MessageId, conversation, msg.Reactions);
                }
                else
                {
                    var conversation = ConversationList.FirstOrDefault(c => c.Identifier == eReact.ConversationId);
                    if (conversation != null)
                    {
                        var stored = Database.Messages.Read(conversation).FirstOrDefault(x => x.Identifier == eReact.MessageId) as Message;
                        if (stored != null)
                        {
                            ApplyReactionUpdate(stored, eReact.Reaction, eReact.Added);
                            Database.Messages.UpdateReactions(eReact.MessageId, conversation, stored.Reactions);
                        }
                    }
                }
            }
        }


        private void UpdateRecentsListOnNewMessage(
            string conversationId,
            DateTime messageTimestamp,
            bool fromSelf,
            string messageId
        )
        {
            Conversation conversation = ResolveConversation(conversationId);
            if (conversation == null)
                return;

            conversation.LastMessageTime = messageTimestamp;
            _unread.OnMessageReceived(conversation, messageId, fromSelf);

            if (conversation is ServerChannel) return;
            CompactRecentsRefreshRequested?.Invoke(this, EventArgs.Empty);
        }

        #endregion

        #region Message sending

        public async Task SendMessage(string text)
        {
            if (string.IsNullOrEmpty(text) || SelectedConversation == null)
                return;

            StopTyping();

            Message replyTarget = ReplyTarget;
            string parentMessageId = replyTarget?.Identifier;
            if (
                !string.IsNullOrEmpty(parentMessageId)
                && parentMessageId.StartsWith(SKYMU_SENDING)
            )
                parentMessageId = null;

            string tempId = SKYMU_SENDING + "/" + Guid.NewGuid().ToString();

            bool action = text.StartsWith("/me ");
            if (action)
                text = text.Substring(4);

            Message preview;
            if (action)
                preview = new ActionMessage(
                    tempId,
                    Universal.CurrentUser,
                    DateTime.Now,
                    text,
                    null,
                    replyTarget
                );
            else
                preview = new Message(
                    tempId,
                    Universal.CurrentUser,
                    DateTime.Now,
                    text,
                    null,
                    replyTarget
                );

            _pendingPreviewMessages[tempId] = preview;
            ActiveConversation.Add(preview);

            while (_pendingPreviewMessages.Count > MaxPendingPreviews)
            {
                var oldest = _pendingPreviewMessages.Values.FirstOrDefault();
                if (oldest == null)
                    break;
                _pendingPreviewMessages.Remove(oldest.Identifier);
                ActiveConversation.Remove(oldest);
            }

            bool sent = false;
            try
            {
                SoundManager.Play("IM_SENT");
                sent = await Universal.Plugin.SendMessage(
                    SelectedConversation,
                    text,
                    null,
                    parentMessageId,
                    action
                );
            }
            catch { }

            if (sent && ReferenceEquals(ReplyTarget, replyTarget))
                ReplyTarget = null;

            if (!sent)
            {
                if (_pendingPreviewMessages.TryGetValue(tempId, out var pending))
                {
                    _pendingPreviewMessages.Remove(tempId);
                    Dispatcher.UIThread.Post(() =>
                    {
                        ActiveConversation.Remove(pending);
                    }
                    );
                }
                Universal.ShowMessage("Error sending message.");
            }
        }

        #endregion

        #region Sidebar tab data helpers

        // TODO: Do this via data binding! These helpers are temporary.

        public IList<object> GetConversationList() // this is not async because the conversation list is never lazy-loaded
        {
            return GroupByDate(ConversationList)
                .Cast<object>()
                .ToList();
        }

        public async Task<List<Server>> GetServerList()
        {
            await _serversLoadedSource.Task;

            foreach (var server in ServerList)
            {
                _database.Conversations.Write(server.Channels);
                _unread.OnSessionLoaded(server.Channels);
                server.GroupedChannels = GroupByCategory(
                    server.Channels,
                    server.CategoryMap
                );
            }
            return ServerList.ToList();
        }

        #endregion

        #region Sign out


        public void InitiateSignOut(bool purge = false)
        {
            LoginViewModel.ForceLoginPromptThisTime = true; // we don't want to sign out only for it to throw us back into the account, creating a loop
            if (purge) // if we want to delete the credentials
                CredentialManager.Purge(Universal.CurrentUser, Universal.Plugin.InternalName);
            SoundManager.Play("LOGOUT");
            Universal.SignedIn = false;
            Notification.Clear();
            StopBackgroundWork();
            SignOutRequested?.Invoke(this, new EventArgs());
            _ = DirectoryAPI.StopPolling();
        }
        #endregion

        #region User count API

        private async Task SkymuApiStatusHandler()
        {
            if (SettingsManager.DisableSWS || _disposed)
                return;
            await DirectoryAPI.GenerateUID();
            if (_disposed)
                return;
            await DirectoryAPI.SetUserStatus(
                true,
                Universal.CurrentUser?.DisplayName,
                Universal.CurrentUser?.Username,
                Universal.CurrentUser?.Identifier
            );
            if (_disposed)
                return;
            await DirectoryAPI.StartPolling();

            CancellationToken token;
            lock (_backgroundGate)
            {
                if (_disposed)
                {
                    _ = DirectoryAPI.StopPolling();
                    return;
                }

                var previous = _pingCts;
                _pingCts = new CancellationTokenSource();
                previous?.Cancel();
                previous?.Dispose();
                token = _pingCts.Token;

                if (_userCountHandler != null)
                    DirectoryAPI.UserCountUpdated -= _userCountHandler;

                _userCountHandler = count =>
                {
                    if (_disposed)
                        return;
                    string text = Universal.Lang.Format("sTOTAL_USERS_ONLINE", count);
                    UserCountText = text;
                    UserCountUpdated?.Invoke(text);
                };
                DirectoryAPI.UserCountUpdated += _userCountHandler;
            }
            _ = PingLoop(token);
        }

        private async Task PingLoop(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(45000, token).ConfigureAwait(false);
                    await DirectoryAPI.PingServer().ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch { }
            }
        }

        #endregion

        #region From HeadHelper.cs

        public ObservableCollection<object> GroupByDate(
            IEnumerable<Conversation> conversations,
            bool preserveOrder = false
        )
        {
            var result = new ObservableCollection<object>();

            if (conversations == null)
                return result;

            var list = conversations.ToList();

            if (list.Count == 0)
                return result;

            var sorted = preserveOrder
                ? list
                : list.OrderByDescending(c => c.LastMessageTime).ToList();

            var groups = sorted
                .GroupBy(c => GetDateKey(c.LastMessageTime))
                .ToDictionary(g => g.Key, g => g.ToList());

            var reference = list.Max(c => c.LastMessageTime);

            var sortedKeys = groups
                .Keys.OrderByDescending(k => ParseDateKey(k, reference))
                .ToList();

            foreach (var key in sortedKeys)
            {
                var sample = groups[key][0].LastMessageTime;
                var full = sample.ToString("dddd, MMMM d, yyyy", CultureInfo.CurrentCulture);
                var relative =
                    key == Universal.Lang["sTODAY"] || key == Universal.Lang["sYESTERDAY"];

                result.Add(
                    new DateHeaderItem
                    {
                        DateText = key,
                        BoldText = relative ? key : full,
                        NormalText = relative ? " " + full : string.Empty,
                    }
                );

                foreach (var convo in groups[key])
                    result.Add(convo);
            }

            return result;
        }

        private string GetDateKey(DateTime dt)
        {
            var today = DateTime.Today;

            var dateOnly = dt.Date;

            if (dateOnly == today)
                return Universal.Lang["sTODAY"];

            if (dateOnly == today.AddDays(-1))
                return Universal.Lang["sYESTERDAY"];

            return dt.ToString("dddd, MMMM d, yyyy", CultureInfo.CurrentCulture);
        }

        private DateTime ParseDateKey(string key, DateTime reference)
        {
            var today = DateTime.Today;

            if (key == Universal.Lang["sTODAY"])
                return today;

            if (key == Universal.Lang["sYESTERDAY"])
                return today.AddDays(-1);

            if (
                DateTime.TryParseExact(
                    key,
                    "dddd, MMMM d, yyyy",
                    CultureInfo.CurrentCulture,
                    DateTimeStyles.None,
                    out DateTime parsed
                )
            )
                return parsed;

            return reference;
        }

        public ObservableCollection<object> GroupByCategory(
    List<ServerChannel> channels,
    Dictionary<string, string> categoryMap
)
        {
            var result = new ObservableCollection<object>();

            if (channels == null || channels.Count == 0)
                return result;

            var uncategorized = channels
                .Where(c => string.IsNullOrEmpty(c.CategoryID))
                .OrderBy(c => c.Position);

            foreach (var channel in uncategorized)
                result.Add(channel);

            var categorized = channels
                .Where(c => !string.IsNullOrEmpty(c.CategoryID))
                .GroupBy(c => c.CategoryID)
                .Select(g => new
                {
                    CategoryId = g.Key,

                    Channels = g.OrderBy(c => c.Position).ToList(),

                    Position = g.Min(c => c.Position),
                })
                .OrderBy(g => g.Position);

            foreach (var group in categorized)
            {
                string categoryName =
                    categoryMap != null && categoryMap.TryGetValue(group.CategoryId, out var name)
                        ? name
                        : "Unknown Category";

                result.Add(new CategoryHeaderItem { CategoryName = categoryName });

                foreach (var channel in group.Channels)
                    result.Add(channel);
            }

            return result;
        }

        #endregion

        public void ShowAddContactWindow()
        {
            if (Universal.Plugin is IListManagement)
            {
                new AddContact().ShowWindow();
            }
            else
            {
                SoundManager.Play("CALL_ERROR1");
                Universal.ShowMessage(VONAGE_CONTACT, VONAGE_CAPTION);
            }
        }

        public void ShowCallPhones()
        {
            SoundManager.Play("CALL_ERROR1");
            Universal.ShowMessage(VONAGE, VONAGE_CAPTION);
        }

        public void InformDND()
        {
            if (SettingsManager.InformDND != true)
                Dispatcher.UIThread.Post(() =>
                    new Dialog(
                        SkinnedWindow.IconType.Information,
                        Universal.Lang["sINFORM_DND"],
                        Universal.Lang["sINFORM_DND_CAP"],
                        Universal.Lang["sINFORM_DND_TITLE"],
                        brText: "OK",
                        cbEnabled: true,
                        onClosing: (s, e) =>
                        {
                            if (((Dialog)s).IsCheckBoxTicked())
                            {
                                SettingsManager.InformDND = true;
                                SettingsManager.Save();
                            }
                        }
                    ).Show()
                );
        }

        public async Task SendFile()
        {
            if (SelectedConversation == null) return;

            var window = AvaloniaHelpers.GetMainWindow();
            if (window == null) return;

            var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = Universal.Lang.Format("sF_MULTICHAT_SENDFILE_MULTI_CAPTION", SelectedConversation.DisplayName),
                AllowMultiple = false
            });

            if (files.Count == 0) return;

            var picked = files[0];
            string fileName = picked.Name;

            byte[] data;
            using (var stream = await picked.OpenReadAsync())
            using (var ms = new MemoryStream())
            {
                await stream.CopyToAsync(ms);
                data = ms.ToArray();
            }

            await SendAttachment(data, fileName);
        }

        public async Task SendAttachment(byte[] data, string fileName)
        {
            if (data == null || SelectedConversation == null)
                return;

            await UploadAttachment(new Attachment(data, fileName ?? "file"));
        }

        private async Task UploadAttachment(Attachment attachment)
        {
            Conversation conversation = SelectedConversation;
            if (conversation == null || attachment == null)
                return;

            StopTyping();

            string tempId = SKYMU_SENDING + "/" + Guid.NewGuid().ToString();
            var preview = new Message(
                tempId,
                Universal.CurrentUser,
                DateTime.Now,
                null,
                new[] { attachment },
                null
            );

            attachment.IsUploading = true;
            attachment.UploadProgress = 0;

            _pendingPreviewMessages[tempId] = preview;
            ActiveConversation.Add(preview);

            while (_pendingPreviewMessages.Count > MaxPendingPreviews)
            {
                var oldest = _pendingPreviewMessages.Values.FirstOrDefault();
                if (oldest == null)
                    break;
                _pendingPreviewMessages.Remove(oldest.Identifier);
                ActiveConversation.Remove(oldest);
            }

            using (var cts = new CancellationTokenSource())
            {
                attachment.CancelUpload = () => cts.Cancel();

                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
                EventHandler tickHandler = (_, _) =>
                {
                    if (attachment.IsUploading && attachment.UploadProgress < 90)
                        attachment.UploadProgress = Math.Min(90, attachment.UploadProgress + 2);
                };
                timer.Tick += tickHandler;
                timer.Start();

                bool sent = false;
                bool cancelled = false;
                try
                {
                    sent = await Universal.Plugin.SendMessage(conversation, null, attachment, null, false, cts.Token);
                }
                catch (OperationCanceledException)
                {
                    cancelled = true;
                }
                catch { }

                timer.Stop();
                timer.Tick -= tickHandler;

                cancelled |= cts.IsCancellationRequested;
                sent = sent && !cancelled;

                attachment.CancelUpload = null;
                attachment.UploadProgress = sent ? 100 : 0;
                attachment.IsUploading = false;



                if (sent)
                {
                    SoundManager.Play("FT_COMPLETE");
                    await Task.Delay(200);
                }
                else SoundManager.Play("FT_FAILED");

                RemovePendingPreview(tempId, preview);

                if (!sent && !cancelled)
                    Universal.ShowMessage("Error sending message.");
            }
        }

        private void RemovePendingPreview(string identifier, Message preview)
        {
            _pendingPreviewMessages.Remove(identifier);
            Dispatcher.UIThread.Post(() => ActiveConversation.Remove(preview));
        }

        public DateTime lastTypingActivity = DateTime.MinValue;

        public void SubscribeTypingIndicator()
        {
            CancellationToken token;
            lock (_backgroundGate)
            {
                if (_typingIndicatorSubscribed || _disposed)
                    return;
                var plugin = Universal.Plugin;
                var typingList = plugin?.TypingUsersList;
                if (typingList == null)
                    return;

                _typingIndicatorSubscribed = true;
                _typingUsersHandler = (s, e) => RefreshTypingState();
                _typingUsersPlugin = plugin;
                typingList.CollectionChanged += _typingUsersHandler;

                _typingLoopCts?.Dispose();
                _typingLoopCts = new CancellationTokenSource();
                token = _typingLoopCts.Token;
            }
            _ = TypingLoop(token);
        }

        private async Task TypingLoop(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    await Task.Delay(500, token).ConfigureAwait(false);
                    if ((DateTime.UtcNow - lastTypingActivity).TotalMilliseconds < 500)
                        StartTyping();
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        private void RefreshTypingState()
        {
            if (_disposed)
                return;
            int count = Universal.Plugin.TypingUsersList.Count;
            if (count <= 0)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (_disposed)
                        return;
                    IsTypingVisible = false;
                    TypingText = string.Empty;
                }
                );
                return;
            }
            string text;
            switch (count)
            {
                case 1:
                    text = $"{Universal.Plugin.TypingUsersList[0].DisplayName} is typing...";
                    break;
                case 2:
                    text = $"{Universal.Plugin.TypingUsersList[0].DisplayName} and {Universal.Plugin.TypingUsersList[1].DisplayName} are typing...";
                    break;
                case 3:
                    text =
                        $"{Universal.Plugin.TypingUsersList[0].DisplayName}, {Universal.Plugin.TypingUsersList[1].DisplayName}, and {Universal.Plugin.TypingUsersList[2].DisplayName} are typing...";
                    break;
                default:
                    text = "Multiple people are typing...";
                    break;
            }
            Dispatcher.UIThread.Post(() =>
            {
                if (_disposed)
                    return;
                TypingText = text;
                IsTypingVisible = true;
            }
            );
        }

        public void StopTyping()
        {
            _typingTimer?.Change(0, Timeout.Infinite);
        }

        public void StartTyping()
        {
            if (_disposed)
                return;
            _typingTimer?.Change(Universal.Plugin.TypingTimeout, Timeout.Infinite);
            if (!_typingActive)
            {
                Universal.Plugin.SetTyping(SelectedConversation?.Identifier, true);
                _typingRepeatTimer?.Change(Universal.Plugin.TypingRepeat, Universal.Plugin.TypingRepeat);
                _typingActive = true;
            }
        }

        public Task RunSpeedTest() => RunSpeedTest(Universal.SkymuHttpClient);

        public async Task RunSpeedTest(HttpClient client)
        {
            const string TEST_URL = "https://speed.cloudflare.com/__down?bytes=3485760";
            const string PREFIX = "network-";

            var cts = new CancellationTokenSource();
            var token = cts.Token;

            var animTask = Task.Run(
                async () =>
                {
                    int idx = 0;
                    while (!token.IsCancellationRequested)
                    {
                        string uri =
                            "Themeable/main_"
                            + PREFIX
                            + (idx + 1)
                            + ".png";
                        SpeedTestIconUpdated?.Invoke(uri);
                        idx = (idx + 1) % 5;
                        await Task.Delay(100);
                    }
                }
            );

            string final = PREFIX;
            try
            {
                var sw = Stopwatch.StartNew();
                var data = await client.GetByteArrayAsync(TEST_URL);
                sw.Stop();
                double mbps = data.Length * 8.0 / 1_000_000 / sw.Elapsed.TotalSeconds;
                final += mbps >= 50 ? "5"
                       : mbps >= 20 ? "4"
                       : mbps >= 10 ? "3"
                       : mbps >= 5 ? "2"
                       : "1";
            }
            catch
            {
                final += "none";
            }
            finally
            {
                cts.Cancel();
                await animTask;
            }

            SpeedTestIconUpdated?.Invoke(
                "Themeable/main_" + final + ".png"
            );
        }

        public bool CheckCallEligibility(Conversation c)
        {
            if (Universal.CallPlugin == null)
                return false;

            bool e = c is DirectMessage
                || c is Group
                || (c is ServerChannel sc && sc.ChannelType == ChannelType.Voice);

            if (!e)
                Universal.ShowMessage("The conversation you are trying to call is of an ineligible type.", "Cannot start call", SkinnedWindow.IconType.GroupCall);
            return e;
        }

        public void HandleVideoCall()
        {
            Universal.NotImplemented("Video calling");
        }

        public IEnumerable<(string key, string filename)> GetUniqueEmojiList()
        {
            return Formatting.EmojiDictionary
                .Map.GroupBy(kvp => kvp.Value)
                .Select(g => g.First())
                .Select(kvp => (kvp.Key, kvp.Value));
        }

        public PresenceStatus GetConnectionStatusFromName(string menuItemName)
        {
            PresenceStatus status;
            switch (menuItemName)
            {
                case "online":
                    status = PresenceStatus.Online;
                    break;
                case "offline":
                    status = PresenceStatus.Offline;
                    break;
                case "invisible":
                    status = PresenceStatus.Invisible;
                    break;
                case "away":
                    status = PresenceStatus.Away;
                    break;
                case "dnd":
                    status = PresenceStatus.DoNotDisturb;
                    break;
                case "call_forwarding":
                    Universal.NotImplemented(
                        Universal.Lang["sF_OPTIONS_PAGE_FORWARDINGANDVOICEMAIL"]
                    );
                    status = PresenceStatus.Unknown;
                    break;
                default:
                    status = PresenceStatus.Unknown;
                    break;
            }
            return status;
        }
    }
}
