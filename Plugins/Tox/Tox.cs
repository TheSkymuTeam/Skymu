/*==========================================================*/
// Copyright © The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
/*==========================================================*/
// Modification or redistribution of this code is governed
// by the terms set out in the GNU General Public License 3.0.
// If you do not comply with those terms, you may not
// modify or distribute any original code from the project.
/*==========================================================*/
// License: https://www.gnu.org/licenses/gpl-3.0.en.html
// SPDX-License-Identifier: GPL-3.0-or-later
/*==========================================================*/

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using ToxOO;
using Yggdrasil;
using Yggdrasil.Models;
using Yggdrasil.Enumerations;
using Yggdrasil.Bottles;
using Yggdrasil.Tools.Windows;
using static Tox.Helper;
using static ToxCore;

namespace Tox
{
    public class Core : ICore, ICall, IListManagement, IExtras
    {
        #region Variables

        public event EventHandler<DialogBottle> DialogTube;
        public event EventHandler<MessageBottle> MessageTube;
        public event EventHandler<ListBottle> ListTube;

        public event EventHandler<CallBottle> IncomingCallTube;
        public event EventHandler<CallBottle> CallStateChangedTube;
        public string Name => "Tox";
        public string InternalName => "tox";
        public bool SupportsServers => false;
        public bool SupportsVideoCalls => false;
        public AuthTypeInfo[] AuthenticationTypes => new[]
        {
            new AuthTypeInfo(AuthenticationMethod.Password, "Profile name", "Encrypted save"),
            new AuthTypeInfo(AuthenticationMethod.Token, "Profile name", "Unencrypted save")
        };
        public ObservableCollection<ExtraConfiguration> ExtraConfigurations => new ObservableCollection<ExtraConfiguration>()
        {
            new ExtraConfiguration("Get self Tox ID", () =>
            {
                var stid = tox.address;
                DialogTube?.Invoke(this, new DialogBottle(DialogType.Warning, $"Your Tox ID is: {stid}", stid));
            })
        };
        public int TypingTimeout => 5000;
        public int TypingRepeat => 5000;
        public ObservableCollection<User> TypingUsersList { get; private set; }
            = new ObservableCollection<User>();

        internal string activecid;
        IntPtr av;
        internal static CallStruct avACall; // avacall dot co dot uk call anywhere from india pakistan where only 4 pesos
        CancellationTokenSource avCts;
        GCHandle gcHandle;
        private readonly object _nativeGate = new object();
        private bool _nativeStopped;
        private bool _disposed;
        private long _nativeGeneration;
        internal TaskCompletionSource<bool> avFinished 
            = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource<bool> avWaiter 
            = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        Timer avTimer;
        readonly Callbacks cbs = new Callbacks();
        internal ConcurrentDictionary<UInt32, Group> conferences
            = new ConcurrentDictionary<uint, Group>();
        internal User _currentUser;
        internal ConcurrentDictionary<UInt32, User> friends
            = new ConcurrentDictionary<uint, User>();
        internal ConcurrentDictionary<UInt32, Message> messages
            = new ConcurrentDictionary<uint, Message>();
        internal ConcurrentDictionary<UInt32, List<(Tox_Message_Type type, string text)>> pendingSendConference
            = new ConcurrentDictionary<uint, List<(Tox_Message_Type type, string text)>>();
        internal ConcurrentDictionary<UInt32, List<(Tox_Message_Type type, string text)>> pendingSendFriend
            = new ConcurrentDictionary<uint, List<(Tox_Message_Type type, string text)>>();
        internal ConcurrentDictionary<UInt32, byte> pfpSent
            = new ConcurrentDictionary<uint, byte>();
        internal string profile;
        internal FileStream profilelock;
        internal string savepass;
        readonly string sessionid = GUID();
        internal ToxOO.Tox tox;
        Timer toxTimer;
        private readonly object _transferGate = new object();
        internal ConcurrentDictionary<UInt32, byte[]> transfers = new ConcurrentDictionary<UInt32, byte[]>();
        internal ConcurrentDictionary<UInt32, (Tox_File_Kind kind, string path)> transfer_info
            = new ConcurrentDictionary<UInt32, (Tox_File_Kind kind, string path)>();
        internal ConcurrentDictionary<string, HashSet<User>> typingUsersPerChannel
            = new ConcurrentDictionary<string, HashSet<User>>();
        internal SynchronizationContext uiContext;
        IntPtr user_data;

        public void Dispose() => IDispose(true, true);
        public Task PopulateAvatarImage(Metadata owner) => Task.CompletedTask;

        private void IDispose(bool save = true, bool markDisposed = false)
        {
            CancellationTokenSource cts;
            TaskCompletionSource<bool> waiter;
            TaskCompletionSource<bool> finished;
            ToxCall caller;
            bool pending;
            lock (_nativeGate)
            {
                if (markDisposed)
                {
                    if (_disposed)
                        return;
                    _disposed = true;
                }
                cts = avCts;
                waiter = avWaiter;
                finished = avFinished;
                caller = avACall.caller;
                avACall.caller = null;
                avCts = null;
                avWaiter = null;
                _nativeStopped = true;
                _nativeGeneration++;
                pending = cts != null;
                avTimer?.Change(Timeout.Infinite, Timeout.Infinite);
            }

            Debug.WriteLine("Tox: Flushing");
            if (cts != null)
                try { cts.Cancel(); } catch { }
            waiter?.TrySetResult(false);
            finished?.TrySetResult(false);
            try
            {
                if (pending)
                    finished?.Task.Wait(TimeSpan.FromSeconds(2));
            }
            catch (Exception e)
            {
                ERR("An error occurred trying to flush AV: " + e);
            }
            caller?.Stop();
            cts?.Dispose();

            lock (_nativeGate)
            {
                avTimer?.Dispose();
                avTimer = null;
                if (av != IntPtr.Zero)
                {
                    toxav_kill(av);
                    av = IntPtr.Zero;
                }
                toxTimer?.Dispose();
                toxTimer = null;
                if (save)
                    try
                    {
                        SAVE();
                    }
                    catch (Exception e)
                    {
                        ERR("An error occurred trying to save profile. Some of your progress is lost. " + e);
                    }
                tox?.Dispose();
                tox = null;
                cbs.Dispose();
                if (gcHandle.IsAllocated)
                    gcHandle.Free();
                user_data = IntPtr.Zero;
            }
            Debug.WriteLine("Tox: Flushed Tox");
            try
            {
                profilelock.Unlock(0, 0);
                profilelock.Dispose();
                File.Delete(Path.Combine(toxDir, profile + ".lock"));
            }
            catch (Exception e)
            {
                ERR("An error occurred trying to release profile lock. " + e);
            }

            activecid = null;
            avACall = new CallStruct();
            avFinished = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            avWaiter = null;
            _currentUser = null;
            conferences.Clear();
            friends.Clear();
            messages.Clear();
            pendingSendConference.Clear();
            pendingSendFriend.Clear();
            pfpSent.Clear();
            profile = null;
            savepass = null;
            lock (_transferGate)
            {
                transfers.Clear();
                transfer_info.Clear();
            }
            typingUsersPerChannel.Clear();
            uiContext = null;
            Debug.WriteLine("Tox: Entire dispose process has finished");
        }

        #endregion

        #region Helper

        internal void RaiseMessageEvent(MessageBottle args) => MessageTube?.Invoke(this, args);
        // UiContextPost
        internal void UCP(SendOrPostCallback d) => uiContext?.Post(d, null);
        // ERRor
        internal void ERR(string err) { Debug.WriteLine("[TOX] ERROR: " + err); DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, err, err)); }
        // onCALLincoming
        internal void CALL(CallBottle cea) => IncomingCallTube?.Invoke(this, cea);
        // CallStateChanged
        internal void CSC(CallBottle cea) => CallStateChangedTube?.Invoke(this, cea);
        internal void LIST(ListBottle cea) => ListTube?.Invoke(this, cea);
        // SAVE. Any other questions?
        internal void SAVE() => Save(tox, profile, this);
        // ShowYesNo
        internal void SYN(DialogBottle e) => DialogTube?.Invoke(this, e);

        // https://stackoverflow.com/a/3202085
        static bool IsFileLocked(IOException exception)
        {
            var errorCode = Marshal.GetHRForException(exception) & ((1 << 16) - 1);
            return errorCode == 32 || errorCode == 33;
        }

        internal bool TryRegisterTransfer(UInt32 id, byte[] data, Tox_File_Kind kind, string path, int maxTransfers)
        {
            lock (_transferGate)
            {
                if (transfers.ContainsKey(id) || transfers.Count >= maxTransfers)
                    return false;
                transfers[id] = data;
                transfer_info[id] = (kind, path);
                return true;
            }
        }

        internal void UnregisterTransfer(UInt32 id)
        {
            lock (_transferGate)
            {
                transfers.TryRemove(id, out _);
                transfer_info.TryRemove(id, out _);
            }
        }

        internal bool TryGetTransfer(UInt32 id, out byte[] data, out (Tox_File_Kind kind, string path) info)
        {
            lock (_transferGate)
            {
                if (transfers.TryGetValue(id, out data) && transfer_info.TryGetValue(id, out info))
                    return true;
                data = null;
                info = default;
                return false;
            }
        }

        #endregion

        #region Auth/startup

        public async Task<LoginResult> Authenticate(AuthenticationMethod authType, string username, string password = null)
        {
            if (authType == AuthenticationMethod.Password)
            {
                if (!File.Exists(Path.Combine(toxDir, profile + ".tox")))
                {
                    TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>();
                    DialogTube?.Invoke(this, new DialogBottle(DialogType.Choice,
                        "Are you sure that you want to create an encrypted profile? Since the password is not stored, avoid this option unless you want the security.",
                        (yes) => tcs.TrySetResult(yes)));
                    var choiceTask = tcs.Task;
                    if (await Task.WhenAny(choiceTask, Task.Delay(TimeSpan.FromSeconds(60))) != choiceTask)
                        return LoginResult.Failure;
                    bool choice = await choiceTask;
                    if (!choice) return LoginResult.Failure;
                }
                savepass = password;
            }
            else if (authType == AuthenticationMethod.Token) { }
            else
                return LoginResult.UnsupportedAuthType;
            profile = username;

            return StartClient();
        }
        public Task<LoginResult> Authenticate(SavedCredential creds)
        {
            if (creds.AuthenticationType == AuthenticationMethod.Token) { }
            else
                return Task.FromResult(LoginResult.UnsupportedAuthType);
            profile = creds.PasswordOrToken;

            return Task.FromResult(StartClient());
        }
        public Task<SavedCredential> StoreCredential()
        {
            // savepass is filled = encrypted save = saving the pass goes against the point of encrypting it
            if (string.IsNullOrEmpty(savepass))
                return Task.FromResult(new SavedCredential(_currentUser, profile, AuthenticationMethod.Token, InternalName));
            return Task.FromResult<SavedCredential>(null);
        }

        const string FileLockedErrS = "Tox profile is locked";
        const string FileLockedErrE = ". Are you running an another instance of this program, or an another Tox client?";
        const string FileLockedErr = FileLockedErrS + FileLockedErrE;
        LoginResult StartClient()
        {
            long startGeneration;
            lock (_nativeGate)
            {
                if (_disposed)
                    return LoginResult.Failure;
                startGeneration = _nativeGeneration;
                _nativeStopped = false;
            }
            try
            {
                LibraryHelper.ImportDllFromArchedFolder(LibTox);
            }
            catch (PlatformNotSupportedException)
            {
                ERR("This plugin does not support your current architecture.");
                return LoginResult.Failure;
            }
            catch (DllNotFoundException)
            {
                ERR("libtox.dll was not found.\nNote: Using encrypted mode will NOT fix this issue.");
                return LoginResult.Failure;
            }

            Debug.WriteLine($"Tox: Running on {ToxOO.Version.str}");
            if (!ToxOO.Version.Compatible(0, 2, 22))
                DialogTube?.Invoke(this, new DialogBottle(DialogType.Warning, "Your c-toxcore version is NOT compatible with Skymu. An unexpected crash may happen. We do not offer assistance with this."));
            var opt = new Options
            {
                logCallback = cbs.OnLogPtr
            };
            if (!Directory.Exists(toxDir)) Directory.CreateDirectory(toxDir);

            var newprofile = false;
            var path = Path.Combine(toxDir, profile + ".tox");
            var lockpath = Path.Combine(toxDir, profile + ".lock");
            if (File.Exists(path))
            {
                byte[] data;
                #region .tox and .lock file mess
                try
                { // Mess ahead - be careful
                    if (File.Exists(lockpath))
                    {
                        string lockinfo = File.ReadAllText(lockpath);
                        // see if the process in the 1st line exists and is named 2nd line* (* for anything), and if the 3rd line matches the host name
                        string[] locklines = lockinfo.Split('\n');
                        if (locklines.Length >= 3)
                        {
                            if (!string.IsNullOrEmpty(locklines[0]))
                            {
                                if (int.TryParse(locklines[0], out int pid))
                                {
                                    try
                                    {
                                        Process proc = Process.GetProcessById(pid);
                                        if (proc.ProcessName.ToLowerInvariant().StartsWith(locklines[1]) && locklines[2] == Dns.GetHostName() && locklines[3] != sessionid)
                                        {
                                            ERR(FileLockedErrS + " by " + locklines[1] + FileLockedErrE);
                                            return LoginResult.Failure;
                                        }
                                    }
                                    catch (ArgumentException)
                                    {
                                        // process doesn't exist, can continue
                                    }
                                }
                            }
                        }
                        else
                        {
                            ERR(FileLockedErr);
                            return LoginResult.Failure;
                        }
                        File.Delete(lockpath);
                    }
                    data = File.ReadAllBytes(path);
                }
                catch (IOException e)
                {
                    if (!IsFileLocked(e))
                        throw e; // file not locked
                    ERR(FileLockedErr);
                    return LoginResult.Failure;
                }
                #endregion

                opt.savedataType = Tox_Savedata_Type.TOX_SAVE;
                opt.experimentalGroupsPersistence = true;

                if (!String.IsNullOrEmpty(savepass))
                {
                    var file = File.OpenRead(path);
                    var esave = new byte[Size.encryptionExtra];
                    file.Read(esave, 0, (int)Size.encryptionExtra);
                    file.Close();
                    profilelock = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                    profilelock.Lock(0, 0);
                    File.WriteAllText(lockpath, $"{Process.GetCurrentProcess().Id}\nskymu\n{Dns.GetHostName()}\n{sessionid}");
                    var salt = new byte[Size.salt];
                    IntPtr key;
                    Tox_Err_Key_Derivation kerr;
                    if (tox_get_salt(esave, salt, out var err))
                    {
                        key = tox_pass_key_derive_with_salt(savepass, (UIntPtr)savepass.Length, salt, out kerr);
                    }
                    else
                    {
                        key = tox_pass_key_derive(savepass, (UIntPtr)savepass.Length, out kerr);
                    }
                    if (kerr != Tox_Err_Key_Derivation.OK)
                    {
                        ERR("Failed to derive key for decrypting the save:" + kerr);
                        return LoginResult.Failure;
                    }
                    else
                    {
                        var edata = data;
                        data = new byte[data.Length - Size.encryptionExtra];
                        if (!tox_pass_key_decrypt(key, edata, (UIntPtr)edata.Length, data, out var derr))
                        {
                            ERR("Failed to decrypt profile. Incorrect password? Error: " + PTSA(tox_err_decryption_to_string(derr)));
                            IDispose(false);
                            return LoginResult.Failure;
                        }
                    }
                }
                else
                {
                    profilelock = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                    profilelock.Lock(0, 0);
                    File.WriteAllText(lockpath, $"{Process.GetCurrentProcess().Id}\nskymu\n{Dns.GetHostName()}\n{GUID()}");
                }

                if (!opt.setSavedata(data))
                {
                    DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, "Something went wrong setting the savedata."));
                    profilelock.Dispose();
                    File.Delete(lockpath);
                    return LoginResult.Failure;
                }
            }
            else
            {
                newprofile = true;
            }

            try
            {
                tox = new ToxOO.Tox(opt);
            }
            catch (Exception e)
            {
                if (e.Message == Tox_Err_New.LOAD_ENCRYPTED.ToString())
                    ERR("Failed to load profile, with LOAD_ENCRYPTED. Is the profile encrypted?");
                else
                    ERR($"Failed to initialize Tox core: {e.Message}");
                IDispose(false);
                return LoginResult.Failure;
            }
            finally
            {
                opt.Dispose();
            }

            av = toxav_new(tox.ptr, out var averr);
            if (averr != Toxav_Err_New.OK)
            {
                ERR($"Failed to initialize Toxav: {averr}");
                IDispose(false);
                return LoginResult.Failure;
            }

            var BootstrapSuccess = false;
            foreach (ToxNode node in toxNodes)
            {
                try
                {
                    tox.Bootstrap(node.ip, node.port, node.public_key);
                    BootstrapSuccess = true;
                    Debug.WriteLine($"Tox: Bootstrapped with node {node.ip}:{node.port}");
                }
                catch (Exception e)
                {
                    Debug.WriteLine($"Tox: Failed to bootstrap with node {node.ip}:{node.port}: {e.Message}");
                }
            }
            if (!BootstrapSuccess)
            {
                ERR("Failed to bootstrap with any of the specified nodes.");
                IDispose(false);
                return LoginResult.Failure;
            }
            Debug.WriteLine("Tox: Bootstrapped with all specified nodes");

            var public_key = tox.publicKey;
            var pubkey = BATS(public_key);
            string uname;
            if (newprofile)
            {
                tox.name = profile;
            }
            uname = tox.name;

            var status = tox.statusMessage;

            var avatarPath = Path.Combine(AvatarDir, pubkey + ".png");
            _currentUser = new User(uname, profile, pubkey, status, PresenceStatus.Offline, File.Exists(avatarPath) ? File.ReadAllBytes(avatarPath) : null);

            var tid = tox.address;
            Debug.WriteLine("Tox: Tox ID: " + tid);
            if (newprofile)
                DialogTube?.Invoke(this, new DialogBottle(DialogType.Warning, "No existing profile found, starting with a new one. Your Tox ID: " + tid));
            // The username that appears on the statistics. It should be the Tox ID.
            _currentUser.Username = tid;

            lock (_nativeGate)
            {
                if (_disposed || _nativeStopped || _nativeGeneration != startGeneration)
                {
                    if (av != IntPtr.Zero)
                    {
                        toxav_kill(av);
                        av = IntPtr.Zero;
                    }
                    tox?.Dispose();
                    tox = null;
                    return LoginResult.Failure;
                }
                if (gcHandle.IsAllocated)
                    gcHandle.Free();
                gcHandle = GCHandle.Alloc(this);
                user_data = GCHandle.ToIntPtr(gcHandle);
                cbs.Init(tox, user_data, av);
                toxTimer?.Dispose();
                avTimer?.Dispose();
                toxTimer = new Timer(ToxUpdate, null, 0, 1);
                avTimer = new Timer(AVUpdate, null, 0, 1);
                _nativeStopped = false;
            }

            return LoginResult.Success;
        }

        #endregion

        void ToxUpdate(object state)
        {
            lock (_nativeGate)
            {
                if (_nativeStopped || tox == null)
                    return;
                tox.Iterate(user_data);
                try
                {
                    toxTimer?.Change(tox.iterationInterval, Timeout.Infinite);
                } catch { }
            }
        }

        #region Populate

        public Task<User> GetUserInfo()
        {
            uiContext = SynchronizationContext.Current;
            return Task.FromResult(_currentUser);
        }

        public Task<List<DirectMessage>> FetchContacts()
        {
            uiContext = SynchronizationContext.Current;
            var users = new Dictionary<UInt32, User>();

            foreach (var f in tox.friendArray)
            {
                friends.TryAdd(f.id, new User(
                    f.name,
                    BATS(f.publicKey),
                    BATS(f.publicKey),
                    f.statusMessage,
                    PresenceStatus.Offline,
                    GrabAvatar(BATS(f.publicKey))
                    ));
                users.Add(f.id, friends[f.id]);
            }

            var conts = new List<DirectMessage>();
            foreach (var user in users)
                conts.Add(new DirectMessage(user.Value, 0, user.Value.Identifier));

            return Task.FromResult(conts);
        }

        public Task<List<Conversation>> FetchConversations()
        {
            uiContext = SynchronizationContext.Current;

            foreach (var f in tox.friendArray)
                friends.TryAdd(f.id, new User(
                    f.name,
                    BATS(f.publicKey),
                    BATS(f.publicKey),
                    f.statusMessage,
                    PresenceStatus.Offline,
                    GrabAvatar(BATS(f.publicKey))
                    ));
            var conferences = new Dictionary<UInt32, Group>();
            foreach (var c in tox.conferenceArray)
            {
                var peers = new User[c.peerCount + c.offlinePeerCount];
                int i = 0;
                foreach (var p in c.peers)
                {
                    var pkey = BATS(p.publicKey);
                    foreach (var u in friends.Values)
                    {
                        if (u.Username == pkey)
                        {
                            peers[i++] = u;
                            goto next;
                        }
                    }
                    peers[i++] = new User(p.name, pkey, pkey, null, PresenceStatus.Online);
                next:;
                }
                foreach (var p in c.offlinePeers)
                {
                    var pkey = BATS(p.publicKey);
                    foreach (var u in friends.Values)
                    {
                        if (u.Username == pkey)
                        {
                            peers[i++] = u;
                            goto next2;
                        }
                    }
                    peers[i++] = new User(p.name, pkey, pkey, null, PresenceStatus.Offline);
                next2:;
                }
                conferences.Add(c.id, new Group(
                    c.title,
                    BATS(c.cid),
                    0,
                    peers
                ));
            }

            var convs = new List<Conversation>();
            foreach (var friend in friends)
                convs.Add(new DirectMessage(friend.Value, 0, friend.Value.Identifier));
            foreach (var conference in conferences)
                convs.Add(conference.Value);

            return Task.FromResult(convs);
        }

        public Task<List<Server>> FetchServers() => Task.FromResult(new List<Server>());


        #endregion

        #region Actions

        public Task<bool> SendMessage(Conversation conversation, string text, Attachment attachment, string parent_message_identifier, bool action, CancellationToken cancellationToken = default)
        {
            // Shitty /me impl that JUST WORKS!!!
            var type = action ? Tox_Message_Type.ACTION : Tox_Message_Type.NORMAL;

            try
            {
                Conference c;
                try
                {
                    c = tox.ConferenceById(FromHex(conversation.Identifier, (int)Size.conferenceId * 2));
                    if (c != null)
                    {
                        if (!c.sendMessage(type, text))
                        {
                            if (pendingSendConference.TryGetValue(c.id, out var ls))
                            {
                                lock (ls)
                                {
                                    ls.Add((type, text));
                                    if (ls.Count > 32)
                                        ls.RemoveRange(0, ls.Count - 32);
                                }
                            }
                            else
                            {
                                TrimDictionary(pendingSendConference, 128, c.id);
                                pendingSendConference[c.id] = new List<(Tox_Message_Type type, string text)>() { (type, text) };
                            }
                        }
                        SAVE();
                        return Task.FromResult(true);
                    }
                } catch { }
                var f = tox.FriendByPublicKey(FromHex(conversation.Identifier, (int)Size.publicKey * 2));
                if (f == null) return Task.FromResult(false);
                var mid = f.SendMessage(type, text);
                if (mid == null)
                {
                    if (pendingSendFriend.TryGetValue(f.id, out var ls))
                    {
                        lock (ls)
                        {
                            ls.Add((type, text));
                            if (ls.Count > 32)
                                ls.RemoveRange(0, ls.Count - 32);
                        }
                    }
                    else
                    {
                        TrimDictionary(pendingSendFriend, 128, f.id);
                        pendingSendFriend[f.id] = new List<(Tox_Message_Type type, string text)>() { (type, text) };
                    }
                    return Task.FromResult(true);
                }
                Message message;
                if (type == Tox_Message_Type.ACTION)
                    message = new ActionMessage(mid + "_" + GUID(), _currentUser, new DateTime(), text);
                else
                    message = new Message(mid + "_" + GUID(), _currentUser, new DateTime(), text);
                messages[(UInt32)mid] = message;
                TrimDictionary(messages, 500, (UInt32)mid);
                SAVE();
                return Task.FromResult(true);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Tox: Exception sending a message: {ex.Message}");
                return Task.FromResult(false);
            }
        }

        public Task<bool> EditMessage(
            Conversation conversation,
            string messageId,
            string newText
        )
        {
            DialogTube?.Invoke(this, new DialogBottle(DialogType.Warning, "Message editing is not implemented."));
            return Task.FromResult(false);
        }

        public Task<bool> DeleteMessage(
            Conversation conversation,
            string messageId
        )
        {
            DialogTube?.Invoke(this, new DialogBottle(DialogType.Warning, "Message deletion is not implemented."));
            return Task.FromResult(false);
        }

        public Task<List<ConversationItem>> FetchMessages(Conversation conversation, Fetch fetch_type, int message_count, string identifier)
        {
            activecid = conversation.Identifier;
            TypingUsersList.Clear();
            try
            {
                var f = tox.FriendByPublicKey(FromHex(activecid, (int)Size.publicKey * 2));
                if (f != null && f.typing)
                    TypingUsersList.Add(friends[f.id]);
            } catch (ArgumentException) { }
            return Task.FromResult(new List<ConversationItem>());
        }

        public Task<bool> SetConnectionStatus(PresenceStatus status)
        {
            if (tox.connectionStatus == Tox_Connection.NONE)
            {
                // TODO: FInd a better way to handle this.
                ERR("You need to wait until you're no longer offline to do that.");
                return Task.FromResult(false);
            }
            Tox_User_Status tstatus = Tox_User_Status.NONE;
            switch (status)
            {
                case PresenceStatus.Online:
                    break;
                case PresenceStatus.Away:
                    tstatus = Tox_User_Status.AWAY;
                    break;
                case PresenceStatus.DoNotDisturb:
                    tstatus = Tox_User_Status.BUSY;
                    break;
                default:
                    ERR("Only Online, Away, Do Not Disturb is supported");
                    return Task.FromResult(false);
            };

            tox.status = tstatus;
            _currentUser.ConnectionStatus = status;
            SAVE();
            return Task.FromResult(true);
        }

        public Task<bool> SetMood(string status)
        {
            tox.statusMessage = status;
            SAVE();
            return Task.FromResult(true);
        }

        public Task<bool> SetTyping(string identifier, bool typing)
        {
            Debug.WriteLine($"Tox: Typing in {identifier}, {typing}");
            if (UInt32.TryParse(identifier, out UInt32 fid))
                tox.GetFriend(fid).typing = typing;
            return Task.FromResult(true);
        }

        public Task<Metadata[]> FindNewContact(string query)
        {
            bool user = query.Length == Size.address * 2;
            bool group = query.Length == Size.groupId * 2;
            if (user)
                return Task.FromResult(new Metadata[1] { new User(query, "ToxUser", query) });
            else if (group)
                return Task.FromResult(new Metadata[1] { new Group(query, query, 0, new User[0]) });
            else
                return Task.FromResult(new Metadata[0]);
        }

        public Task<bool> AddContact(Metadata metadata, string message)
        {
            if (metadata is User user)
            {
                var fid = tox.FriendAdd(user.Identifier, message);
                var pk = user.DisplayName.Substring(0, (int)Size.publicKey * 2);
                var f = new User(pk, pk, pk, null, PresenceStatus.Offline, GrabAvatar(pk));
                friends[fid] = f;
                var dm = new DirectMessage(f, 0, f.Identifier);
                ListTube?.Invoke(this, new ListItemUpdatedBottle(ListType.Contacts, dm));
                ListTube?.Invoke(this, new ListItemUpdatedBottle(ListType.Conversations, dm));
            }
            else
            {
                throw new InvalidOperationException("NGCs/groups are not supported at moment.");
#pragma warning disable CS0162 // Unreachable code detected
                var group = metadata as Group;
                var idt = FromHex(group.Identifier, (int)ToxOO.Size.groupId*2);

                tox_group_join(tox.ptr, idt, _currentUser.DisplayName, (UIntPtr)_currentUser.DisplayName.Length, null, (UIntPtr)0, out var err);
                Debug.WriteLine($"Tox group join: {PTSA(tox_err_group_join_to_string(err))}");
                var g = new Group(group.Identifier, group.Identifier, 0, new User[0]);
                // yes, this will die without error handling
                conferences[tox_group_by_id(tox.ptr, idt, out _)] = g;
                //ContactEvent?.Invoke(this, new ContactEventArgs(ContactEventType.Added, ContactListType.Conversations, g));
#pragma warning restore CS0162 // Unreachable code detected
            }
            SAVE();
            return Task.FromResult(true);
        }

        #endregion

        #region calls

        internal struct CallStruct
        {
            public bool Active;
            public UInt32 Identifier;
            public ToxCall caller;
            // comments are the control enum, by the perspective of a friend
            public bool RAudio; // SENDING_A
            public bool SAudio; // ACCEPTING_A
            public bool RVideo; // SENDING_V
            public bool SVideo; // SENDING_V
        }

        internal void CompleteAvWaiter(bool result)
        {
            lock (_nativeGate)
            {
                avWaiter?.TrySetResult(result);
            }
        }

        internal void UpdateAvCallState(Toxav_Friend_Call_State state)
        {
            lock (_nativeGate)
            {
                avACall.RAudio = (state & Toxav_Friend_Call_State.SENDING_A) != 0;
                avACall.SAudio = (state & Toxav_Friend_Call_State.ACCEPTING_A) != 0;
                avACall.RVideo = (state & Toxav_Friend_Call_State.SENDING_V) != 0;
                avACall.SVideo = (state & Toxav_Friend_Call_State.ACCEPTING_V) != 0;
            }
        }

        internal ToxCall GetAvCaller()
        {
            lock (_nativeGate)
            {
                return avACall.caller;
            }
        }

        void AVUpdate(object state)
        {
            lock (_nativeGate)
            {
                if (_nativeStopped)
                {
                    avTimer?.Change(Timeout.Infinite, Timeout.Infinite);
                    return;
                }
                if (avCts?.Token.IsCancellationRequested == true)
                {
                    avTimer?.Change(Timeout.Infinite, Timeout.Infinite);
                    return;
                }
                toxav_iterate(av);
                avTimer?.Change((int)toxav_iteration_interval(av), Timeout.Infinite);
            }
        }

        public async Task<ActiveCall> StartCall(Conversation conversation, bool is_video, bool start_muted) => await IStartCall(conversation.Identifier, is_video, start_muted);
        async Task<ActiveCall> IStartCall(string convo_id, bool is_video, bool start_muted, bool accept = false)
        {
            var cts = new CancellationTokenSource();
            var waiter = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var finished = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            CallStruct call;
            lock (_nativeGate)
            {
                if (_disposed || _nativeStopped || avCts != null || avACall.Active || tox == null)
                {
                    cts.Dispose();
                    return null;
                }
                call = new CallStruct
                {
                    SAudio = true,
                    Identifier = tox.FriendByPublicKey(FromHex(convo_id, (int)Size.publicKey*2)).id,
                    Active = true
                };
                avCts = cts;
                avWaiter = waiter;
                avACall = call;
                avFinished = finished;
            }

            var keepCall = false;
            ToxCall caller = null;
            try
            {
                string error = null;
                lock (_nativeGate)
                {
                    if (_nativeStopped || _disposed || !ReferenceEquals(avCts, cts))
                        return null;
                    if (accept)
                    {
                        if (!toxav_answer(av, call.Identifier, 64, 0, out var answerErr))
                            error = answerErr.ToString();
                    }
                    else if (!toxav_call(av, call.Identifier, 64, 0, out var callErr))
                        error = callErr.ToString();
                }
                if (error != null)
                {
                    ERR(accept
                        ? "An error occurred when answering the call: " + error
                        : $"Failed to start a call with friend {convo_id}: {error}");
                    return null;
                }

                if (!accept)
                {
                    bool timedOut;
                    try
                    {
                        timedOut = await Task.WhenAny(waiter.Task, Task.Delay(TimeSpan.FromSeconds(10), cts.Token)).ConfigureAwait(false) != waiter.Task;
                    }
                    catch (OperationCanceledException)
                    {
                        timedOut = true;
                    }
                    if (timedOut || cts.IsCancellationRequested)
                    {
                        lock (_nativeGate)
                        {
                            if (!_nativeStopped && ReferenceEquals(avCts, cts))
                                try { toxav_call_control(av, call.Identifier, Toxav_Call_Control.CANCEL, out _); } catch { }
                        }
                        return null;
                    }
                    if (!await waiter.Task.ConfigureAwait(false))
                        return null;
                }

                lock (_nativeGate)
                {
                    if (_nativeStopped || _disposed || !ReferenceEquals(avCts, cts))
                        return null;
                    caller = new ToxCall(av, call.Identifier);
                    call.caller = caller;
                    avACall = call;
                    caller.SetMuted(start_muted);
                    caller.Start();
                }

                if (start_muted)
                {
                    lock (_nativeGate)
                    {
                        if (!_nativeStopped && ReferenceEquals(avCts, cts))
                            toxav_call_control(av, call.Identifier, Toxav_Call_Control.MUTE_AUDIO, out _);
                    }
                }

                lock (_nativeGate)
                {
                    if (_nativeStopped || _disposed || !ReferenceEquals(avCts, cts) || !ReferenceEquals(avACall.caller, caller))
                    {
                        try { caller?.Stop(); } catch { }
                        return null;
                    }
                }
                keepCall = true;
                return new ActiveCall($"{convo_id}_{GUID()}", new DirectMessage(null, 0, convo_id), is_video, new User[0]);
            }
            finally
            {
                bool disposeCts;
                lock (_nativeGate)
                {
                    disposeCts = !keepCall && ReferenceEquals(avCts, cts);
                    if (disposeCts)
                        avCts = null;
                    if (ReferenceEquals(avWaiter, waiter))
                        avWaiter = null;
                    if (!keepCall && ReferenceEquals(avACall, call))
                        avACall = new CallStruct();
                    if (ReferenceEquals(avFinished, finished))
                        avFinished = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    finished.TrySetResult(true);
                }
                if (disposeCts)
                {
                    try { cts.Cancel(); } catch { }
                    cts.Dispose();
                }
            }
        }

        public Task<bool> EndCall(ActiveCall call)
        {
            ToxCall caller;
            CancellationTokenSource cts;
            string error = null;
            lock (_nativeGate)
            {
                if (_disposed || _nativeStopped || tox == null || av == IntPtr.Zero)
                    return Task.FromResult(false);
                caller = avACall.caller;
                var cid = avACall.Identifier;
                cts = avCts;
                avACall = new CallStruct();
                avCts = null;
                avWaiter = null;
                if (!toxav_call_control(av, cid, Toxav_Call_Control.CANCEL, out var err))
                    error = err.ToString();
            }
            caller?.Stop();
            if (cts != null)
            {
                try { cts.Cancel(); } catch { }
                cts.Dispose();
            }
            if (error != null)
                ERR($"Could not finish call: {error}");
            return Task.FromResult(error == null);
        }

        public async Task<ActiveCall> AnswerCall(Conversation conversation)
        {
            return await IStartCall(conversation.Identifier, false, false, true);
        }

        public Task<bool> DeclineCall(Conversation conversation)
        {
            bool suc = toxav_call_control(av, UInt32.Parse(conversation.Identifier), Toxav_Call_Control.CANCEL, out var err);
            if (!suc)
                ERR("An error occured when declining the call: " + err);
            return Task.FromResult(suc);
        }

        public Task<bool> SetMuted(ActiveCall call, bool muted)
        {
            lock (_nativeGate)
            {
                if (_disposed || _nativeStopped || av == IntPtr.Zero || !avACall.Active || avACall.caller == null)
                    return Task.FromResult(false);
                avACall.caller.SetMuted(muted);
                return Task.FromResult(toxav_call_control(av, avACall.Identifier, muted ? Toxav_Call_Control.MUTE_AUDIO : Toxav_Call_Control.UNMUTE_AUDIO, out _));
            }
        }
        public Task<bool> SetVideoEnabled(ActiveCall call, bool enabled) => Task.FromResult(false);

        #endregion

        #region Unimplemented stuff

        public Task<LoginResult> AuthenticateTwoFA(string code) => Task.FromResult(LoginResult.UnsupportedAuthType);
        public Task<string> GetQRCode() => Task.FromResult(string.Empty);
        public ClickableConfiguration[] ClickableConfigurations
        {
            get { return new ClickableConfiguration[0]; }
        }

        #endregion
    }
}
