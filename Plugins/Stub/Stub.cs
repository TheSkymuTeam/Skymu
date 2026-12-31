/*==========================================================*/
// Stub plugin copyright (C) The Skymu Team, 2026.
/*==========================================================*/
// License: https://opensource.org/license/mit
// SPDX-License-Identifier: MIT
/*==========================================================*/

// Type "Call me!" without the quotes to get called by the active conversation

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;
using NLayer.NAudioSupport;
using Yggdrasil;
using Yggdrasil.Bottles;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Stub
{
    public class Core : ICore, ICall, IListManagement, IExtras, IUnread, ICallParticipants
    {
        #region Variables

        public event EventHandler<DialogBottle> DialogTube;
        public event EventHandler<MessageBottle> MessageTube;
        public event EventHandler<ListBottle> ListTube;
        public event EventHandler<UnreadBottle> UnreadTube;
        public string Name
        {
            get { return "Stub plugin"; }
        }
        public string InternalName
        {
            get { return "stub"; }
        }
        public bool SupportsServers
        {
            get { return true; }
        }

        public AuthTypeInfo[] AuthenticationTypes
        {
            get { return new[] { new AuthTypeInfo(AuthenticationMethod.Token, "Fancy a stub username?") }; }
        }

        public ObservableCollection<User> TypingUsersList { get; private set; } = new ObservableCollection<User>();

        private SynchronizationContext _uiContext;
        private Conversation _currentConversation;
        private User Me;
        private CancellationTokenSource _backgroundCts = new CancellationTokenSource();
        private readonly object _backgroundLock = new object();
        private readonly List<Task> _backgroundTasks = new List<Task>();
        private readonly object _audioLock = new object();
        private readonly object _presenceLock = new object();
        private volatile bool _disposed;
        private readonly object _callLock = new object();
        private readonly List<CallSession> _callStates = new List<CallSession>();

        private sealed class CallSession
        {
            public readonly TaskCompletionSource<bool> Waiter = new TaskCompletionSource<bool>();
            public Thread Thread;
            public ActiveCall Call;
            public FileStream Stream;
            public ManagedMpegStream Reader;
            public WaveOutEvent Output;
        }

        #endregion

        // Also called on logout
        public void Dispose()
        {
            lock (_presenceLock)
            {
                if (_disposed)
                    return;
                _disposed = true;
                presenceTimer?.Change(Timeout.Infinite, Timeout.Infinite);
                presenceTimer?.Dispose();
                presenceTimer = null;
            }

            _backgroundCts?.Cancel();
            List<Task> tasks;
            lock (_backgroundLock)
            {
                tasks = _backgroundTasks.ToList();
                _backgroundTasks.Clear();
            }
            foreach (var task in tasks)
            {
                try
                {
                    task.Wait(TimeSpan.FromSeconds(1));
                }
                catch { }
            }
            _backgroundCts?.Dispose();
            _backgroundCts = null;

            List<Thread> threads;
            lock (_callLock)
            {
                threads = _callStates.Select(s => s.Thread).Where(t => t != null).ToList();
            }

            CleanupAudio();

            foreach (var thread in threads)
            {
                try
                {
                    thread.Join(TimeSpan.FromSeconds(2));
                }
                catch { }
            }

            _currentConversation = null;
            _uiContext = null;
        }

        private void CleanupCall(CallSession state)
        {
            if (state == null)
                return;
            lock (_audioLock)
            {
                var output = state.Output;
                state.Output = null;
                if (output != null)
                {
                    try
                    {
                        output.Stop();
                    }
                    catch { }
                    try
                    {
                        output.Dispose();
                    }
                    catch { }
                }

                var reader = state.Reader;
                state.Reader = null;
                try
                {
                    reader?.Dispose();
                }
                catch { }

                var stream = state.Stream;
                state.Stream = null;
                try
                {
                    stream?.Dispose();
                }
                catch { }
            }
        }

        private void RemoveCallSession(CallSession state)
        {
            lock (_callLock)
            {
                _callStates.Remove(state);
            }
        }

        private void CleanupAudio()
        {
            List<CallSession> states;
            lock (_callLock)
            {
                states = _callStates.ToList();
                _callStates.Clear();
            }
            foreach (var state in states)
            {
                state.Waiter.TrySetResult(false);
                CleanupCall(state);
            }
        }

        private void TrackBackgroundTask(Task task)
        {
            lock (_backgroundLock)
            {
                if (_disposed)
                {
                    _backgroundCts?.Cancel();
                    return;
                }
                _backgroundTasks.RemoveAll(t => t.IsCompleted);
                _backgroundTasks.Add(task);
            }
        }

        public Task PopulateAvatarImage(Metadata owner) => Task.CompletedTask;

        public Task<LoginResult> Authenticate(AuthenticationMethod authType, string username, string password = null)
        {
            Me = new User(username, username, username);
            MessageTube.Invoke(
                this,
                new MessageRecievedBottle("13414", new Message("20202", users[0], new DateTime(2025, 4, 30, 8, 14, 0), "Hello"), false)
            );
            return Task.FromResult(LoginResult.Success);
        }

        public Task<LoginResult> Authenticate(SavedCredential autoLoginCredentials)
        {
            Me = autoLoginCredentials.User;
            return Task.FromResult(LoginResult.Success);
        }

        public Task<LoginResult> AuthenticateTwoFA(string code)
        {
            return Task.FromResult(LoginResult.Success);
        }

        public Task<SavedCredential> StoreCredential()
        {
            return Task.FromResult(new SavedCredential(Me, "stub", AuthenticationMethod.Token, InternalName));
        }

        public Task<string> GetQRCode()
        {
            return Task.FromResult(string.Empty);
        }

        public Task<bool> SendMessage(
            Conversation conversation,
            string text,
            Attachment attachment,
            string parent_message_identifier,
            bool action,
            CancellationToken cancellationToken = default
        )
        {
            if (_disposed)
                return Task.FromResult(false);

            // Invoke a call
            if (text == "Call me!")
            {
                Conversation caller;
                if (_currentConversation is DirectMessage dm)
                    caller = new DirectMessage(dm.Partner, 0, "TotallyRandomIncomingCall");
                else if (_currentConversation is Group group)
                    caller = group;
                else
                    return Task.FromResult(false);
                IncomingCallTube?.Invoke(this, new CallBottle(caller, CallState.Ringing));
                return Task.FromResult(true);
            }
            if (text != null)
            {
                if (attachment != null)
                    DialogTube?.Invoke(
                        this,
                        new DialogBottle(DialogType.Warning, (action ? "Action message" : "Message") + " with text and attachment sent.")
                    );
                else
                    DialogTube?.Invoke(
                        this,
                        new DialogBottle(DialogType.Warning, "Text-only " + (action ? "action" : "") + " message sent.")
                    );
            }
            else
                DialogTube?.Invoke(this, new DialogBottle(DialogType.Warning, "Attachment-only message sent."));
            if (parent_message_identifier != null)
                DialogTube?.Invoke(this, new DialogBottle(DialogType.Warning, "Message references a parent."));
            TypingUsersList.Clear();
            TypingUsersList.Add(new User("Among us", "20202", "20202"));
            TypingUsersList.Add(new User("omega", "20203", "20203"));
            TypingUsersList.Add(new User("patricktbp", "20204", "20204"));
            TypingUsersList.Add(new User("coni", "20200", "20200"));
            TypingUsersList.Add(new User("HUBAXE", "20205", "20205"));

            var token = _backgroundCts?.Token ?? default;
            if (token.IsCancellationRequested)
                return Task.FromResult(false);

            var task = Task.Run(
                async () =>
                {
                    try
                    {
                        await Task.Delay(3000, token);
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }
                    if (token.IsCancellationRequested || _disposed)
                        return;

                    MessageTube?.Invoke(
                        this,
                        new MessageRecievedBottle(
                            conversation.Identifier,
                            action
                                ? new ActionMessage(conversation.Identifier, Me, DateTimeOffset.UtcNow.DateTime, text)
                                : new Message(conversation.Identifier, Me, DateTimeOffset.UtcNow.DateTime, text),
                            false
                        )
                    );
                },
                token
            );
            TrackBackgroundTask(task);

            return Task.FromResult(true);
        }

        public Task<bool> EditMessage(Conversation conversation, string messageId, string newText)
        {
            DialogTube?.Invoke(this, new DialogBottle(DialogType.Warning, "Message editing is not implemented."));
            return Task.FromResult(false);
        }

        public Task<bool> DeleteMessage(Conversation conversation, string messageId)
        {
            DialogTube?.Invoke(this, new DialogBottle(DialogType.Warning, "Message deletion is not implemented."));
            return Task.FromResult(false);
        }

        public Task<List<ConversationItem>> FetchMessages(Conversation conversation, Fetch fetch_type, int message_count, string identifier)
        { // THIS IS STUB CODE. THIS IS NOT A REPLICATION OF HOW THE INTERFACE IS SUPPOSED TO WORK.
            _currentConversation = conversation;
            TypingUsersList.Clear();
            List<ConversationItem> messages = new List<ConversationItem>();

            #region Dummy messages (Imported)

            messages.Add(
                new Message(
                    "20201",
                    new User("Markdown Test", "Markdown Test", "Markdown Test"),
                    new DateTime(2025, 4, 30, 8, 9, 0),
                    "# Heading 1\n## Heading 2\n### Heading 3\n\n**Bold**, *italic*, ***bold italic***, ~~strikethrough~~, __underline__, and `inline "
                        + "code`.\nEscaped characters: \\*not italic\\*, \\`not code\\`, \\# not a heading.\n\n> A blockquote with **bold** inside it.\n> It "
                        + "continues on a second line.\n\n- Bullet one\n- Bullet two\n  - Nested bullet\n    - Deeply nested bullet\n- Bullet three\n\n1. "
                        + "First\n2. Second\n3. Third\n\n- [x] Done task\n- [ ] Open task\n\n| Feature | Supported | Notes |\n|---------|:---------:|-------"
                        + "|\n| Tables  | ?         | Aligned columns |\n| Code    | ?         | Fenced and inline |\n\n```csharp\npublic static int Add(int "
                        + "a, int b)\n{\n    // A fenced code block\n    return a + b;\n}\n```\n\nLinks: [Skymu](https://skymu.app), a bare URL "
                        + "https://skymu.app/downloads, and an autolink <https://github.com/TheSkymuTeam/Skymu>.\n\n---\n\nDiscord-style extras: ||spoiler text||"
                        + ", @user mention, #channel mention, and emoji 😀 🎉 💀.\n\nLast line: a very long unbroken-ish paragraph to test wrapping. Lorem ipsum"
                        + " dolor sit amet, consectetur adipiscing elit, sed do eiusmod tempor incididunt ut labore et dolore magna aliqua. Ut enim ad minim veniam"
                        + ", quis nostrud exercitation ullamco laboris nisi ut aliquip ex ea commodo consequat."
                )
            );

            messages.Add(
                new Message(
                    "20205",
                    new User("Narrator", "Narrator", "Narrator"),
                    new DateTime(2025, 4, 30, 8, 10, 30),
                    "==**The below text is a real conversation. Some parts have been redacted.**=="
                )
            );
            messages.Add(
                new Message(
                    "20202",
                    new User("Nova", "Nova", "Nova"),
                    new DateTime(2025, 4, 30, 8, 10, 0),
                    "i play genshin impact on the steam deck it doesnt ban you tho 💀"
                )
            );
            messages.Add(new Message("20203", new User("omega", "omega", "omega"), new DateTime(2025, 4, 30, 8, 10, 10), "no commen"));
            messages.Add(
                new Message("20204", new User("Nova", "Nova", "Nova"), new DateTime(2025, 4, 30, 8, 10, 20), "bro\nits a fucking game")
            );
            messages.Add(new Message("20205", new User("omega", "omega", "omega"), new DateTime(2025, 4, 30, 8, 10, 30), "ok no comment"));
            messages.Add(
                new Message(
                    "20206",
                    new User("Nova", "Nova", "Nova"),
                    new DateTime(2025, 4, 30, 8, 10, 40),
                    "stop hating on people for playing a game"
                )
            );
            messages.Add(
                new Message("20207", new User("omega", "omega", "omega"), new DateTime(2025, 4, 30, 8, 10, 50), "i didnt say anything")
            );
            messages.Add(
                new Message(
                    "20202",
                    new User("Nova", "Nova", "Nova"),
                    new DateTime(2025, 4, 30, 8, 11, 0),
                    "nah but you fucking implied it"
                )
            );
            messages.Add(new Message("20202", new User("omega", "omega", "omega"), new DateTime(2025, 4, 30, 8, 11, 10), "no?"));
            messages.Add(
                new Message(
                    "20202",
                    new User("Nova", "Nova", "Nova"),
                    new DateTime(2025, 4, 30, 8, 11, 20),
                    "fucking hate people like you unironically dude \"... no comment\" its a fucking game. i dont spend money on it and i like doing the quests. its the same as ZZZ\nyou have no fucking excuse to hate on a game\nunless its shit like concord\ngenshin impact genuinely is a decent game gameplay wise"
                )
            );
            messages.Add(
                new Message("20202", new User("omega", "omega", "omega"), new DateTime(2025, 4, 30, 8, 11, 10), "uhh i liked concord")
            );
            messages.Add(new Message("20202", new User("Nova", "Nova", "Nova"), new DateTime(2025, 4, 30, 8, 11, 10), "ok"));
            messages.Add(new Message("20202", new User("Nova", "Nova", "Nova"), new DateTime(2025, 4, 30, 8, 11, 10), "fuck you dude"));
            messages.Add(
                new Message(
                    "20202",
                    new User("patricktbp", "patricktbp", "patricktbp"),
                    new DateTime(2025, 4, 30, 8, 12, 40),
                    "holy shit stfu both of you"
                )
            );
            messages.Add(
                new Message(
                    "20202",
                    new User("Nova", "Nova", "Nova"),
                    new DateTime(2025, 4, 30, 8, 11, 10),
                    "and concord fucking flopped hard"
                )
            );
            messages.Add(
                new Message(
                    "20202",
                    new User("Nova", "Nova", "Nova"),
                    new DateTime(2025, 4, 30, 8, 11, 10),
                    "i blame little miss boone for that though"
                )
            );
            messages.Add(
                new Message(
                    "20202",
                    new User("Nova", "Nova", "Nova"),
                    new DateTime(2025, 4, 30, 8, 11, 10),
                    "that [redacted] should leave the gaming industry"
                )
            );
            messages.Add(
                new Message(
                    "20202",
                    new User("patricktbp", "patricktbp", "patricktbp"),
                    new DateTime(2025, 4, 30, 8, 13, 30),
                    "@Redacted do u wanna js go to dms\nto do this shit"
                )
            );
            messages.Add(
                new Message(
                    "20202",
                    new User("Nova", "Nova", "Nova"),
                    new DateTime(2025, 4, 30, 8, 14, 0),
                    "but seriously you have no fucking excuse to hate on genshin impact except for that fact its an anime game like most people"
                )
            );
            messages.Add(
                new Message(
                    "20202",
                    new User("Nova", "Nova", "Nova"),
                    new DateTime(2025, 4, 30, 8, 15, 0),
                    "nah i dont wanna collab on this project anymore while this piece of shit is in here unironically."
                )
            );
            messages.Add(
                new Message(
                    "20202",
                    new User("omega", "omega", "omega"),
                    new DateTime(2025, 4, 30, 8, 15, 20),
                    "bro i just said no comment on genshin impact...\nanyways"
                )
            );
            messages.Add(
                new Message("20202", new User("patricktbp", "patricktbp", "patricktbp"), new DateTime(2025, 4, 30, 8, 15, 30), "ggwp")
            );
            messages.Add(
                new Message("20202", new User("Redacted", "Redacted", "Redacted"), new DateTime(2025, 4, 30, 8, 15, 40), "man wtf")
            );

            #endregion

            return Task.FromResult(messages);
        }

        public Task<List<Server>> FetchServers()
        {
            List<Server> servers = new List<Server>();
            string id = "2132";
            servers.Add(
                new Server(
                    "Epic gamer soyciety",
                    id,
                    null,
                    null,
                    new ServerChannel[]
                    {
                        new ServerChannel("channel1", "2132/1", id, 0, ChannelType.Standard),
                        new ServerChannel("read only", "2132/2", id, 0, ChannelType.ReadOnly),
                    }.ToList()
                )
            );
            return Task.FromResult(servers);
        }

        public Task<User> GetUserInfo()
        {
            lock (_presenceLock)
            {
                if (!_disposed)
                    _uiContext = SynchronizationContext.Current;
            }
            Me.Status = "Need an Attorney? Better Call Saul! (505) 503-4455";
            Me.ConnectionStatus = PresenceStatus.Online;
            return Task.FromResult(Me);
        }

        public Task<List<DirectMessage>> FetchContacts()
        {
            List<DirectMessage> contacts = new List<DirectMessage>
            {
                new DirectMessage(new User("Skymu user 1", "u1", "u1", "hi skmuuymu", PresenceStatus.Online), 10, "u1"),
                new DirectMessage(new User("Skymu user 2", "u2", "u2", "HELLO", PresenceStatus.Away), 0, "u2"),
            };
            return Task.FromResult(contacts);
        }

        public Task<bool> MarkAsRead(Conversation conversation, string seenUpToMessageId = null)
        {
            if (conversation == null)
                return Task.FromResult(false);

            conversation.UnreadCount = 0;
            UnreadTube?.Invoke(this, new UnreadBottle(conversation.Identifier, 0));
            return Task.FromResult(true);
        }

        public Task<List<Conversation>> FetchConversations()
        {
            List<Conversation> conversations = new List<Conversation>();

            int dayOffset = 0;
            foreach (var user in users)
            {
                DateTime messageTime;
                if (dayOffset <= 2)
                {
                    messageTime = DateTime.Now.AddMinutes(-rand.Next(1, 360));
                }
                else if (dayOffset == 3)
                {
                    messageTime = DateTime.Now.AddDays(-1).AddHours(-rand.Next(0, 12));
                }
                else
                {
                    messageTime = DateTime.Now.AddDays(-(dayOffset - 2)).AddHours(-rand.Next(0, 12));
                }
                conversations.Add(new DirectMessage(user, rand.Next(0, 5), rand.Next(100, 5000).ToString(), messageTime));
                dayOffset++;
            }

            conversations.Add(new Group("Giga based coalition", "067", users.Length, users, null, DateTime.Now.AddHours(-1)));

            lock (_presenceLock)
            {
                if (!_disposed && presenceTimer == null)
                    presenceTimer = new Timer(UpdatePresence, null, 0, 500);
            }

            return Task.FromResult(conversations);
        }

        public ClickableConfiguration[] ClickableConfigurations
        {
            get
            {
                return new ClickableConfiguration[]
                {
                    new ClickableConfiguration(ClickableItemType.User, "<@!", ">"),
                    new ClickableConfiguration(ClickableItemType.User, "<@", ">"),
                    new ClickableConfiguration(ClickableItemType.ServerRole, "<@&", ">"),
                    new ClickableConfiguration(ClickableItemType.ServerChannel, "<#", ">"),
                };
            }
        }

        public Task<bool> SetMood(string status)
        {
            return Task.FromResult(true);
        }

        public Task<bool> SetConnectionStatus(PresenceStatus status)
        {
            Me.ConnectionStatus = status;
            return Task.FromResult(true);
        }

        public int TypingTimeout => 5000;
        public int TypingRepeat => 9000;

        public Task<bool> SetTyping(string idenfitier, bool typing)
        {
            return Task.FromResult(false);
        }

        #region Calls
        // remove this entire region and remove ICall among some others to disable

        private WaveOutEvent WaveDispenser()
        {
            return new WaveOutEvent();
        }

        // Call will be picked up as soon as something is returned
        public async Task<ActiveCall> StartCall(Conversation conversation, bool is_video_call, bool start_muted)
        {
            if (_disposed)
                return null;

            var state = new CallSession();
            lock (_callLock)
            {
                if (_disposed)
                    return null;
                _callStates.Add(state);
            }

            var token = _backgroundCts?.Token ?? default;

            string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);

            string path = Path.Combine(dir, "WebiWabo.mp3");

            try
            {
                state.Stream = File.OpenRead(path);
                state.Reader = new ManagedMpegStream(state.Stream);
                state.Output = WaveDispenser();

                var silence = new SilenceProvider(new WaveFormat(48000, 16, 2));

                state.Output.Init(silence);
                state.Output.Play();
            }
            catch
            {
                state.Waiter.TrySetResult(false);
                RemoveCallSession(state);
                CleanupCall(state);
                return null;
            }

            if (_disposed)
            {
                state.Waiter.TrySetResult(false);
                RemoveCallSession(state);
                CleanupCall(state);
                return null;
            }

            var thread = new Thread(_ =>
            {
                try
                {
                    Thread.Sleep(3200);
                    state.Waiter.TrySetResult(true);
                }
                catch { }
            })
            {
                IsBackground = true,
            };
            lock (_callLock)
            {
                state.Thread = thread;
            }
            thread.Start();

            try
            {
                if (await Task.WhenAny(state.Waiter.Task, Task.Delay(TimeSpan.FromSeconds(5), token)) != state.Waiter.Task)
                {
                    RemoveCallSession(state);
                    CleanupCall(state);
                    return null;
                }
            }
            catch (OperationCanceledException)
            {
                RemoveCallSession(state);
                CleanupCall(state);
                return null;
            }

            bool cont = await state.Waiter.Task;
            if (!cont || _disposed)
            {
                RemoveCallSession(state);
                CleanupCall(state);
                return null;
            }

            bool failed = false;
            try
            {
                lock (_audioLock)
                {
                    if (_disposed || state.Reader == null)
                    {
                        failed = true;
                    }
                    else
                    {
                        var oldOutput = state.Output;
                        state.Output = null;
                        try
                        {
                            oldOutput?.Stop();
                        }
                        catch { }
                        try
                        {
                            oldOutput?.Dispose();
                        }
                        catch { }

                        var nextOutput = WaveDispenser();
                        nextOutput.Init(state.Reader);
                        nextOutput.Play();
                        state.Output = nextOutput;
                    }
                }
            }
            catch
            {
                failed = true;
            }

            if (failed)
            {
                RemoveCallSession(state);
                CleanupCall(state);
                return null;
            }

            var activeCall = new ActiveCall("STUBCALL", conversation, is_video_call, new User[0]);

            bool disposed;
            lock (_callLock)
            {
                disposed = _disposed;
                if (!disposed)
                    state.Call = activeCall;
            }
            if (disposed)
            {
                CleanupCall(state);
                return null;
            }

            if (conversation is Group group)
                TrackBackgroundTask(Task.Run(() => SimulateParticipants(state, group, token)));

            return activeCall;
        }

        private async Task SimulateParticipants(CallSession state, Group group, CancellationToken token)
        {
            var joined = new List<User>();
            try
            {
                foreach (var member in group.Members.Where(m => m.Identifier != Me.Identifier).Distinct())
                {
                    await Task.Delay(1500, token);
                    if (!PublishParticipants(state, group, joined.Append(member)))
                        return;
                    joined.Add(member);
                }

                if (joined.Count < 2)
                    return;
                await Task.Delay(3000, token);
                PublishParticipants(state, group, joined.Skip(1));
            }
            catch (OperationCanceledException) { }
        }

        private bool PublishParticipants(CallSession state, Group group, IEnumerable<User> participants)
        {
            lock (_callLock)
            {
                if (_disposed || !_callStates.Contains(state))
                    return false;
            }
            CallParticipantsTube?.Invoke(this, new CallParticipantsBottle(group.Identifier, participants.ToArray()));
            return true;
        }

        public Task<bool> EndCall(ActiveCall call)
        {
            CallSession state = null;
            lock (_callLock)
            {
                foreach (var candidate in _callStates)
                {
                    if (candidate.Call == call)
                    {
                        state = candidate;
                        break;
                    }
                }
                if (state != null)
                    _callStates.Remove(state);
            }
            if (state != null)
            {
                state.Waiter.TrySetResult(false);
                CleanupCall(state);
            }
            return Task.FromResult(true);
        }

        public async Task<ActiveCall> AnswerCall(Conversation conversation) => await StartCall(conversation, false, true);

        public Task<bool> DeclineCall(Conversation conversation) => Task.FromResult(false);

        public Task<bool> SetMuted(ActiveCall call, bool muted) => Task.FromResult(false);

        public Task<bool> SetVideoEnabled(ActiveCall call, bool enabled) => Task.FromResult(false);

        public event EventHandler<CallBottle> IncomingCallTube;
        public event EventHandler<CallBottle> CallStateChangedTube;
        public event EventHandler<CallParticipantsBottle> CallParticipantsTube;

        public bool SupportsVideoCalls => false;

        #endregion

        #region Adding contacts
        // remove this entire region and remove IListManagement to disable
        // Enter number for the search query for group with that amount of members

        public Task<Metadata[]> FindNewContact(string query)
        {
            if (int.TryParse(query, out var memc))
            {
                var members = new User[memc];
                for (int i = 0; i < memc; i++)
                {
                    members[i] = users[i % users.Length];
                }
                return Task.FromResult(
                    new Metadata[2] { new Group("Mega Based Coalition", "mbc", 0, members), new User(query, query, query) }
                );
            }
            return Task.FromResult(new Metadata[1] { new User(query, query, query) });
        }

        public Task<bool> AddContact(Metadata contact, string message)
        {
            if (contact is User user)
                ListTube?.Invoke(this, new ListItemUpdatedBottle(ListType.Contacts, new DirectMessage(user, 0, user.Identifier)));
            else if (contact is Group group)
                ListTube?.Invoke(this, new ListItemUpdatedBottle(ListType.Conversations, group));
            else
                return Task.FromResult(false);
            return Task.FromResult(true);
        }

        #endregion

        #region Stub specific stuff

        private readonly User[] users = new User[]
        {
            new User("Mario", "mario", "012", "It's-a me!", PresenceStatus.Online),
            new User("Luigi", "luigi", "013", "NO", PresenceStatus.DoNotDisturb),
            new User("Peach", "peach", "014", "In the castle", PresenceStatus.Away),
            new User("Bowser", "bowser", "015", "Planning something...", PresenceStatus.Online),
            new User("Yoshi", "yoshi", "016", "Yoshi!", PresenceStatus.Online),
            new User("Toad", "toad", "017", "Welcome!", PresenceStatus.Online),
            new User("Wario", "wario", "018", "Hehehe", PresenceStatus.DoNotDisturb),
            new User("Waluigi", "waluigi", "019", "Wah!", PresenceStatus.Invisible),
            new User("Daisy", "daisy", "020", "Hi!", PresenceStatus.Online),
            new User("Rosalina", "rosalina", "021", "Watching the stars", PresenceStatus.Away),
            new User("Donkey Kong", "dk", "022", "Bananas!", PresenceStatus.Online),
            new User("Koopa", "koopa", "023", "Patrolling", PresenceStatus.Offline),
        };

        private Timer presenceTimer;
        private readonly Random rand = new Random();

        private readonly string[] randomTexts = new string[]
        {
            "It's-a me, Mario!",
            "Let's-a go!",
            "Mamma mia!",
            "Here we go!",
            "Just jumped on a Goomba",
            "Looking for Princess Peach",
            "Time to save the kingdom",
            "Collecting coins",
            "Found a Super Mushroom",
            "Jumping through pipes",
            "Watch out for Bowser",
            "Yahoo!",
            "Wahoo!",
            "On my way to the castle",
        };

        private void UpdatePresence(object state)
        {
            lock (_presenceLock)
            {
                if (_disposed)
                    return;
            }
            foreach (var user in users)
                RandomizeUser(user);
        }

        private void RandomizeUser(User user)
        {
            Array values = Enum.GetValues(typeof(PresenceStatus));
            var newStatus = (PresenceStatus)values.GetValue(rand.Next(values.Length));
            var newText = randomTexts[rand.Next(randomTexts.Length)];

            lock (_presenceLock)
            {
                if (_disposed)
                    return;
            }

            _uiContext?.Post(
                _ =>
                {
                    lock (_presenceLock)
                    {
                        if (_disposed)
                            return;
                    }
                    user.ConnectionStatus = newStatus;
                    user.Status = newText;
                },
                null
            );
        }

        #endregion

        #region Extras
        // Same as above. Remvoe IExtras and this region to disable.

        public ObservableCollection<ExtraConfiguration> ExtraConfigurations =>
            new ObservableCollection<ExtraConfiguration>()
            {
                new ExtraConfiguration(
                    "Hello world",
                    () => DialogTube?.Invoke(this, new DialogBottle(DialogType.Warning, "Hello world!")),
                    "Show Hello World!"
                ),
            };

        #endregion
    }
}