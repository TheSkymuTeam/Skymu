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

using Discord.Helpers;
using Discord.Networking;
using Discord.Networking.Managers;
using Discord.Protobuf;
using Discord.Users;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Yggdrasil;
using Yggdrasil.Bottles;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;
using static DiscordProtos.DiscordUsers.V1.PreloadedUserSettings.Types;

namespace Discord
{
    public class Core : ICore, ICall, ICaptcha, IListManagement, IUnread, IForum, IProfile, IReactions, IPolls
    {
        #region Variables and plugin metadata
        public Func<CaptchaRequest, Task<string>> CaptchaSolver { get; set; }
        public event EventHandler<UnreadBottle> UnreadTube;
        public event EventHandler<CallBottle> IncomingCallTube;
        public event EventHandler<CallBottle> CallStateChangedTube;
        private CallSocket _callSocket = null;
        private readonly object _callSocketGate = new object();
        private bool _desiredCallMuted;
        private EventHandler<JsonNode> _incomingCallHandler;
        private volatile bool _disposed;

        // Plugin details
        public bool SupportsVideoCalls => false; // not yet
        public event EventHandler<DialogBottle> DialogTube;
        public event EventHandler<MessageBottle> MessageTube;
        public event EventHandler<ListBottle> ListTube;
        public string Name { get { return "Discord"; } }
        public string InternalName { get { return "discord"; } }
        public bool SupportsServers { get { return true; } }
        public AuthTypeInfo[] AuthenticationTypes
        {
            get
            {
                return new[]
                {
                    /* new AuthTypeInfo(AuthenticationMethod.Password, "Email", null), */ // this seems to be tempdisabling users, let's not have it for now
                    new AuthTypeInfo(AuthenticationMethod.Token, "Token"),
                    new AuthTypeInfo(AuthenticationMethod.QRCode, "Username")
                };
            }
        }

        // Initialize API classes and strings
        // The Discord token used by all of the Discord plugin
        private string DiscordToken;
        // Two-factor authentication for password login
        private string _pendingTicket;
        private string _pendingFingerprint;
        private string _pendingInstanceId;
        // We reuse this to avoid creating more DiscordHttpClient instances, which is quite heavy
        internal static readonly DiscordClient Client = new DiscordClient();
        private ProtoSettings proto;
        internal AuthSocket authSocket = new AuthSocket();
        // Track the active channel ID for real-time updates
        private string _activeChannelId;
        public SynchronizationContext _uiContext;
        // This is to verify what users is in the recents list, used for message handling in WebSockets so we can refresh the list
        public Dictionary<string, string> _recentChannelMap = new Dictionary<string, string>();
        private readonly Dictionary<string, Conversation> _dmPreviews = new Dictionary<string, Conversation>();
        private readonly Dictionary<string, string> _dmPreviewMessageIds = new Dictionary<string, string>();
        private readonly Dictionary<string, string> _lastMessageIds = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly object _previewGate = new object();
        private readonly object _lastMessageGate = new object();
        // The current user
        private User _currentUser;

        // Magic numbers used for some stuff...
        private const int WARNING_WS_MS = 5000;
        private const int CACHE_LIMIT = 1000;
        private const int DM_CHANNEL_TYPE = 1;
        private const int GROUP_CHANNEL_TYPE = 3;
        internal const int API_VERSION = 9;

        // String constants
        private const string USERS_ME = "users/@me";

        // Observable collections used in the Skymu UI
        public ObservableCollection<User> TypingUsersList { get; private set; } = new ObservableCollection<User>();

        public readonly Dictionary<string, HashSet<string>> _typingUsersPerChannel = new Dictionary<string, HashSet<string>>();
        internal static Dictionary<string, string> UserIdToChannelId = new Dictionary<string, string>();

        public ClickableConfiguration[] ClickableConfigurations
        {
            get
            {
                return new ClickableConfiguration[]
                {
                    new ClickableConfiguration(ClickableItemType.User, "<@!", ">"),
                    new ClickableConfiguration(ClickableItemType.User, "<@", ">"),
                    new ClickableConfiguration(ClickableItemType.ServerRole, "<@&", ">"),
                    new ClickableConfiguration(ClickableItemType.ServerChannel, "<#", ">")
                };
            }
        }

        private enum ListType
        {
            Contacts,
            Recents,
            Servers
        }

        private static void TrimMap<TKey, TValue>(Dictionary<TKey, TValue> map, TKey keepKey = default)
        {
            while (map.Count > CACHE_LIMIT)
            {
                TKey removeKey = default;
                bool found = false;
                foreach (var key in map.Keys)
                {
                    if (EqualityComparer<TKey>.Default.Equals(key, keepKey))
                        continue;
                    removeKey = key;
                    found = true;
                    break;
                }
                if (!found)
                    break;
                map.Remove(removeKey);
            }
        }

        #endregion

        #region Authentication and basic plugin init

        public Core()
        {
            authSocket.CaptchaHandler = r => CaptchaSolver?.Invoke(r) ?? Task.FromResult<string>(null);
        }

        // SHared auth Yggdrasil functions

        public async Task<LoginResult> Authenticate(SavedCredential credential)
        {
            DiscordToken = credential.PasswordOrToken;
            if (string.IsNullOrWhiteSpace(DiscordToken))
            {
                return LoginResult.Failure;
            }

            return await StartClient().ConfigureAwait(false);
        }

        public async Task<LoginResult> Authenticate(AuthenticationMethod authType, string username, string password = null)
        {
            if (authType == AuthenticationMethod.Token)
            {
                DiscordToken = username;
            }
            else if (authType == AuthenticationMethod.Password)
            {
                if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
                {
                    DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, "Please enter both your email and password."));
                    return LoginResult.Failure;
                }
                return await PasswordLogin(username.Trim(), password).ConfigureAwait(false);
            }
            else if (authType == AuthenticationMethod.QRCode)
                return LoginResult.TwoFARequired;
            else
                return LoginResult.UnsupportedAuthType;

            return await StartClient();
        }

        public Task<LoginResult> AuthenticateTwoFA(string code)
        {
            if (_disposed)
                return Task.FromResult(LoginResult.Failure);
            if (!string.IsNullOrEmpty(_pendingTicket))
                return PasswordTwoFA(code);

            var tcs = new TaskCompletionSource<LoginResult>(TaskCreationOptions.RunContinuationsAsynchronously);

            async Task Complete(string message)
            {
                if (message == null || _disposed || authSocket.IsDisposed)
                {
                    tcs.TrySetResult(LoginResult.Failure);
                    return;
                }

                try
                {
                    DiscordToken = message;
                    tcs.TrySetResult(await StartClient().ConfigureAwait(false));
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("2FA completion failed: " + ex.Message);
                    tcs.TrySetResult(LoginResult.Failure);
                }
            }

            void completedHandler(object sender, string message)
            {
                authSocket.UnsubscribeTokenRecieved(completedHandler);
                _ = Complete(message);
            }

            if (!authSocket.TrySubscribeTokenRecieved(completedHandler))
                tcs.TrySetResult(LoginResult.Failure);

            return tcs.Task;
        }

        // Password login stuff

        private void ClearPending2FA()
        {
            _pendingTicket = null;
            _pendingFingerprint = null;
            _pendingInstanceId = null;
        }

        // POST /auth/fingerprint
        private async Task<string> FetchFingerprint()
        {
            string resp = await Client.Send("auth/fingerprint", HttpMethod.Post, null, new { }).ConfigureAwait(false);
            if (resp == null || resp.StartsWith("[API/"))
            {
                DialogTube?.Invoke(this, new DialogBottle(DialogType.Error,
                    "Could not communicate with Discord's servers. Check your internet connection and proxy settings.\n\n"
                    + resp?.Replace("[API/RequestError]", string.Empty)));
                return null;
            }

            try
            {
                return JsonNode.Parse(resp)?["fingerprint"]?.GetValue<string>();
            }
            catch
            {
                return null;
            }
        }

        // POST /auth/login
        private async Task<LoginResult> PasswordLogin(string email, string password)
        {
            ClearPending2FA();

            string fingerprint = await FetchFingerprint().ConfigureAwait(false);
            if (string.IsNullOrEmpty(fingerprint))
            {
                DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, "Login error: Discord did not return a login fingerprint. Please try again."));
                return LoginResult.Failure;
            }

            var body = new
            {
                login = email,
                password = password,
                undelete = false,
                gift_code_sku_id = (string)null,
                login_source = (string)null
            };

            string resp = await Client.Send("auth/login", HttpMethod.Post, null, body, null, null,
                new Dictionary<string, string> { { "X-Fingerprint", fingerprint } }).ConfigureAwait(false);

            JsonNode node = null;
            try { node = JsonNode.Parse(resp); } catch { }

            if (node?["captcha_key"] != null && CaptchaSolver != null)
            {
                string solved = await (CaptchaSolver?.Invoke(new CaptchaRequest
                {
                    SiteKey = node["captcha_sitekey"]?.GetValue<string>(),
                    RqData = node["captcha_rqdata"]?.GetValue<string>(),
                    RqToken = node["captcha_rqtoken"]?.GetValue<string>(),
                    Service = node["captcha_service"]?.GetValue<string>(),
                    Host = "discord.com"
                }) ?? Task.FromResult<string>(null));

                if (solved == null)
                {
                    ClearPending2FA();
                    return LoginResult.Failure; // cancelled
                }

                resp = await Client.Send("auth/login", HttpMethod.Post, null, body, null, null,
                    new Dictionary<string, string>
                    {
            { "X-Fingerprint", fingerprint },
            { "X-Captcha-Key", solved },
            { "X-Captcha-Rqtoken", node["captcha_rqtoken"]?.GetValue<string>() ?? "" }
                    }).ConfigureAwait(false);
            }

            return await HandleAuthResponse(resp, fingerprint, "Invalid email or password.").ConfigureAwait(false);
        }

        // POST /auth/mfa/totp (for 2fa)
        private async Task<LoginResult> PasswordTwoFA(string code)
        {
            code = (code ?? string.Empty).Replace(" ", string.Empty).Trim();
            if (code.Length == 0)
            {
                DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, "Please enter your two-factor authentication code."));
                return LoginResult.Failure;
            }

            var body = new
            {
                code = code,
                ticket = _pendingTicket,
                login_source = (string)null,
                gift_code_sku_id = (string)null,
                login_instance_id = string.IsNullOrEmpty(_pendingInstanceId) ? null : _pendingInstanceId
            };

            string resp = await Client.Send("auth/mfa/totp", HttpMethod.Post, null, body, null, null,
                new Dictionary<string, string> { { "X-Fingerprint", _pendingFingerprint } }).ConfigureAwait(false);

            return await HandleAuthResponse(resp, _pendingFingerprint, "Invalid two-factor code.").ConfigureAwait(false);
        }

        private async Task<LoginResult> HandleAuthResponse(string resp, string fingerprint, string fallbackError)
        {
            if (string.IsNullOrEmpty(resp) || resp.StartsWith("[API/"))
            {
                DialogTube?.Invoke(this, new DialogBottle(DialogType.Error,
                    "Could not communicate with Discord's servers. Check your internet connection and proxy settings.\n\n"
                    + resp?.Replace("[API/RequestError]", string.Empty)));
                return LoginResult.Failure;
            }

            JsonObject json;
            try
            {
                json = JsonNode.Parse(resp).AsObject();
            }
            catch
            {
                DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, "Discord returned an unexpected response:\n\n" + resp));
                return LoginResult.Failure;
            }

            string token = json["token"]?.GetValue<string>();
            if (!string.IsNullOrEmpty(token))
            {
                ClearPending2FA();
                DiscordToken = token;
                return await StartClient().ConfigureAwait(false);
            }

            string ticket = json["ticket"]?.GetValue<string>();
            if (!string.IsNullOrEmpty(ticket))
            {
                _pendingTicket = ticket;
                _pendingFingerprint = fingerprint;
                _pendingInstanceId = json["login_instance_id"]?.GetValue<string>();
                return LoginResult.TwoFARequired;
            }

            if (json["captcha_key"] != null)
            {
                ClearPending2FA();
                DialogTube?.Invoke(this, new DialogBottle(DialogType.Error,
                    "Discord is requesting a CAPTCHA for this login, which we can't solve at the moment.\n\n" +
                    "Try to use token login instead. We are working on adding CAPTCHA."));
                return LoginResult.Failure;
            }

            string serverMsg = json["message"]?.GetValue<string>();
            if (string.IsNullOrEmpty(serverMsg) && json["errors"] != null)
                serverMsg = json["errors"].ToJsonString();

            DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, serverMsg ?? fallbackError));
            return LoginResult.Failure;
        }

        // QR stuff

        public async Task<string> GetQRCode()
        {
            if (_disposed)
                return null;

            var tcs = new TaskCompletionSource<string>();
            void handler(object sender, string message)
            {
                authSocket.UnsubscribeQRCodeGenerated(handler);
                tcs.TrySetResult(message ?? "discord-shutdown");
            }

            if (!authSocket.TrySubscribeQRCodeGenerated(handler))
                tcs.TrySetResult("discord-shutdown");
            bool started;
            try
            {
                started = await authSocket.StartSocket().ConfigureAwait(false);
            }
            catch
            {
                authSocket.UnsubscribeQRCodeGenerated(handler);
                throw;
            }
            if (!started)
                tcs.TrySetResult("discord-shutdown");
            string qr = await tcs.Task.ConfigureAwait(false);
            if (_disposed || authSocket.IsDisposed || qr == "discord-shutdown")
                return null;
            if (qr == "discord-close")
            {
                DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, "Discord cancelled this QR login session. This can happen because:\n\n- You might be taking too long to scan the code" +
                    "\n- Discord updated something on their side and the plugin doesn't work anymore\n- You tried to scan the code using an old version of the Discord app or something like Aliucord"));
                return null;
            }
            else return qr;
        }

        public Task<SavedCredential> StoreCredential()
        {
            return Task.FromResult(new SavedCredential(_currentUser, DiscordToken, AuthenticationMethod.Token, InternalName));
        }

        public async Task<LoginResult> StartClient()
        {
            string userCheckTkn = await Client.Send(USERS_ME, HttpMethod.Get, DiscordToken, null, null, null).ConfigureAwait(false);
            if (userCheckTkn.Contains("username"))
            {
                // Parse and store details
                var parsedUser = JsonNode.Parse(userCheckTkn).AsObject();

                string id = parsedUser["id"]?.GetValue<string>();
                string username = parsedUser["username"]?.GetValue<string>() ?? "Anonymous";
                string displayName = parsedUser["global_name"]?.GetValue<string>() ?? username;
                string avatarHash = parsedUser["avatar"]?.GetValue<string>();
                _currentUser = new User(
                    displayName,
                    username,
                    id,
                    null,
                    PresenceStatus.Offline,
                    avatar_hash: avatarHash
                );
                return LoginResult.Success;
            }
            else
            {
                if (userCheckTkn.Contains("401: Unauthorized"))
                {
                    DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, "Your token has been rejected, possibly due to a display name, username, or password change, or simply because it is invalid.\n\nPlease retrieve a new token."));
                }
                else if (userCheckTkn.Contains("[API/ParseError]"))
                {
                    DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, "That doesn't look like a Discord token. This is NOT a bug in the application, you've made a mistake when fetching or pasting your token.\n\n1)" +
" Make sure you removed the quotation marks around the token.\n2) Make sure you pasted the right type of token in.\n3) Ensure your token doesn't have 'token:' in front of it."));
                }
                else if (userCheckTkn.Contains("[API/RequestError]"))
                {
                    DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, "Could not communicate with Discord's servers. Check your internet connection and proxy settings.\n\n" + userCheckTkn.Replace("[API/RequestError]", string.Empty)));
                }
                else
                {
                    DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, "An unknown error occurred during the login process. Please try again.\n\n" + userCheckTkn));
                }
                return LoginResult.Failure;
            }
        }

        public async Task<User> GetUserInfo()
        {
            try
            {
                WebSocketManager.EnsureConnected(DiscordToken, OnWebSocketMessageReceived, this); // fixes the websocket bug YEAAAAAAAAA
                WebSocketManager.UnsubscribeIncomingCall(_incomingCallHandler);
                _incomingCallHandler = (sender, data) =>
                {
                    string channelId = data["channel_id"]?.GetValue<string>();
                    if (string.IsNullOrEmpty(channelId)) return;
                    if (((JsonArray)data["ringing"])?.Any(id => id?.GetValue<string>() == _currentUser?.Identifier) != true) return;
                    string callerId = data["ongoing_rings"]?[_currentUser?.Identifier]?.GetValue<string>();
                    IncomingCallTube?.Invoke(this, new CallBottle(new DirectMessage(UserStore.Get(callerId), 0, channelId), CallState.Ringing));
                };
                WebSocketManager.SubscribeIncomingCall(_incomingCallHandler);
                _uiContext = SynchronizationContext.Current;


                proto = new ProtoSettings(DiscordToken);
            }
            catch (Exception ex) { DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, "Unexpected error while attempting to initialize WebSocket.\n\n" + ex.ToString())); }
            JsonObject parsedDetails = null;
            try
            {
                string userDetails = await Client.Send(
                    USERS_ME,
                    HttpMethod.Get,
                    DiscordToken,
                    null, null, null).ConfigureAwait(false);

                parsedDetails = JsonNode.Parse(userDetails).AsObject();

                var readyTask = WebSocketManager.WaitUntilReady(TimeSpan.FromSeconds(30));
                var delayTask = Task.Delay(WARNING_WS_MS);

                if (await Task.WhenAny(readyTask, delayTask) == delayTask)
                {
                    DialogTube?.Invoke(this, new DialogBottle(
                        DialogType.Warning,
                        "The WebSocket is taking an unusually long time to initialize. " +
                        "This could be due to slow internet speeds or Discord throttling the connection."));
                }

                if (!await readyTask)
                {
                    DialogTube?.Invoke(this, new DialogBottle(
                        DialogType.Error,
                        "The WebSocket failed to initialize. This could be due to network errors, an outdated network stack, or Discord forcibly closing the connection."));
                    return null;
                }

                string avatarHash = parsedDetails["avatar"]?.GetValue<string>();
                if (!string.IsNullOrEmpty(avatarHash))
                    _currentUser.AvatarHash = avatarHash;

                _currentUser.ConnectionStatus = UserStore.Get("0")?.ConnectionStatus ?? PresenceStatus.Offline;
                _currentUser.Status = UserStore.Get(_currentUser.Identifier)?.Status;

                return _currentUser;
            }
            catch (Exception ex)
            {
                DialogTube?.Invoke(this, new DialogBottle(
                    DialogType.Error,
                    $"Parse error: {ex.Message}\nResponse from server:\n{parsedDetails?.ToJsonString() ?? "null"}"));
                return null;
            }
        }

        public async Task PopulateProfileData(User user)
        {
            if (user == null || string.IsNullOrEmpty(user.Identifier) || user.HasRichProfile)
                return;

            try
            {
                string response = await Client.Send(
                    $"/users/{user.Identifier}/profile?type=popout&with_mutual_guilds=true&with_mutual_friends=true&with_mutual_friends_count=false",
                    HttpMethod.Get,
                    DiscordToken,
                    null, null, null).ConfigureAwait(false);

                if (string.IsNullOrEmpty(response) || response.StartsWith("[API/"))
                    return;

                JsonObject root = JsonNode.Parse(response)?.AsObject();
                if (root == null)
                    return;

                JsonObject profile = root["user_profile"] as JsonObject;
                JsonObject profileUser = root["user"] as JsonObject;

                string bio = profile?["bio"]?.GetValue<string>()
                    ?? profileUser?["bio"]?.GetValue<string>()
                    ?? root["bio"]?.GetValue<string>();
                string pronouns = profile?["pronouns"]?.GetValue<string>();

                user.Biography = bio;
                user.Pronouns = pronouns;
                user.CreationDate = GetSnowflakeCreationDate(user.Identifier);

                if (root["mutual_friends_count"] != null)
                    user.MutualFriends = root["mutual_friends_count"].GetValue<int>();
                else if (root["mutual_friends"] is JsonArray mutualFriends)
                    user.MutualFriends = mutualFriends.Count;

                if (root["mutual_guilds"] is JsonArray mutualGuilds)
                    user.MutualServers = mutualGuilds.Count;

                var info = new List<KeyValuePair<string, string>>();

                string legacyUsername = root["legacy_username"]?.GetValue<string>();
                if (!string.IsNullOrEmpty(legacyUsername))
                    info.Add(new KeyValuePair<string, string>("Legacy username", legacyUsername));

                string premiumSince = root["premium_since"]?.GetValue<string>();
                if (!string.IsNullOrEmpty(premiumSince))
                    info.Add(new KeyValuePair<string, string>("Nitro since", FormatProfileDate(premiumSince)));

                string premiumGuildSince = root["premium_guild_since"]?.GetValue<string>();
                if (!string.IsNullOrEmpty(premiumGuildSince))
                    info.Add(new KeyValuePair<string, string>("Boosting since", FormatProfileDate(premiumGuildSince)));

                if (root["badges"] is JsonArray badges)
                {
                    int questsCompleted = 0;
                    foreach (var badgeNode in badges.OfType<JsonObject>())
                    {
                        string id = badgeNode["id"]?.GetValue<string>();
                        if (string.Equals(id, "legacy_username", StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (id != null && id.StartsWith("premium_tenure", StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (id != null && id.StartsWith("guild_booster", StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (string.Equals(id, "quest_completed", StringComparison.OrdinalIgnoreCase))
                        {
                            questsCompleted++;
                            continue;
                        }

                        string name = badgeNode["description"]?.GetValue<string>() ?? id;
                        if (string.IsNullOrEmpty(name))
                            continue;

                        if (string.Equals(id, "account_age", StringComparison.OrdinalIgnoreCase))
                        {
                            info.Add(new KeyValuePair<string, string>("Account age", GetAccountAgeName(user.CreationDate)));
                        }
                        else if (id != null && id.StartsWith("hypesquad_house_", StringComparison.OrdinalIgnoreCase))
                        {
                            string house = name;
                            const string prefix = "HypeSquad ";
                            if (house.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                                house = house.Substring(prefix.Length);
                            info.Add(new KeyValuePair<string, string>("HypeSquad", house));
                        }
                        else if (string.Equals(id, "gifting", StringComparison.OrdinalIgnoreCase))
                        {
                            string level = name;
                            const string prefix = "Gifting ";
                            if (level.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                                level = level.Substring(prefix.Length);
                            info.Add(new KeyValuePair<string, string>("Gifting level", level));
                        }
                        else
                        {
                            info.Add(new KeyValuePair<string, string>("Badge", name));
                        }
                    }

                    if (questsCompleted > 0)
                        info.Add(new KeyValuePair<string, string>("Completed quest", "Yes"));
                }

                user.AdditionalInfo = info.Count > 0 ? info : null;
                user.HasRichProfile = true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[Discord] PopulateProfileData failed: " + ex.Message);
            }
        }

        private static DateTime? GetSnowflakeCreationDate(string id)
        {
            if (!ulong.TryParse(id, out ulong snowflake))
                return null;
            long unixMs = (long)((snowflake >> 22) + 1420070400000UL);
            return new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMilliseconds(unixMs).UtcDateTime;
        }

        private static string GetAccountAgeName(DateTime? creationDate)
        {
            if (!creationDate.HasValue)
                return "Unknown";
            int years = (int)((DateTime.UtcNow - creationDate.Value).TotalDays / 365.25);
            if (years <= 1) return "Seed";
            if (years == 2) return "Sprout";
            if (years == 3) return "Sapling";
            if (years == 4) return "Bud";
            if (years == 5) return "Blossom";
            if (years == 6) return "Redwood";
            if (years == 7) return "Sequoia";
            if (years == 8) return "Bristlecone";
            if (years == 9) return "Stromatolite";
            return "Primordial";
        }

        private static string FormatProfileDate(string raw)
        {
            if (DateTimeOffset.TryParse(raw, out DateTimeOffset dto))
                return dto.ToLocalTime().ToString("MMMM dd, yyyy", System.Globalization.CultureInfo.InvariantCulture);
            return raw;
        }

        #endregion

        #region List population (contacts, servers, recents)

        public Task<List<DirectMessage>> FetchContacts() => FetchContactsOrConversations(ListType.Contacts)
    .ContinueWith(t => t.Result.OfType<DirectMessage>().ToList());

        public Task<List<Conversation>> FetchConversations() => FetchContactsOrConversations(ListType.Recents);

        public async Task<List<Server>> FetchServers()
        {
            var results = new List<Server>();
            try
            {
                var guilds = WebSocketManager.GetGuilds();
                foreach (var guildNode in guilds.OfType<JsonObject>())
                {
                    int memberCount = 0;
                    string guildId = guildNode["id"]?.GetValue<string>();
                    string guildName = guildNode["name"]?.GetValue<string>();
                    string iconHash = guildNode["icon"]?.GetValue<string>();
                    int.TryParse(guildNode["member_count"]?.ToString(), out memberCount);

                    if (string.IsNullOrWhiteSpace(guildId)) continue;

                    var channelList = new List<ServerChannel>();
                    var categoryMap = new Dictionary<string, string>();
                    var roleList = new List<Role>();
                    var roleById = new Dictionary<string, Role>(StringComparer.Ordinal);

                    if (guildNode["channels"] is JsonArray channels)
                    {
                        foreach (var ch in channels.OfType<JsonObject>())
                        {
                            int typeValue = -1;
                            if (!int.TryParse(ch["type"]?.ToString(), out typeValue))
                                typeValue = -1;

                            if (typeValue == 4)
                            {
                                string categoryId = ch["id"]?.GetValue<string>();
                                string categoryName = ch["name"]?.GetValue<string>();
                                if (!string.IsNullOrWhiteSpace(categoryId) && !string.IsNullOrWhiteSpace(categoryName))
                                    categoryMap[categoryId] = categoryName;
                            }
                        }

                        foreach (var ch in channels.OfType<JsonObject>())
                        {
                            string channelId = ch["id"]?.GetValue<string>();
                            string channelName = ch["name"]?.GetValue<string>();
                            if (string.IsNullOrWhiteSpace(channelId)) continue;
                            if (channelName == "___hidden___") continue;
                            TrackLastMessage(channelId, ch["last_message_id"]?.GetValue<string>());

                            int position = 0;
                            int.TryParse(ch["position"]?.ToString(), out position);
                            string parentId = ch["parent_id"]?.GetValue<string>();

                            int typeValue = -1;
                            if (!int.TryParse(ch["type"]?.ToString(), out typeValue))
                                typeValue = -1;

                            ChannelType channelType;
                            switch (typeValue)
                            {
                                case 0:
                                    channelType = ChannelType.Standard;

                                    bool everyoneDeniesSend = false;
                                    if (ch["permission_overwrites"] is JsonArray perms)
                                    {
                                        foreach (var perm in perms.OfType<JsonObject>())
                                        {
                                            string permId = perm["id"]?.GetValue<string>() ?? string.Empty;
                                            if (permId != guildId) continue;

                                            int deny = 0;
                                            int.TryParse(perm["deny"]?.ToString(), out deny);

                                            const int sendMessages = 0x400;
                                            if ((deny & sendMessages) != 0)
                                            {
                                                everyoneDeniesSend = true;
                                            }
                                        }
                                    }

                                    if (everyoneDeniesSend)
                                        channelType = ChannelType.ReadOnly;
                                    break;
                                case 2:
                                    channelType = ChannelType.Voice;
                                    break;
                                case 4:
                                    continue;
                                case 5:
                                    channelType = ChannelType.Announcement;
                                    break;
                                case 15:
                                    channelType = ChannelType.Forum;
                                    break;
                                default:
                                    channelType = ChannelType.NoAccess;
                                    break;
                            }
                            channelList.Add(new ServerChannel(channelName, channelId, guildId, 0, channelType, parentId, position, ch["topic"]?.GetValue<string>()));
                        }
                    }

                    if (guildNode["roles"] is JsonArray roles)
                    {
                        foreach (var r in roles.OfType<JsonObject>())
                        {
                            string roleId = r["id"]?.GetValue<string>();
                            string roleName = r["name"]?.GetValue<string>();
                            if (string.IsNullOrWhiteSpace(roleId)) continue;

                            ulong permissions = 0;
                            ulong.TryParse(r["permissions"]?.ToString(), out permissions);

                            uint color = 0;
                            uint.TryParse(r["color"]?.ToString(), out color);

                            int position = 0;
                            int.TryParse(r["position"]?.ToString(), out position);

                            bool hoist = r["hoist"]?.GetValue<bool>() ?? false;
                            bool mentionable = r["mentionable"]?.GetValue<bool>() ?? false;

                            // TODO add role icons like Aerochat
                            var role = new Role(roleName, roleId, color, null, hoist, mentionable, position, permissions);
                            roleList.Add(role);
                            roleById[roleId] = role;
                        }
                    }

                    var memberList = new List<ServerMember>();
                    var seenMembers = new HashSet<string>(StringComparer.Ordinal);
                    if (guildNode["members"] is JsonArray members)
                    {
                        foreach (var m in members.OfType<JsonObject>())
                        {
                            var userNode = m["user"] as JsonObject;
                            string memberId = userNode?["id"]?.GetValue<string>();
                            if (string.IsNullOrWhiteSpace(memberId) || !seenMembers.Add(memberId)) continue;

                            string nickname = m["nick"]?.GetValue<string>();
                            string displayName = userNode["global_name"]?.GetValue<string>()
                                ?? userNode["username"]?.GetValue<string>()
                                ?? memberId;
                            string username = userNode["username"]?.GetValue<string>() ?? memberId;

                            var memberRoles = new List<Role>();
                            if (m["roles"] is JsonArray memberRoleIds)
                            {
                                foreach (var roleIdNode in memberRoleIds)
                                {
                                    string memberRoleId = roleIdNode?.GetValue<string>();
                                    Role memberRole;
                                    if (memberRoleId != null && roleById.TryGetValue(memberRoleId, out memberRole))
                                        memberRoles.Add(memberRole);
                                }
                            }

                            var memberUser = await UserStore.GetOrCreateWithAvatar(
                                memberId,
                                displayName,
                                username,
                                userNode?["avatar"]?.GetValue<string>()
                            );
                            memberList.Add(new ServerMember(memberUser, memberRoles, nickname));
                        }
                    }

                    GuildRoleStore.CacheGuild(guildId, roleList, channelList);

                    results.Add(new Server(
                        guildName,
                        guildId,
                        memberList,
                        roleList,
                        channelList,
                        category_map: categoryMap,
                        member_count: memberCount,
                        avatar_hash: iconHash
                    ));
                }
            }
            catch (Exception ex)
            {
                DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, $"Failed to populate servers: {ex.Message}"));
                return new List<Server>();
            }

            return await OrderServers(results).ConfigureAwait(false);
        }

        private async Task<List<Server>> OrderServers(List<Server> servers)
        {
            if (servers == null || servers.Count < 2 || proto == null)
                return servers;

            try
            {
                if (proto._proto == null)
                    proto._proto = await proto.FetchProtoSettings().ConfigureAwait(false);

                var folders = proto._proto?.GuildFolders;
                var ranked = new List<string>();
                var seen = new HashSet<string>(StringComparer.Ordinal);

                if (folders != null)
                {
                    foreach (var folder in folders.Folders)
                        foreach (var id in folder.GuildIds)
                            if (seen.Add(id.ToString()))
                                ranked.Add(id.ToString());

                    foreach (var id in folders.GuildPositions)
                        if (seen.Add(id.ToString()))
                            ranked.Add(id.ToString());
                }

                var byId = new Dictionary<string, int>(StringComparer.Ordinal);
                for (int i = 0; i < ranked.Count; i++)
                    byId[ranked[i]] = i;

                int next = ranked.Count;
                var ordered = servers
                    .Select((server, readyIndex) => new
                    {
                        Server = server,
                        Rank = byId.TryGetValue(server.Identifier, out int rank) ? rank : int.MaxValue,
                        ReadyIndex = readyIndex,
                    })
                    .OrderBy(x => x.Rank == int.MaxValue ? next : x.Rank)
                    .ThenBy(x => x.ReadyIndex)
                    .Select(x => x.Server)
                    .ToList();

                for (int i = 0; i < ordered.Count; i++)
                    ordered[i].Position = i;

                return ordered;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[Discord] Could not read guild folder order: " + ex.Message);
                return servers;
            }
        }

        private async Task<List<Conversation>> FetchContactsOrConversations(ListType listType)
        {
            var results = new List<Conversation>();
            var previewTargets = listType == ListType.Recents ? new List<Conversation>() : null;
            try
            {
                var dscChannels = HelperMethods.GetUserChannels(listType == ListType.Recents);

                foreach (var channel in dscChannels)
                {
                    int type = channel["type"]?.GetValue<int>() ?? 0;

                    if (type == DM_CHANNEL_TYPE)
                    {
                        var recipients = channel["recipients"] as JsonArray;
                        if (recipients is null || recipients.Count == 0) continue;

                        var recipient = recipients[0] as JsonObject;
                        if (recipient is null) continue;

                        string userId = recipient["id"]?.GetValue<string>();
                        string channelId = channel["id"]?.GetValue<string>();
                        TrackLastMessage(channelId, channel["last_message_id"]?.GetValue<string>());

                        if (!UserIdToChannelId.ContainsKey(userId))
                        {
                            if (UserIdToChannelId.Count >= CACHE_LIMIT)
                                TrimMap(UserIdToChannelId, userId);
                            UserIdToChannelId.Add(userId, channelId);
                        }

                        string displayName = recipient["global_name"]?.GetValue<string>();
                        string dscUserName = recipient["username"]?.GetValue<string>();
                        string avatarHash = recipient["avatar"]?.GetValue<string>();

                        if (listType == ListType.Recents)
                        {
                            if (!_recentChannelMap.ContainsKey(channelId) && _recentChannelMap.Count >= CACHE_LIMIT)
                                TrimMap(_recentChannelMap, channelId);
                            _recentChannelMap[channelId] = userId;
                        }

                        var profileData = await UserStore.GetOrCreateWithAvatar(userId, displayName ?? dscUserName, dscUserName, avatarHash);

                        DateTime lastMessageTime = GetTimestampFromSnowflake(channel["last_message_id"]?.GetValue<string>());

                        if (listType == ListType.Recents)
                        {
                            var dm = new DirectMessage(profileData, await CountUnreadChannel(channel), channelId, lastMessageTime);
                            results.Add(dm);
                            if (lastMessageTime != DateTime.MinValue)
                                previewTargets.Add(dm);
                        }
                        else
                            results.Add(new DirectMessage(profileData, 0, channelId));
                    }
                    else if (type == GROUP_CHANNEL_TYPE && listType == ListType.Recents)
                    {
                        var recipients = channel["recipients"] as JsonArray;

                        User[] members = null;
                        if (recipients != null && recipients.Count > 0)
                        {
                            User[] temp = await Task.WhenAll(
                                recipients
                                    .OfType<JsonObject>()
                                    .Select(async r => await UserStore.GetOrCreateWithAvatar(
                                        r["id"]?.GetValue<string>() ?? "0",
                                        r["global_name"]?.GetValue<string>() ?? r["username"]?.GetValue<string>() ?? "Unknown",
                                        r["username"]?.GetValue<string>() ?? "Unknown",
                                        r["avatar"]?.GetValue<string>()
                                    ))
                            );

                            members = new User[temp.Length + 1];
                            members[0] = _currentUser;
                            Array.Copy(temp, 0, members, 1, temp.Length);
                        }

                        string channelId = channel["id"]?.GetValue<string>();
                        string groupName = channel["name"]?.GetValue<string>();
                        string avatarHash = channel["icon"]?.GetValue<string>();
                        TrackLastMessage(channelId, channel["last_message_id"]?.GetValue<string>());

                        if (!_recentChannelMap.ContainsKey(channelId) && _recentChannelMap.Count >= CACHE_LIMIT)
                            TrimMap(_recentChannelMap, channelId);
                        _recentChannelMap[channelId] = null;

                        if (string.IsNullOrWhiteSpace(groupName))
                        {
                            try
                            {
                                var recipientNames = recipients?
                                    .OfType<JsonObject>()
                                    .Select(r => r["global_name"]?.GetValue<string>() ?? r["username"]?.GetValue<string>())
                                    .Where(n => !string.IsNullOrWhiteSpace(n));

                                groupName = recipientNames != null ? string.Join(", ", recipientNames) : "N/A";
                            }
                            catch { DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, "Error constructing group name.")); }
                        }

                        DateTime lastMessageTime = GetTimestampFromSnowflake(channel["last_message_id"]?.GetValue<string>());

                        var group = new Group(
                            groupName,
                            channelId,
                            await CountUnreadChannel(channel),
                            members,
                            last_message_time: lastMessageTime,
                            avatar_hash: avatarHash
                        );
                        results.Add(group);
                        if (lastMessageTime != DateTime.MinValue)
                            previewTargets.Add(group);
                    }
                }
            }
            catch (Exception ex)
            {
                DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, $"Error while fetching list: {ex.Message}"));
                return new List<Conversation>();
            }

            if (previewTargets != null && previewTargets.Count > 0)
                await ApplyDmPreviews(previewTargets).ConfigureAwait(false);

            return results;
        }

        private async Task<int> CountUnreadChannel(JsonObject channel)
        {
            string channelId = channel["id"]?.GetValue<string>();
            string lastMessageId = channel["last_message_id"]?.GetValue<string>();
            if (channelId == null || lastMessageId == null)
                return 0;
            if (!WebSocketManager.IsUnread(channelId, lastMessageId))
                return 0;

            string lastReadId = WebSocketManager.GetLastReadId(channelId);
            string parameters = $"/channels/{channelId}/messages?limit=100";
            if (!string.IsNullOrEmpty(lastReadId))
                parameters += "&after=" + lastReadId;

            try
            {
                string encJson = await Client.Send(parameters, HttpMethod.Get, DiscordToken, null, null, null).ConfigureAwait(false);
                JsonNode parsed = JsonNode.Parse(encJson);
                if (!(parsed is JsonArray messages))
                    return 1;

                string selfId = _currentUser?.Identifier;
                int count = 0;
                foreach (var node in messages.OfType<JsonObject>())
                {
                    string authorId = ReadString(node["author"] as JsonObject, "id");
                    if (authorId != null && authorId == selfId)
                        continue;
                    count++;
                }
                return count;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[Discord] Could not count unread messages: " + ex.Message);
                return 1;
            }
        }

        private void TrackLastMessage(string channelId, string messageId)
        {
            if (string.IsNullOrEmpty(channelId) || string.IsNullOrEmpty(messageId))
                return;

            lock (_lastMessageGate)
            {
                _lastMessageIds[channelId] = messageId;
                TrimMap(_lastMessageIds, channelId);
            }
        }

        private string GetLastMessageId(string channelId)
        {
            if (string.IsNullOrEmpty(channelId))
                return null;

            lock (_lastMessageGate)
                return _lastMessageIds.TryGetValue(channelId, out string id) ? id : null;
        }

        public async Task<bool> MarkAsRead(Conversation conversation, string seenUpToMessageId = null)
        {
            if (conversation == null || string.IsNullOrEmpty(conversation.Identifier))
                return false;

            string channelId = conversation.Identifier;
            string lastMessageId = string.IsNullOrEmpty(seenUpToMessageId)
                ? GetLastMessageId(channelId)
                : seenUpToMessageId;

            conversation.UnreadCount = 0;
            UnreadTube?.Invoke(this, new UnreadBottle(channelId, 0));

            if (string.IsNullOrEmpty(lastMessageId))
                return true;

            try
            {
                string response = await Client.Send(
                    $"channels/{channelId}/messages/{lastMessageId}/ack",
                    HttpMethod.Post,
                    DiscordToken,
                    new { }
                ).ConfigureAwait(false);

                if (string.IsNullOrEmpty(response) || response.StartsWith("[API/", StringComparison.Ordinal))
                {
                    Debug.WriteLine("[Discord] Could not mark channel as read: " + response);
                    return false;
                }

                WebSocketManager.MarkRead(channelId, lastMessageId);
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[Discord] MarkAsRead failed: " + ex.Message);
                return false;
            }
        }

        private const int PreviewBatchSize = 30;

        private async Task ApplyDmPreviews(List<Conversation> targets)
        {
            lock (_previewGate)
            {
                _dmPreviews.Clear();
                _dmPreviewMessageIds.Clear();
                foreach (var conversation in targets)
                    _dmPreviews[conversation.Identifier] = conversation;
            }

            for (int offset = 0; offset < targets.Count; offset += PreviewBatchSize)
            {
                int count = Math.Min(PreviewBatchSize, targets.Count - offset);
                var ids = new string[count];
                for (int i = 0; i < count; i++)
                    ids[i] = targets[offset + i].Identifier;

                JsonArray messages = await PostPreloadMessages(ids).ConfigureAwait(false);
                if (messages == null)
                    return;

                foreach (var node in messages)
                {
                    var message = node as JsonObject;
                    if (message == null)
                        continue;

                    string channelId = ReadString(message, "channel_id");
                    Conversation conversation;
                    lock (_previewGate)
                    {
                        if (channelId == null || !_dmPreviews.TryGetValue(channelId, out conversation))
                            continue;
                    }

                        try
                    {
                        AssignPreview(conversation, ReadString(message, "id"), FormatPreview(message), false);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine("[Discord] Skipped one message preview: " + ex.Message);
                    }
                }
            }
        }

        private async Task<JsonArray> PostPreloadMessages(string[] channelIds)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                string resp = await Client.Send(
                    "channels/preload-messages",
                    HttpMethod.Post,
                    DiscordToken,
                    new { channel_ids = channelIds }).ConfigureAwait(false);

                if (string.IsNullOrEmpty(resp) || resp.StartsWith("[API/", StringComparison.Ordinal))
                {
                    Debug.WriteLine("[Discord] preload-messages was not sent");
                    return null;
                }

                JsonNode parsed;
                try
                {
                    parsed = JsonNode.Parse(resp);
                }
                catch
                {
                    Debug.WriteLine("[Discord] preload-messages returned a body that was not JSON");
                    return null;
                }

                var messages = parsed as JsonArray;
                if (messages != null)
                    return messages;

                var error = parsed as JsonObject;
                double retryAfter = -1;
                if (error != null && error["retry_after"] != null)
                {
                    try { retryAfter = error["retry_after"].GetValue<double>(); }
                    catch { retryAfter = 1; }
                }

                if (retryAfter >= 0 && attempt == 0)
                {
                    int delayMs = (int)Math.Min(5000, Math.Max(0, retryAfter * 1000));
                    await Task.Delay(delayMs).ConfigureAwait(false);
                    continue;
                }

                Debug.WriteLine("[Discord] preload-messages was declined. Remaining previews were left blank.");
                return null;
            }

            return null;
        }

        private string FormatPreview(JsonObject message)
        {
            string authorId = ReadString(message["author"] as JsonObject, "id");
            string label = authorId != null && authorId == _currentUser?.Identifier
                ? "You"
                : ReadString(message["author"] as JsonObject, "global_name")
                    ?? ReadString(message["author"] as JsonObject, "username")
                    ?? "Someone";

            string content = ReadString(message, "content");
            if (message["mentions"] is JsonArray mentions)
                content = HelperMethods.ReplaceIDWithName(mentions, content);
            content = OneLine(content);

            if (content == null && message["attachments"] is JsonArray attachments && attachments.Count > 0)
                content = OneLine(ReadString(attachments[0] as JsonObject, "filename"));

            if (content == null)
            {
                var stickers = message["sticker_items"] as JsonArray ?? message["stickers"] as JsonArray;
                if (stickers != null && stickers.Count > 0)
                    content = OneLine(ReadString(stickers[0] as JsonObject, "name"));
            }

            if (content == null)
                return null;
            return label + ": " + content;
        }

        private static string ReadString(JsonObject obj, string key)
        {
            if (obj == null)
                return null;
            try
            {
                return obj[key]?.GetValue<string>();
            }
            catch
            {
                return null;
            }
        }

        private static string OneLine(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;

            var line = new StringBuilder(text.Length);
            bool pendingSpace = false;
            foreach (char c in text)
            {
                if (char.IsWhiteSpace(c))
                {
                    if (line.Length > 0)
                        pendingSpace = true;
                    continue;
                }

                if (pendingSpace)
                {
                    line.Append(' ');
                    pendingSpace = false;
                }
                line.Append(c);
            }

            return line.Length == 0 ? null : line.ToString();
        }

        private void RememberLivePreview(HelperClasses.DiscordMessageReceivedEventArgs e, bool onlyIfCurrent)
        {
            Conversation conversation;
            lock (_previewGate)
            {
                if (!_dmPreviews.TryGetValue(e.ChannelId, out conversation))
                    return;
                if (onlyIfCurrent)
                {
                    string currentId;
                    if (!_dmPreviewMessageIds.TryGetValue(e.ChannelId, out currentId) || currentId != e.Identifier)
                        return;
                }
            }

            string body = OneLine(e.Text);
            if (body == null && e.Attachments != null && e.Attachments.Length > 0)
                body = OneLine(e.Attachments[0]?.Name) ?? "Attachment";
            if (body == null)
                return;

            string label = e.Sender != null && e.Sender.Identifier == _currentUser?.Identifier
                ? "You"
                : e.Sender?.DisplayName ?? "Someone";
            AssignPreview(conversation, e.Identifier, label + ": " + body, true);
        }

        private void RefreshPreviewIfRemoved(string channelId, string messageId)
        {
            lock (_previewGate)
            {
                string currentId;
                if (!_dmPreviews.ContainsKey(channelId)
                    || !_dmPreviewMessageIds.TryGetValue(channelId, out currentId)
                    || currentId != messageId)
                    return;
            }

            _ = RefreshOnePreview(channelId);
        }

        private async Task RefreshOnePreview(string channelId)
        {
            try
            {
                JsonArray messages = await PostPreloadMessages(new[] { channelId }).ConfigureAwait(false);
                if (messages == null)
                    return;

                Conversation conversation;
                lock (_previewGate)
                {
                    if (!_dmPreviews.TryGetValue(channelId, out conversation))
                        return;
                }

                JsonObject match = null;
                foreach (var node in messages)
                {
                    var message = node as JsonObject;
                    if (message != null && ReadString(message, "channel_id") == channelId)
                    {
                        match = message;
                        break;
                    }
                }

                if (match == null)
                    AssignPreview(conversation, null, null, true);
                else
                    AssignPreview(conversation, ReadString(match, "id"), FormatPreview(match), true);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[Discord] Could not refresh one message preview: " + ex.Message);
            }
        }

        private void AssignPreview(Conversation conversation, string messageId, string preview, bool replaceExisting)
        {
            void Apply()
            {
                lock (_previewGate)
                {
                    if (_dmPreviews.TryGetValue(conversation.Identifier, out var current) && !ReferenceEquals(current, conversation))
                        return;
                    if (!replaceExisting && messageId != null
                        && _dmPreviewMessageIds.TryGetValue(conversation.Identifier, out var existing)
                        && IsNewerSnowflake(existing, messageId))
                        return;
                    if (messageId != null)
                    {
                        _dmPreviewMessageIds[conversation.Identifier] = messageId;
                        TrimMap(_dmPreviewMessageIds, conversation.Identifier);
                    }
                    else
                        _dmPreviewMessageIds.Remove(conversation.Identifier);
                }
                conversation.Description = preview;
            }

            if (_uiContext != null && SynchronizationContext.Current != _uiContext)
                _uiContext.Post(_ => Apply(), null);
            else
                Apply();
        }

        private static bool IsNewerSnowflake(string left, string right)
        {
            ulong current;
            ulong incoming;
            if (!ulong.TryParse(left, out current) || !ulong.TryParse(right, out incoming))
                return false;
            return current > incoming;
        }

        private static void SplitDiscordUsername(string query, out string username, out string discriminator)
        {
            string value = (query ?? string.Empty).Trim().TrimStart('@');
            discriminator = null;
            int hash = value.LastIndexOf('#');
            if (hash > 0 && hash < value.Length - 1)
            {
                string candidate = value.Substring(hash + 1);
                if (candidate.Length == 4 && candidate.All(c => c >= '0' && c <= '9'))
                {
                    discriminator = candidate;
                    value = value.Substring(0, hash);
                }
            }
            username = value;
        }

        public async Task<Metadata[]> FindNewContact(string query)
        {
            TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>();
            DialogTube?.Invoke(this, new DialogBottle(DialogType.Choice,
    "ADDING FRIENDS FLAGS AND MAY TEMPORARILY DISABLE YOUR DISCORD ACCOUNT. Would you like to continue? Only click Yes if you are a developer or using a throwaway account.",
    (yes) => tcs.TrySetResult(yes)));
            var choiceTask = tcs.Task;
            if (await Task.WhenAny(choiceTask, Task.Delay(TimeSpan.FromSeconds(60))) != choiceTask)
                return Array.Empty<Metadata>();
            SplitDiscordUsername(query, out string username, out _);
            if (string.IsNullOrWhiteSpace(username))
                return Array.Empty<Metadata>();

            User cached = UserStore.FindByUsername(username);
            if (cached != null)
                return new Metadata[] { cached };

            string lookup = query.Trim();
            return new Metadata[] { new User(username, lookup, lookup) };
        }

        public async Task<bool> AddContact(Metadata metadata, string message)
        {
            if (!(metadata is User user))
            {
                DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, "Select a Discord user to add."));
                return false;
            }

            SplitDiscordUsername(user.Username, out string username, out string discriminator);
            if (string.IsNullOrWhiteSpace(username))
                SplitDiscordUsername(user.Identifier, out username, out discriminator);
            if (string.IsNullOrWhiteSpace(username))
            {
                DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, "Enter a Discord username to add."));
                return false;
            }

            string note = string.IsNullOrEmpty(message) ? null : message.Length > 120 ? message.Substring(0, 120) : message;
            var payload = new Dictionary<string, object>
            {
                { "username", username },
                { "discriminator", discriminator },
                { "note", note }
            };

            string response = null;
            Dictionary<string, string> captchaHeaders = null;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                response = await Client.Send("users/@me/relationships", HttpMethod.Post, DiscordToken, payload, headers: captchaHeaders).ConfigureAwait(false);
                if (string.IsNullOrEmpty(response))
                    break;

                JsonObject errorNode = null;
                try { errorNode = JsonNode.Parse(response) as JsonObject; } catch { }
                Func<CaptchaRequest, Task<string>> solver = CaptchaSolver;
                if (errorNode?["captcha_key"] == null || solver == null)
                    break;

                string solved = await solver(new CaptchaRequest
                {
                    SiteKey = errorNode["captcha_sitekey"]?.GetValue<string>(),
                    RqData = errorNode["captcha_rqdata"]?.GetValue<string>(),
                    RqToken = errorNode["captcha_rqtoken"]?.GetValue<string>(),
                    Service = errorNode["captcha_service"]?.GetValue<string>(),
                    Host = "discord.com"
                }).ConfigureAwait(false);
                if (string.IsNullOrEmpty(solved))
                    return false;

                captchaHeaders = new Dictionary<string, string>
                {
                    ["X-Captcha-Key"] = solved,
                    ["X-Captcha-Rqtoken"] = errorNode["captcha_rqtoken"]?.GetValue<string>() ?? ""
                };
            }

            if (!string.IsNullOrEmpty(response))
            {
                string reason = response;
                try
                {
                    JsonNode node = JsonNode.Parse(response);
                    reason = node?["message"]?.GetValue<string>() ?? node?["errors"]?.ToJsonString() ?? response;
                }
                catch { }
                DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, $"Could not add {username} on Discord: {reason}"));
                return false;
            }

            User added = await ResolveAddedUser(username).ConfigureAwait(false) ?? user;
            added = UserStore.GetOrCreate(
                added.Identifier,
                added.DisplayName ?? added.Username ?? username,
                added.Username ?? username
            );
            string channelId = UserIdToChannelId.TryGetValue(added.Identifier, out string mappedChannelId) ? mappedChannelId : added.Identifier;
            var dm = new DirectMessage(added, 0, channelId);
            ListTube?.Invoke(this, new ListItemUpdatedBottle(Yggdrasil.Enumerations.ListType.Contacts, dm));
            ListTube?.Invoke(this, new ListItemUpdatedBottle(Yggdrasil.Enumerations.ListType.Conversations, dm));
            return true;
        }

        private async Task<User> ResolveAddedUser(string username)
        {
            string response = await Client.Send("users/@me/relationships", HttpMethod.Get, DiscordToken).ConfigureAwait(false);
            if (string.IsNullOrEmpty(response))
                return null;

            try
            {
                if (!(JsonNode.Parse(response) is JsonArray relationships))
                    return null;

                foreach (var node in relationships.OfType<JsonObject>())
                {
                    int type = node["type"]?.GetValue<int>() ?? 0;
                    JsonObject target = node["user"] as JsonObject;
                    string targetUsername = target?["username"]?.GetValue<string>();
                    if ((type != 1 && type != 4) || !string.Equals(targetUsername, username, StringComparison.OrdinalIgnoreCase))
                        continue;

                    string id = target["id"]?.GetValue<string>();
                    if (string.IsNullOrWhiteSpace(id))
                        continue;

                    return await UserStore.GetOrCreateWithAvatar(
                        id,
                        target["global_name"]?.GetValue<string>() ?? targetUsername,
                        targetUsername,
                        target["avatar"]?.GetValue<string>()
                    ).ConfigureAwait(false);
                }
            }
            catch { }
            return null;
        }

        #endregion

        #region Fetching and sending messages

        private CancellationTokenSource _fetchCts; // omega: fix message overlap bug

        public async Task<List<ConversationItem>> FetchMessages(Conversation conversation, Fetch fetch_type, int message_count, string identifier)
        {
            if (_fetchCts != null)
            {
                _fetchCts.Cancel();
                _fetchCts.Dispose();
            }

            _fetchCts = new CancellationTokenSource();
            CancellationToken token = _fetchCts.Token;

            if (_uiContext != null)
                _uiContext.Post(_ => { if (!_disposed) TypingUsersList.Clear(); }, null);
            else
                TypingUsersList.Clear();
            List<ConversationItem> messageList = new List<ConversationItem>();

            if (!HelperMethods.TryToGetChannelId(conversation.Identifier, out var channelId) || fetch_type == Fetch.Oldest)
                return messageList;

            _activeChannelId = channelId;
            string parameters = $"/channels/{channelId}/messages?limit={message_count}";
            if (fetch_type == Fetch.AfterIdentifier) parameters += "&after=" + identifier;
            else if (fetch_type == Fetch.BeforeIdentifier) parameters += "&before=" + identifier;

            try
            {
                token.ThrowIfCancellationRequested();
                string encJson = await Client.Send(parameters, HttpMethod.Get, DiscordToken, null, null, null, null, token);
                var parsed = JsonNode.Parse(encJson);
                token.ThrowIfCancellationRequested();

                if (!(parsed is JsonArray messages))
                {
                    if (parsed is JsonObject msg)
                    {
                        string text = string.Empty;
                        switch (msg["code"].GetValue<int>())
                        {
                            case 50001:
                                text = "You do not have access to this server channel.";
                                break;
                            default:
                                text = $"Discord says: {msg["message"].GetValue<string>()}\n\nError code {msg["code"].GetValue<string>()}";
                                break;
                        }
                        DialogTube?.Invoke(this, new DialogBottle(DialogType.Warning, text));
                    }
                    else
                    {
                        DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, $"Unexpected response format: {encJson}"));
                    }
                    return new List<ConversationItem>();
                }

                foreach (var node in messages.Reverse())
                {
                    token.ThrowIfCancellationRequested();
                    var item = await MessageParser.ParseMessage(node, false, token);
                    if (item != null)
                        messageList.Add(item);
                }

                if (fetch_type == Fetch.NewestAfterIdentifier && identifier != null)
                    return messageList.Where(m => ulong.Parse(m.Identifier) > ulong.Parse(identifier)).ToList();

                return messageList;
            }
            catch (OperationCanceledException)
            {
                return new List<ConversationItem>(); // expected case
            }
            catch (Exception ex)
            {
                string message = $"Failed to load conversation: {ex.Message}";
                if (message.Contains("is an invalid start of a value")) message = "You are not connected to the internet, or Discord's servers are down.";
                DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, message));
                _activeChannelId = null;
                return new List<ConversationItem>();
            }
        }

        public async Task<bool> SendMessage(Conversation conversation, string text, Attachment attachment, string parent_message_identifier, bool action, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(conversation.Identifier) || (string.IsNullOrWhiteSpace(text) && attachment is null))
                return false;

            if (!HelperMethods.TryToGetChannelId(conversation.Identifier, out var channelId))
                return false;

            // edit message typeshit
            if (!string.IsNullOrWhiteSpace(text) && text.StartsWith("s/"))
            {
                var sedMatch = System.Text.RegularExpressions.Regex.Match(text, @"^s/([^/]+)/([^/]*)/?$");
                if (sedMatch.Success)
                {
                    string oldText = sedMatch.Groups[1].Value;
                    string newText = sedMatch.Groups[2].Value;

                    try
                    {
                        // fetch so it finds ur last msg
                        string parameters = $"/channels/{channelId}/messages?limit=20";
                        using (var lookupCts = new CancellationTokenSource())
                        {
                            var mediaToken = lookupCts.Token;
                            string encJson = await Client.Send(parameters, HttpMethod.Get, DiscordToken, null, null, null, null, mediaToken).ConfigureAwait(false);
                            var parsed = JsonNode.Parse(encJson);

                            if (parsed is JsonArray messages)
                            {
                                foreach (var node in messages)
                                {
                                    var item = await MessageParser.ParseMessage(node, false, mediaToken).ConfigureAwait(false);

                                    if (item is Message msg && msg.Author?.Identifier == _currentUser?.Identifier)
                                    {
                                        string modifiedText = msg.Text.Replace(oldText, newText);
                                        return await EditMessage(conversation, msg.Identifier, modifiedText).ConfigureAwait(false);
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"Failed to edit message with SED: {ex.Message}");
                    }
                }
            }

            // delete message typeshit
            if (!string.IsNullOrWhiteSpace(text) && text.Trim() == "d/")
            {
                try
                {
                    // fetch so it finds ur last msg
                    string parameters = $"/channels/{channelId}/messages?limit=20";
                    using (var lookupCts = new CancellationTokenSource())
                    {
                        var mediaToken = lookupCts.Token;
                        string encJson = await Client.Send(parameters, HttpMethod.Get, DiscordToken, null, null, null, null, mediaToken).ConfigureAwait(false);
                        var parsed = JsonNode.Parse(encJson);

                        if (parsed is JsonArray messages)
                        {
                            foreach (var node in messages)
                            {
                                var item = await MessageParser.ParseMessage(node, false, mediaToken).ConfigureAwait(false);

                                if (item is Message msg && msg.Author?.Identifier == _currentUser?.Identifier)
                                {
                                    await DeleteMessage(conversation, msg.Identifier).ConfigureAwait(false);

                                    return false;
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Failed to delete message [TEST]: {ex.Message}");
                }
            }

            if (action)
                text = $"_{text}_"; // just like how official Discord client does it

            try
            {
                // Necessary for later, you'll see why
                // WHY, PATRICK????? 
                var locationOpt = new { location = "chat_input" };
                string jsonOpt = JsonSerializer.Serialize(locationOpt);
                string OptEncoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(jsonOpt));

                // This is done just in case Discord tries to get our asses
                // I'm pretty sure this is only required because if you add someone and then chat to them immediately,
                // it will ban you on a 3rd-party client, like Skymu or Naticord
                var discordOpts = new Dictionary<string, string> { { "X-Context-Properties", OptEncoded }, };

                // Set the file name and file content properties
                string fileName = null;
                object payloadJson = null;

                if (parent_message_identifier != null)
                    payloadJson = new { content = text ?? string.Empty, message_reference = new { message_id = parent_message_identifier } };
                else
                    payloadJson = new { content = text ?? string.Empty };

                if (attachment != null)
                {
                    fileName = attachment?.Name ?? "file";
                }

                string msgResponse = await Client.Send($"/channels/{channelId}/messages", HttpMethod.Post, DiscordToken, payloadJson, attachment != null ? attachment.File : null, fileName, discordOpts, cancellationToken).ConfigureAwait(false);
                return !string.IsNullOrEmpty(msgResponse) && !msgResponse.Contains("error");
            }
            catch (Exception ex)
            {
                DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, $"Failed to send message: {ex.Message}"));
                return false;
            }
        }

        public async Task<bool> EditMessage(Conversation conversation, string messageId, string newText)
        {
            if (string.IsNullOrWhiteSpace(conversation.Identifier) || string.IsNullOrWhiteSpace(messageId) || string.IsNullOrWhiteSpace(newText))
                return false;

            if (!HelperMethods.TryToGetChannelId(conversation.Identifier, out var channelId))
                return false;

            try
            {
                var payloadJson = new { content = newText };

                // Send a request to discord with PATCH to Edit the msg
                string msgResponse = await Client.Send(
                    $"/channels/{channelId}/messages/{messageId}",
                    new HttpMethod("PATCH"),
                    DiscordToken,
                    payloadJson,
                    null,
                    null,
                    null
                ).ConfigureAwait(false);

                return !string.IsNullOrEmpty(msgResponse) && !msgResponse.Contains("error");
            }
            catch (Exception ex)
            {
                DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, $"Failed to edit message: {ex.Message}"));
                return false;
            }
        }

        public async Task<bool> DeleteMessage(Conversation conversation, string messageId)
        {
            if (string.IsNullOrWhiteSpace(conversation.Identifier) || string.IsNullOrWhiteSpace(messageId))
                return false;

            if (!HelperMethods.TryToGetChannelId(conversation.Identifier, out var channelId))
                return false;

            try
            {
                // Send a request to discord with DELETE to Del the msg
                string msgResponse = await Client.Send(
                    $"/channels/{channelId}/messages/{messageId}",
                    HttpMethod.Delete,
                    DiscordToken,
                    null,
                    null,
                    null,
                    null
                ).ConfigureAwait(false);

                // Discord returns an empty string on success (204 No Content)
                // So msgResponse == string.Empty means this shii works
                return msgResponse != null && (msgResponse == string.Empty || !msgResponse.Contains("error"));
            }
            catch (Exception ex)
            {
                DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, $"Failed to delete message: {ex.Message}"));
                return false;
            }
        }

        #endregion

        #region Typing

        public int TypingTimeout => 5000;
        public int TypingRepeat => 10000;

        internal void AddTypingUser(string channelId, string userId, User user)
        {
            if (!TypingUsersList.Any(u => u.Identifier == user.Identifier))
            {
                if (TypingUsersList.Count >= CACHE_LIMIT)
                    TypingUsersList.RemoveAt(0);
                TypingUsersList.Add(user);
            }

            if (!_typingUsersPerChannel.TryGetValue(channelId, out var users))
            {
                if (_typingUsersPerChannel.Count >= CACHE_LIMIT)
                    TrimMap(_typingUsersPerChannel, channelId);
                users = new HashSet<string>();
                _typingUsersPerChannel[channelId] = users;
            }

            if (users.Count >= CACHE_LIMIT)
            {
                foreach (var id in users)
                {
                    users.Remove(id);
                    break;
                }
            }
            users.Add(userId);
        }

        internal void RemoveTypingUser(string channelId, string userId)
        {
            var typingUser = TypingUsersList.FirstOrDefault(u => u.Identifier == userId);
            if (typingUser != null)
                TypingUsersList.Remove(typingUser);
            if (_typingUsersPerChannel.TryGetValue(channelId, out var users))
            {
                users.Remove(userId);
                if (users.Count == 0)
                    _typingUsersPerChannel.Remove(channelId);
            }
        }

        public async Task<bool> SetTyping(string identifier, bool typing)
        {
            if (!typing || string.IsNullOrWhiteSpace(identifier))
                return false;

            if (!HelperMethods.TryToGetChannelId(identifier, out var channelId))
                return false;

            try
            {
                string msgResponse = await Client.Send($"/channels/{channelId}/typing", HttpMethod.Post, DiscordToken).ConfigureAwait(false);
                return !string.IsNullOrEmpty(msgResponse) && !msgResponse.Contains("error");
            }
            catch (Exception ex)
            {
                DialogTube?.Invoke(this, new DialogBottle(DialogType.Error, $"Failed to set typing status: {ex.Message}"));
                return false;
            }
        }

        #endregion

        #region Protocol Buffers

        public async Task<bool> SetConnectionStatus(PresenceStatus status)
        {
            proto._proto = await proto.FetchProtoSettings();
            switch (status)
            {
                case PresenceStatus.Online:
                    proto._proto.Status.Status = "online";
                    break;
                case PresenceStatus.Away:
                    proto._proto.Status.Status = "idle";
                    break;
                case PresenceStatus.DoNotDisturb:
                    proto._proto.Status.Status = "dnd";
                    break;
                case PresenceStatus.Invisible:
                    proto._proto.Status.Status = "invisible";
                    break;
                case PresenceStatus.Offline:
                default:
                    proto._proto.Status.Status = "offline";
                    break;
            }
            if (await proto.UpdateProtoSettings(proto._proto))
            {
                _currentUser.ConnectionStatus = status;
                return true;
            }
            else return false;
        }

        public async Task<bool> SetMood(string custStatus)
        {
            if (proto == null || string.IsNullOrEmpty(custStatus)) return false;

            var settings = await proto.FetchProtoSettings();
            if (settings == null) return false;

            if (settings.Status == null)
                settings.Status = new StatusSettings();
            if (settings.Status.CustomStatus == null)
                settings.Status.CustomStatus = new CustomStatus();

            settings.Status.CustomStatus.Text = custStatus;

            proto._proto = settings;
            return await proto.UpdateProtoSettings(settings);
        }

        #endregion

        #region WebSocket message handling

        private bool CheckIfGuildChannel(HelperClasses.DiscordMessageReceivedEventArgs e)
        {
            int channelType = WebSocketManager.GetPrivateChannelType(e.ChannelId);
            if (channelType == DM_CHANNEL_TYPE || channelType == GROUP_CHANNEL_TYPE)
                return false;
            return true;
        }


        private void OnWebSocketMessageReceived(object sender, HelperClasses.DiscordMessageReceivedEventArgs e)
        {
            try
            {
                switch (e.EventType)
                {
                    case MessageEventType.Create:
                        {
                            TrackLastMessage(e.ChannelId, e.Identifier);

                            if (_uiContext != null)
                            {
                                _uiContext.Post(_ => { if (!_disposed) RemoveTypingUser(e.ChannelId, e.Sender.Identifier); }, null);
                            }
                            else
                            {
                                RemoveTypingUser(e.ChannelId, e.Sender.Identifier);
                            }

                            ConversationItem item = e.Item ?? new Message(e.Identifier, e.Sender, e.Timestamp, e.Text, e.Attachments, e.ParentMessage, role_color: e.RoleColor);
                            MessageTube?.Invoke(this, new MessageRecievedBottle(e.ChannelId, item, CheckIfGuildChannel(e)));
                            if (item is Message)
                                RememberLivePreview(e, false);
                            break;
                        }
                    case MessageEventType.Update:
                        {
                            ConversationItem item = e.Item ?? new Message(e.Identifier, e.Sender, e.Timestamp, e.Text, e.Attachments, e.ParentMessage, role_color: e.RoleColor);
                            MessageTube?.Invoke(this, new MessageEditedBottle(e.ChannelId, e.Identifier, item));
                            if (item is Message)
                                RememberLivePreview(e, true);
                            break;
                        }
                    case MessageEventType.Delete:
                        {
                            MessageTube?.Invoke(this, new MessageDeletedBottle(e.ChannelId, e.Identifier));
                            RefreshPreviewIfRemoved(e.ChannelId, e.Identifier);
                            break;
                        }
                    case MessageEventType.BulkDelete:
                        {
                            foreach (var id in e.BulkIdentifiers ?? Enumerable.Empty<string>())
                            {
                                MessageTube?.Invoke(this, new MessageDeletedBottle(e.ChannelId, id));
                                RefreshPreviewIfRemoved(e.ChannelId, id);
                            }
                            break;
                        }
                    case MessageEventType.ReactionAdd:
                    case MessageEventType.ReactionRemove:
                        {
                            if (e.Reaction == null || string.IsNullOrEmpty(e.Identifier))
                                break;
                            e.Reaction.Me = e.ReactionUserId != null && e.ReactionUserId == _currentUser?.Identifier;
                            MessageTube?.Invoke(this, new MessageReactionUpdatedBottle(e.ChannelId, e.Identifier, e.Reaction, e.EventType == MessageEventType.ReactionAdd));
                            break;
                        }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Message event handling error: {ex.Message}");
            }
        }

        #endregion

        #region Calling functionality

        private bool TrySetCallSocket(CallSocket socket, CancellationToken token)
        {
            lock (_callSocketGate)
            {
                if (_disposed || token.IsCancellationRequested || _callSocket != null)
                    return false;
                _callSocket = socket;
                return true;
            }
        }

        private CallSocket ClearCallSocket(CallSocket expected = null)
        {
            lock (_callSocketGate)
            {
                var socket = _callSocket;
                if (expected != null && socket != expected)
                    return null;
                _callSocket = null;
                return socket;
            }
        }

        public async Task<ActiveCall> StartCall(Conversation conversation, bool is_video_call, bool start_muted)
        {
            return await InitiateCall(false, conversation, is_video_call, start_muted);
        }

        public async Task<ActiveCall> AnswerCall(Conversation conversation)
        {
            return await InitiateCall(true, conversation);
        }

        public async Task<ActiveCall> InitiateCall(bool is_answering_call, Conversation conversation, bool is_video_call = false, bool start_muted = true)
        {
            lock (_callSocketGate)
            {
                if (_callSocket == null)
                    _desiredCallMuted = start_muted;
            }

            var callCts = new CancellationTokenSource();
            var call_established = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var call_picked_up = new TaskCompletionSource<WebSocket.VoiceServerUpdateEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
            EventHandler<WebSocket.VoiceServerUpdateEventArgs> vsHandler = null;
            Task vsTask = null;
            CallSocket ownedSocket = null;
            object vsTaskGate = new object();
            int handled = 0;
            bool keepSocket = false;

            async Task HandleVoiceServerUpdate(WebSocket.VoiceServerUpdateEventArgs e)
            {
                if (callCts.IsCancellationRequested || _disposed)
                    return;
                WebSocketManager.UnsubscribeVoiceServerUpdated(vsHandler);
                if (!is_answering_call)
                    _ = Client.Send($"channels/{conversation.Identifier}/call/ring", HttpMethod.Post, DiscordToken, new { recipients = (string[])null });
                call_established.TrySetResult(true);

                bool initialMuted;
                lock (_callSocketGate)
                    initialMuted = _desiredCallMuted;
                var socket = new CallSocket(e.VoiceEndpoint, e.VoiceToken, e.SessionId, e.UserId, conversation.Identifier, initialMuted, callCts.Token);
                lock (vsTaskGate)
                    ownedSocket = socket;
                socket.OnCallEstablished += () => call_picked_up.TrySetResult(e);
                socket.OnHangUp += () => CallStateChangedTube?.Invoke(this, new CallBottle(conversation, CallState.Ended));
                socket.OnCallFailed += reason => CallStateChangedTube?.Invoke(this, new CallBottle(conversation, CallState.Failed, reason));
                if (!TrySetCallSocket(socket, callCts.Token))
                {
                    socket.WSDispose();
                    return;
                }

                try
                {
                    await socket.ConnectAsync();
                }
                catch (OperationCanceledException) { }
                catch (Exception ex) { Debug.WriteLine("[CALL-INIT] Failed to connect call socket: " + ex.Message); }

                if (callCts.IsCancellationRequested || _disposed)
                    ClearCallSocket(socket)?.WSDispose();
            }

            vsHandler = (sender, e) =>
            {
                if (Interlocked.Exchange(ref handled, 1) != 0)
                    return;
                lock (vsTaskGate)
                    vsTask = Task.Run(() => HandleVoiceServerUpdate(e));
            };

            string server_id = (string)null;
            if (conversation is ServerChannel sc) server_id = sc.ParentServerID;

            string voicePayloadJson = JsonSerializer.Serialize(new
            {
                op = 4,
                d = new
                {
                    guild_id = server_id,
                    channel_id = conversation.Identifier,
                    self_mute = start_muted,
                    self_deaf = false,
                    self_video = is_video_call,
                    flags = 2
                }
            });

            try
            {
                WebSocketManager.SubscribeVoiceServerUpdated(vsHandler);
                await WebSocketManager.SendPayload(voicePayloadJson);
                Debug.WriteLine("[CALL-INIT] Voice payload sent.");
                if (await Task.WhenAny(call_established.Task, Task.Delay(5000)) != call_established.Task)
                {
                    Debug.WriteLine("[CALL-INIT] Discord failed to respond with CALL_UPDATE in the 5 second time limit. Cancelling call.");
                    return null;
                }

                Debug.WriteLine("[CALL-INIT] Discord responded with CALL_UPDATE and the call has been established.");
                if (!string.IsNullOrEmpty(server_id))
                {
                    keepSocket = true;
                    return new ActiveCall("discord-server-vc", conversation, is_video_call, new User[0]);
                }

                if (await Task.WhenAny(call_picked_up.Task, Task.Delay(10000)) != call_picked_up.Task)
                {
                    Debug.WriteLine("[CALL-INIT] The remote user did not pick up in time. Cancelling call.");
                    return null;
                }

                var voiceEvent = await call_picked_up.Task;
                keepSocket = true;
                Debug.WriteLine("[CALL-INIT] Call initialization complete. Returning the active call.");
                return new ActiveCall(voiceEvent.SessionId, conversation, is_video_call, new User[0]);
            }
            finally
            {
                WebSocketManager.UnsubscribeVoiceServerUpdated(vsHandler);
                Task pendingVsTask;
                CallSocket pendingOwnedSocket;
                lock (vsTaskGate)
                {
                    pendingVsTask = vsTask;
                    pendingOwnedSocket = ownedSocket;
                }

                if (!keepSocket)
                {
                    callCts.Cancel();
                    if (pendingOwnedSocket != null)
                        ClearCallSocket(pendingOwnedSocket)?.WSDispose();
                }

                var ctsToDispose = callCts;
                if (pendingVsTask == null)
                    ctsToDispose.Dispose();
                else
                    _ = pendingVsTask.ContinueWith(_ => ctsToDispose.Dispose(), TaskScheduler.Default);
            }
        }
        public async Task<bool> DeclineCall(Conversation conversation)
        {
            await EndCall(null);
            return true;
        }
        public async Task<bool> SetMuted(ActiveCall call, bool muted)
        {
            CallSocket socket;
            lock (_callSocketGate)
            {
                _desiredCallMuted = muted;
                socket = _callSocket;
            }
            socket?.SetMute(muted);
            string server_id = (string)null;
            if (call.Conversation is ServerChannel sc) server_id = sc.ParentServerID;
            await WebSocketManager.SendPayload(JsonSerializer.Serialize(new
            {
                op = 4,
                d = new
                {
                    guild_id = server_id,
                    channel_id = call.Conversation.Identifier,
                    self_mute = muted,
                    self_deaf = false
                }
            }));
            return true;
        }

        public async Task<bool> EndCall(ActiveCall call)
        {
            try
            {
                await WebSocketManager.SendPayload(JsonSerializer.Serialize(new
                {
                    op = 4,
                    d = new
                    {
                        guild_id = (string)null,
                        channel_id = (string)null,
                        self_mute = false,
                        self_deaf = false
                    }
                }));
                ClearCallSocket()?.WSDispose();
            }
            catch (Exception ex) { Debug.WriteLine("[CALL-END] Exception while ending call: " + ex.Message); }
            return true;
        }
        public Task<bool> SetVideoEnabled(ActiveCall call, bool enabled) => Task.FromResult(false);

        #endregion

        public async Task<bool> AddReaction(Conversation conversation, string message_id, MessageReaction reaction)
        {
            return await SetReaction(conversation, message_id, reaction, true).ConfigureAwait(false);
        }

        public async Task<bool> RemoveReaction(Conversation conversation, string message_id, MessageReaction reaction)
        {
            return await SetReaction(conversation, message_id, reaction, false).ConfigureAwait(false);
        }

        private async Task<bool> SetReaction(Conversation conversation, string message_id, MessageReaction reaction, bool add)
        {
            if (conversation == null || string.IsNullOrEmpty(message_id) || reaction == null)
                return false;
            string emoji = BuildReactionEmoji(reaction);
            if (string.IsNullOrEmpty(emoji))
                return false;
            string endpoint = $"channels/{conversation.Identifier}/messages/{message_id}/reactions/{Uri.EscapeDataString(emoji)}/@me";
            string resp = await Client.Send(endpoint, add ? HttpMethod.Put : HttpMethod.Delete, DiscordToken, add ? (object)new { } : null).ConfigureAwait(false);
            return resp != null && !resp.StartsWith("[API/");
        }

        private static string BuildReactionEmoji(MessageReaction reaction)
        {
            if (reaction.IsCustom && !string.IsNullOrEmpty(reaction.EmojiId))
                return (reaction.EmojiName ?? reaction.Emoji ?? "emoji") + ":" + reaction.EmojiId;
            return reaction.Emoji ?? reaction.EmojiName;
        }

        public async Task<bool> VotePoll(Conversation conversation, string message_id, IEnumerable<int> answer_ids)
        {
            if (conversation == null || string.IsNullOrEmpty(message_id) || answer_ids == null)
                return false;
            bool ok = true;
            foreach (int id in answer_ids)
            {
                string resp = await Client.Send($"channels/{conversation.Identifier}/polls/{message_id}/answers/{id}", HttpMethod.Put, DiscordToken, new { }).ConfigureAwait(false);
                ok = ok && resp != null && !resp.StartsWith("[API/");
            }
            return ok;
        }

        public async Task<bool> RemovePollVote(Conversation conversation, string message_id, IEnumerable<int> answer_ids)
        {
            if (conversation == null || string.IsNullOrEmpty(message_id) || answer_ids == null)
                return false;
            bool ok = true;
            foreach (int id in answer_ids)
            {
                string resp = await Client.Send($"channels/{conversation.Identifier}/polls/{message_id}/answers/{id}", HttpMethod.Delete, DiscordToken, null).ConfigureAwait(false);
                ok = ok && resp != null && !resp.StartsWith("[API/");
            }
            return ok;
        }

        #region Avatars

        public async Task PopulateAvatarImage(Metadata owner)
        {
            if (owner == null || string.IsNullOrEmpty(owner.AvatarHash))
                return;

            byte[] image = null;
            switch (owner)
            {
                case User user:
                    image = await HelperMethods.FetchAvatarAsync(
                        user.Identifier,
                        user.AvatarHash,
                        HelperMethods.DiscordChannelType.DirectMessage
                    );
                    break;
                case Group group:
                    image = await HelperMethods.FetchAvatarAsync(
                        group.Identifier,
                        group.AvatarHash,
                        HelperMethods.DiscordChannelType.Group
                    );
                    break;
                case Server server:
                    image = await HelperMethods.FetchAvatarAsync(
                        server.Identifier,
                        server.AvatarHash,
                        HelperMethods.DiscordChannelType.Server
                    );
                    break;
                default:
                    return;
            }

            if (image != null && image.Length > 0)
                owner.Avatar = image;
        }

        #endregion

        #region Getters

        public string GetActiveChannelID() { return _activeChannelId; }

        private DateTime GetTimestampFromSnowflake(string snowflake)
        {
            if (string.IsNullOrEmpty(snowflake) || !long.TryParse(snowflake, out long snowflakeId))
                return DateTime.MinValue;

            // Discord's epoch for snowflakes
            const long discordEpoch = 1420070400000L;
            // We generate the timestamp based on the epoch from earlier
            long epochTimestamp = (snowflakeId >> 22) + discordEpoch;
            // Return the generated result
            return DateTimeOffset.FromUnixTimeMilliseconds(epochTimestamp).LocalDateTime;
        }

        #endregion

        public async Task<List<ForumPost>> FetchForumPosts(ServerChannel forumChannel)
        {
            var results = new List<ForumPost>();
            if (forumChannel == null || string.IsNullOrWhiteSpace(forumChannel.Identifier))
                return results;

            try
            {
                string guildId = forumChannel.ParentServerID;
                var seen = new HashSet<string>(StringComparer.Ordinal);

                if (!string.IsNullOrWhiteSpace(guildId))
                {
                    var guilds = WebSocketManager.GetGuilds();
                    foreach (var guildNode in guilds.OfType<JsonObject>())
                    {
                        if (!string.Equals(guildNode["id"]?.GetValue<string>(), guildId, StringComparison.Ordinal))
                            continue;
                        if (guildNode["threads"] is JsonArray guildThreads)
                        {
                            foreach (var thread in guildThreads.OfType<JsonObject>())
                                AddForumPostIfMatch(results, seen, thread, forumChannel);
                        }
                        break;
                    }

                    string active = await Client.Send($"/guilds/{guildId}/threads/active", HttpMethod.Get, DiscordToken);
                    var activeParsed = JsonNode.Parse(active);
                    if (activeParsed is JsonObject activeObj && activeObj["threads"] is JsonArray activeThreads)
                    {
                        foreach (var thread in activeThreads.OfType<JsonObject>())
                            AddForumPostIfMatch(results, seen, thread, forumChannel);
                    }
                }

                string archived = await Client.Send($"/channels/{forumChannel.Identifier}/threads/archived/public?limit=50", HttpMethod.Get, DiscordToken);
                var archivedParsed = JsonNode.Parse(archived);
                if (archivedParsed is JsonObject archivedObj && archivedObj["threads"] is JsonArray archivedThreads)
                {
                    foreach (var thread in archivedThreads.OfType<JsonObject>())
                        AddForumPostIfMatch(results, seen, thread, forumChannel);
                }
            }
            catch
            {
            }

            return results
                .OrderByDescending(p => p.LastMessageTime == DateTime.MinValue ? p.CreatedAt : p.LastMessageTime)
                .ThenByDescending(p => p.CreatedAt)
                .ToList();
        }

        private void AddForumPostIfMatch(List<ForumPost> results, HashSet<string> seen, JsonObject thread, ServerChannel forumChannel)
        {
            string parentId = thread["parent_id"]?.GetValue<string>();
            if (!string.Equals(parentId, forumChannel.Identifier, StringComparison.Ordinal))
                return;
            string id = thread["id"]?.GetValue<string>();
            string name = thread["name"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name) || !seen.Add(id))
                return;

            DateTime createdAt = DateTime.MinValue;
            string createTimestamp = thread["thread_metadata"]?["create_timestamp"]?.GetValue<string>();
            if (!string.IsNullOrWhiteSpace(createTimestamp))
                DateTime.TryParse(createTimestamp, null, System.Globalization.DateTimeStyles.RoundtripKind, out createdAt);
            if (createdAt == DateTime.MinValue)
                createdAt = GetTimestampFromSnowflake(id);

            DateTime lastMessageTime = DateTime.MinValue;
            string lastMessageId = thread["last_message_id"]?.GetValue<string>();
            if (!string.IsNullOrWhiteSpace(lastMessageId))
                lastMessageTime = GetTimestampFromSnowflake(lastMessageId);

            int messageCount = 0;
            int.TryParse(thread["message_count"]?.ToString(), out messageCount);

            results.Add(new ForumPost(
                name,
                id,
                forumChannel.ParentServerID,
                forumChannel.Identifier,
                0,
                forumChannel.CategoryID,
                0,
                null,
                createdAt,
                lastMessageTime == DateTime.MinValue ? (DateTime?)null : lastMessageTime,
                messageCount
            ));
        }

        #region Disposal

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;

            WebSocketManager.UnsubscribeMessageReceived(OnWebSocketMessageReceived);
            WebSocketManager.UnsubscribeIncomingCall(_incomingCallHandler);
            _incomingCallHandler = null;
            WebSocketManager.Disconnect();

            ClearCallSocket()?.WSDispose();
            authSocket?.Dispose();

            _fetchCts?.Cancel();
            _fetchCts?.Dispose();
            _fetchCts = null;

            UserStore.Clear();
            GuildRoleStore.Clear();
            _recentChannelMap.Clear();
            if (_uiContext != null)
                _uiContext.Post(_ => { _typingUsersPerChannel.Clear(); TypingUsersList.Clear(); }, null);
            else
            {
                _typingUsersPerChannel.Clear();
                TypingUsersList.Clear();
            }
            UserIdToChannelId.Clear();
            lock (_previewGate)
            {
                _dmPreviews.Clear();
                _dmPreviewMessageIds.Clear();
            }

            _recentChannelMap = new Dictionary<string, string>();
            UserIdToChannelId = new Dictionary<string, string>();
        }

        #endregion
    }
}
