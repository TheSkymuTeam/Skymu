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

using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using QRCoder;
using Skymu.Managers.Credentials;
using Skymu.Crossplatform;
using Skymu.Managers.Database;
using Skymu.Forms;
using Skymu.Forms.Pages;
using Skymu.UI;
using Skymu.Managers.Plugins;
using Skymu.Managers.Settings;
using Skymu.Managers.Sounds;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Tmds.DBus.Protocol;
using Yggdrasil;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Skymu.ViewModels
{
    public partial class LoginViewModel : ObservableObject
    {
        private PluginListing _selectedListing;
        private readonly Func<SkymuSession, IMainWindowHolder> _createMainWindow;

        public event Action<bool> AnimationToggleRequested;
        public event Action<string> HeaderTextRequested;
        public event Action<PluginListing> PluginSelectionUpdated;
        public event Action<IMainWindowHolder> MainWindowReady;

        private ObservableCollection<PluginListing> _pluginItems;
        public ObservableCollection<PluginListing> PluginItems
        {
            get => _pluginItems;
            set => SetProperty(ref _pluginItems, value);
        }

        public PluginListing SelectedListing
        {
            get { return _selectedListing; }
            set
            {
                if (SetProperty(ref _selectedListing, value))
                    HandleProtocolSelected(value);
            }
        }

        public SavedCredential PendingAutoLogin { get; private set; }
        public PluginListing PendingAutoLoginListing { get; private set; }
        public SavedCredential[] SavedCredentials { get; private set; }

        public static bool ForceLoginPromptThisTime { get; set; } = false;

        bool allowAutoLogin = true;

        internal static SavedCredential ForcedLogin { get; set; }
        private bool _forcedLoginPending;

        public LoginViewModel(Func<SkymuSession, IMainWindowHolder> createMainWindow)
        {
            _createMainWindow = createMainWindow;
            _pluginItems = new ObservableCollection<PluginListing>();
            Universal.RequestLoginSpinnerOff = () =>
            {
                AnimationToggleRequested?.Invoke(false);
                HeaderTextRequested?.Invoke(Universal.Lang["sF_LOGIN_WELCOME"]);
            };
            //if (!Settings.SWSOptOutShown) ShowSwsConnectDialog(); this is a stupid fucking thing to prompt bruh
        }
        private static void ShowSwsConnectDialog()
        {
            Trace.WriteLine("[LOGIN] Showing Skymu Web Services opt-out dialog...");
            Dialog dlg = null;
            dlg = new Dialog(
                type: SkinnedWindow.IconType.Question,
                content:
                    Universal.NAME + " can connect to its web services to show the user count at the bottom of the sidebar, to make the updater function, and to optionally display community content in the main window. "
                    + "Choosing No leads to loss of some client functionality.",
                header: "Connect to Skymu Web Services?",
                title: $"{Universal.NAME} web service manager",
                brAction: () => // no
                {
                    SettingsManager.SWSOptOutShown = true;
                    SettingsManager.Anonymize = true;
                    SettingsManager.DisableSWS = true;
                    SettingsManager.Save();
                    dlg.Close();
                },
                brText: Universal.Lang["sSKYACCESS_DLG_BTN_NO"],
                blEnabled: true,
                blAction: () => // yes
                {
                    SettingsManager.SWSOptOutShown = true;
                    SettingsManager.DisableSWS = false;
                    SettingsManager.Anonymize = true; // safe default until they answer the next dialog
                    SettingsManager.Save();
                    dlg.Close();
                    ShowPublishDataDialog();
                },
                blText: Universal.Lang["sSKYACCESS_DLG_BTN_YES"]
            );
            dlg.Show();
        }

        private static void ShowPublishDataDialog()
        {
            Trace.WriteLine("[LOGIN] Showing public user directory opt-in dialog...");
            Dialog dlg = null;
            dlg = new Dialog(
                type: SkinnedWindow.IconType.Question,
                content:
                    "Optionally, " + Universal.NAME + " can send your display name and username to appear in a searchable list of online users. "
                    + "Choosing No keeps your info anonymous.",
                header: "Publish your info?",
                title: $"{Universal.NAME} web service manager",
                brAction: () => // no
                {
                    SettingsManager.UserDataPublishOptInShown = true;
                    SettingsManager.Anonymize = true;
                    SettingsManager.Save();
                    dlg.Close();
                },
                brText: Universal.Lang["sSKYACCESS_DLG_BTN_NO"],
                blEnabled: true,
                blAction: () => // yes
                {
                    SettingsManager.UserDataPublishOptInShown = true;
                    SettingsManager.Anonymize = false;
                    SettingsManager.Save();
                    dlg.Close();
                },
                blText: Universal.Lang["sSKYACCESS_DLG_BTN_YES"]
            );
            dlg.Show();
        }
        public void LoadPlugins()
        {
            Trace.WriteLine("[LOGIN] Loading plugins...");
            PluginManager.DisposeAll();

            string runpath = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(Environment.GetCommandLineArgs()[0])), "Plugins");
#if DEBUG
            Universal.PluginList = PluginManager.Load(string.IsNullOrWhiteSpace(SettingsManager.CustomPluginPath)
                ? runpath
                : SettingsManager.CustomPluginPath
            );
#else
            Universal.PluginList = PluginManager.Load(runpath);
#endif
            int pluginIndex = 0;
            SavedCredential[] savedCredentials = CredentialManager.GetAll();
            SavedCredentials = savedCredentials;

#if DEBUG
            allowAutoLogin = !DebugConfig.DisableAutoLogin && !DebugConfig.TestMode;
#endif

            SavedCredential autoTarget = ForcedLogin;
            ForcedLogin = null;
            _forcedLoginPending = autoTarget != null;
            if (autoTarget == null && SettingsManager.AutoLogin && allowAutoLogin && !ForceLoginPromptThisTime)
            {
                autoTarget = savedCredentials.FirstOrDefault(c =>
                    c.AutoLogin && Universal.PluginList.Any(p => p.InternalName == c.Plugin));
            }

            if (ForceLoginPromptThisTime)
            {
                ForceLoginPromptThisTime = false; // we already blocked the auto login, so reset the flag for next time
            }

            foreach (var plugin in Universal.PluginList)
            {
#if DEBUG
                if (DebugConfig.TestMode && plugin.InternalName.ToLowerInvariant() == "stub")
                {
                    PendingAutoLogin = new SavedCredential(new User("Saul Goodman", "sgoodman", "sgoodman"), "sgoodman", AuthenticationMethod.Token, plugin.InternalName.ToLowerInvariant());
                    Universal.Plugin = plugin;
                    Universal.CallPlugin = Universal.Plugin as ICall;
                }
#endif

                SavedCredential match = autoTarget != null && autoTarget.Plugin == plugin.InternalName ? autoTarget : null;

                if (plugin.AuthenticationTypes.Length <= 1)
                {
                    var listing = new PluginListing(
                        plugin.Name,
                        pluginIndex,
                        plugin.InternalName,
                        plugin.AuthenticationTypes[0].AuthType,
                        plugin.AuthenticationTypes[0].CustomTextUsername,
                        plugin.AuthenticationTypes[0].CustomTextPassword
                    );

                    if (match != null && PendingAutoLogin == null)
                    {
                        PendingAutoLogin = match;
                        PendingAutoLoginListing = listing;
                        Universal.Plugin = plugin;
                        Universal.CallPlugin = Universal.Plugin as ICall;
                    }
                    PluginItems.Add(listing);
#if DEBUG
                    if (DebugConfig.TestMode && plugin.InternalName.ToLowerInvariant() == "stub")
                        PendingAutoLoginListing = listing;
#endif
                }
                else
                {
                    foreach (AuthTypeInfo ati in plugin.AuthenticationTypes)
                    {
                        string name = plugin.Name;
                        if (ati.CustomTextAuthType != null)
                        {
                            name += " - " + ati.CustomTextAuthType;
                        }
                        else
                        {
                            switch (ati.AuthType)
                            {
                                case AuthenticationMethod.Password:
                                    name += " - password";
                                    break;
                                case AuthenticationMethod.QRCode:
                                    name += " - QR code";
                                    break;
                                case AuthenticationMethod.Passwordless:
                                    name += " - passwordless";
                                    break;
                                case AuthenticationMethod.External:
                                    name += " - external login";
                                    break;
                                case AuthenticationMethod.Token:
                                    name += " - token login";
                                    break;
                                default:
                                    continue;
                            }
                        }
                        var listing = new PluginListing(name, pluginIndex, plugin.InternalName, ati.AuthType, ati.CustomTextUsername, ati.CustomTextPassword);
                        if (match != null && PendingAutoLogin == null) // TODO check against authentication type too?
                        {
                            PendingAutoLogin = match;
                            PendingAutoLoginListing = listing;
                            Universal.Plugin = plugin;
                            Universal.CallPlugin = Universal.Plugin as ICall;
                        }
                        PluginItems.Add(listing);
                    }
                }
                pluginIndex++;
            }
            Trace.WriteLine($"[LOGIN] Loaded {PluginItems.Count} plugin listings.");
        }
        public void HandleProtocolSelected(PluginListing listing)
        {
            if (listing == null || PendingAutoLogin != null) return;
            _selectedListing = listing;
            Universal.Plugin = Universal.PluginList[listing.PluginIndex];
            Universal.CallPlugin = Universal.Plugin as ICall;
            PluginSelectionUpdated?.Invoke(listing);
        }

        public void ClearPendingAutoLogin()
        {
            if (_forcedLoginPending)
                return;

            PendingAutoLogin = null;
            PendingAutoLoginListing = null;
        }

        public void RunPostLogin(IMainWindowHolder mainWindow)
        {
            Trace.WriteLine($"[LOGIN] Sign in complete. Running post-login tasks...");
            Tray.SetStatus(Universal.CurrentUser.ConnectionStatus);
            Universal.SignedIn = true;
            mainWindow.Show();
            SoundManager.Play("LOGIN");
            new Updater();

            // TODO this really should be moved to the Discord plugin itself as soon as Yggdrasil gains the ability to persist preferences.
            // For now we keep it here to avoid having the plugin write its own configuration file which can only end badly.

            // warn the user once if they're using the Discord plugin because Discord can flag Skymu users without notice. Anything is possible.
            if (!SettingsManager.DiscordWarningShown && Universal.Plugin.InternalName == "discord")
            {
                Universal.ShowMessage($"{Universal.NAME} is not an official Discord client. While great care is taken to ensure that it does not flag your " +
                        "account, and it is very unlikely that anything bad will ever happen, " +
                        "it may do so in very rare cases. Using any other unofficial or modified Discord client carries the same risk. We are not " +
                        "responsible for any actions taken by Discord.", "You have been warned!");
                SettingsManager.DiscordWarningShown = true;
            }

            // warn the user once if they're running an old version of Windows (TODO WARNINGS FOR MAC/LINUX)
            if (!SettingsManager.OldPlatformWarningShown && OperatingSystem.IsWindows())
            {
                string message = null;

                if (Universal.Platform.NTVersion == 5.1)
                {
                    message = SettingsManager.BrandingName + " does not officially support Windows XP. However, if you're on Projek01 or " +
                        "another Windows 10 mod which misreports the NT version as Windows XP, you should be fine.";
                }
                else if (Universal.Platform.NTVersion < 6.1)
                {
                    message = SettingsManager.BrandingName + " does not officially support Windows Vista or below. You may encounter bugs.";
                }

                // Windows is well known for its backwards compatibility, this should never be an issue.
                // else if (Universal.Platform.NTVersion > 10) message = brand + " has not yet been tested on your version of Windows. You may encounter bugs.";

                if (message != null)
                    Universal.ShowMessage(message, "Compatibility warning");
            }

            if (!SettingsManager.OldNetWarningShown && OperatingSystem.IsWindows()) // other platforms bundle the .NET runtime
            {
                string newNetLink = string.Empty;
                int netVersion = Universal.Platform.NetVersion;
                if (netVersion < 5) return; // NET Framework: we ignore this case. TODO(LEGACY) remove?
                else if (Universal.Platform.NTVersion < 10 && netVersion < 6) // Windows 7 / Windows 8 / Windows 8.1 
                {
                    // 6 is the last version to reliably support Windows 8.1 and below, so it's the best recommendation
                    newNetLink = Universal.NET_SIX_DOWNLOAD_LINK;
                }
                else if (Universal.Platform.NTVersion >= 10 && netVersion < 11) // Windows 10 and greater
                {
                    newNetLink = Universal.NET_DOWNLOAD_LINK;
                }
                if (!String.IsNullOrEmpty(newNetLink))
                {
                    Dialog dlg = null;
                    dlg = new Dialog(
                        SkinnedWindow.IconType.Question,
                        SettingsManager.BrandingName + $" has detected that you have an older version of .NET installed ({netVersion}) than the latest supported for your platform. " +
                        $"It is recommended that you download the latest .NET Desktop Runtime for performance improvements, optimizations, " +
                        $"and critical security fixes.",
                        "Update your .NET runtime?",
                        null,
                        new Action(() =>
                        {
                            SettingsManager.OldNetWarningShown = true;
                            SettingsManager.Save();
                            dlg.Close();
                        }),
                        Universal.Lang["sSKYACCESS_DLG_BTN_NO"],
                        true,
                        new Action(() =>
                        {
                            SettingsManager.OldNetWarningShown = true;
                            SettingsManager.Save();
                            Process.Start(new ProcessStartInfo
                            {
                                FileName = newNetLink,
                                UseShellExecute = true
                            });
                            dlg.Close();
                        }),
                        Universal.Lang["sSKYACCESS_DLG_BTN_YES"]
                    );
                    dlg.Show();
                }
            }
        }

        public PluginListing GetPreferredDefaultListing()
        {
            if (PluginItems == null || PluginItems.Count == 0)
                return null;

            // to not confuse certain idiots who don't know how to use a dropdown
            // there are more of these than you would expect
            var discordListings = PluginItems
                .Where(p => string.Equals(p.InternalName, "discord", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (discordListings.Count > 0)
            {
                var discordQr = discordListings.FirstOrDefault(p => p.AuthenticationType == AuthenticationMethod.QRCode);
                if (discordQr != null)
                    return discordQr;

                var discordPassword = discordListings.FirstOrDefault(p => p.AuthenticationType == AuthenticationMethod.Password);
                if (discordPassword != null)
                    return discordPassword;

                return discordListings[0];
            }

            return PluginItems[0];
        }


        private static async Task WithTimeout(Task task, TimeSpan timeout, string message)
        {
            var winner = await Task.WhenAny(task, Task.Delay(timeout));
            if (winner != task)
                throw new TimeoutException(message);
            await task;
        }

        private static async Task<T> WithTimeout<T>(Task<T> task, TimeSpan timeout, string message)
        {
            var winner = await Task.WhenAny(task, Task.Delay(timeout));
            if (winner != task)
                throw new TimeoutException(message);
            return await task;
        }

        private void ResetLoginUi(string header = null)
        {
            Dispatcher.UIThread.Post(() =>
            {
                Tray.SetStatus(PresenceStatus.Offline);
                AnimationToggleRequested?.Invoke(false);
                if (header != null)
                    HeaderTextRequested?.Invoke(header);
            });
        }


        public async Task TryAutoLogin()
        {
            Trace.WriteLine("[LOGIN] Starting auto-login process...");
            if (PendingAutoLogin == null)
            {
                AnimationToggleRequested?.Invoke(false);
                return;
            }

            if (Universal.Plugin == null)
            {
                ResetLoginUi(Universal.Lang["sF_LOGIN_WELCOME"]);
                return;
            }

            _forcedLoginPending = false;
            Tray.SetConnecting();

            try
            {
                LoginResult lr = await WithTimeout(
                    Task.Run(async () =>
                        await Universal.Plugin.Authenticate(PendingAutoLogin).ConfigureAwait(false)),
                    TimeSpan.FromSeconds(45),
                    "Sign-in timed out. The service may be down or your saved credentials may be stale."
                );

                if (lr == LoginResult.Success)
                {
                    await InitiateMain();
                }
                else
                {
                    PendingAutoLogin = null;
                    _selectedListing = PendingAutoLoginListing;
                    PluginSelectionUpdated?.Invoke(PendingAutoLoginListing);
                    ResetLoginUi(lr == LoginResult.Failure
                        ? Universal.Lang["sF_USERENTRY_ERROR_1101"]
                        : Universal.Lang["sF_LOGIN_WELCOME"]);
                }
            }
            catch (Exception ex)
            {
                PendingAutoLogin = null;
                ResetLoginUi(Universal.Lang["sF_LOGIN_WELCOME"]);
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    if (ex is TimeoutException)
                        Universal.ShowMessage(ex.Message, "Sign-in timed out");
                    else
                        Universal.ExceptionHandler(ex);
                });
            }
        }

        public async Task Login(string username, string password)
        {
            if (_selectedListing == null) return;
            if (Universal.Plugin == null) return;
            AnimationToggleRequested?.Invoke(true);
            Tray.SetConnecting();

            try
            {
                var result = await WithTimeout(
                    Task.Run(async () =>
                        await Universal.Plugin.Authenticate(
                            _selectedListing.AuthenticationType,
                            username,
                            password
                        ).ConfigureAwait(false)),
                    TimeSpan.FromSeconds(45),
                    "Sign-in timed out. Check your network or try again."
                );

                if (result == LoginResult.Success)
                {
                    await InitiateMain();
                    return;
                }

                if (result == LoginResult.TwoFARequired)
                {
                    await Handle2FA();
                    return;
                }

                ResetLoginUi(Universal.Lang["sF_USERENTRY_ERROR_1101"]);
            }
            catch (Exception ex)
            {
                ResetLoginUi(Universal.Lang["sF_LOGIN_WELCOME"]);
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    if (ex is TimeoutException)
                        Universal.ShowMessage(ex.Message, "Sign-in timed out");
                    else
                        Universal.ExceptionHandler(ex);
                });
            }
        }

        private async Task Handle2FA()
        {
            string totp = null;

            if (_selectedListing.AuthenticationType == AuthenticationMethod.QRCode)
            {
                string qr = await Universal.Plugin.GetQRCode();
                if (!string.IsNullOrEmpty(qr))
                {
                    // Captcha.hCaptcha.ShowPrompt("blablabla", "blablabla");
                    Image qrImage = new Image();
                    qrImage.Source = ImageHelper.GenerateFromArray(
                            new PngByteQRCode(
                                new QRCodeGenerator().CreateQrCode(qr, QRCodeGenerator.ECCLevel.Q)
                            ).GetGraphic(20)
                        );
                    qrImage.Width = 250;
                    qrImage.Height = 250;
                    Dialog qrDialog = new Dialog(
                        SkinnedWindow.IconType.ContactRequest,
                        null,
                        "Scan code to authenticate",
                        SettingsManager.BrandingName + " - Login",
                        null,
                        "Cancel",
                        false, null, null, false,
                        qrImage
                    );
                    EventHandler onClosed = (s, e) => AnimationToggleRequested?.Invoke(false);
                    qrDialog.window.Closed += onClosed;
                    qrDialog.Show();
                    LoginResult qrResult = await Universal.Plugin.AuthenticateTwoFA(null);
                    qrDialog.window.Closed -= onClosed;
                    qrDialog.Close();
                    if (qrResult == LoginResult.Success)
                    {
                        await InitiateMain();
                        return;
                    }
                }
                AnimationToggleRequested?.Invoke(false);
                HeaderTextRequested?.Invoke(Universal.Lang["sF_USERENTRY_ERROR_1101"]);
                return;
            }

            var dlg = new Dialog(
                SkinnedWindow.IconType.ContactRequest,
                Universal.Plugin.Name + " has requested that you provide a 2FA code to log in. Please enter it below.",
                "Two-factor authentication required",
                SettingsManager.BrandingName + " - Login",
                null,
                Universal.Lang["sZAPBUTTON_SIGNIN"],
                false, null, null, true
            );
            if (await dlg.ShowAsync() == true)
                totp = dlg.TextBoxContent;

            LoginResult optResult = await Universal.Plugin.AuthenticateTwoFA(totp);
            if (optResult == LoginResult.Success)
            {
                await InitiateMain();
                return;
            }

            AnimationToggleRequested?.Invoke(false);
            HeaderTextRequested?.Invoke(Universal.Lang["sF_USERENTRY_ERROR_1101"]);
        }

        private async Task<SkymuSession> BootstrapAsync()
        {
            User user = await Universal.Plugin.GetUserInfo();
            if (user == null || string.IsNullOrEmpty(user.Identifier))
                throw new InvalidOperationException(
                    "Plugin did not return a valid user object to initialize the database."
                );

            Universal.CurrentUser = user;

            var database = new DatabaseManager(user);
            database.Accounts.Write(user);

            List<Conversation> conversations =
                await Universal.Plugin.FetchConversations() ?? new List<Conversation>();
            List<DirectMessage> contacts =
                await Universal.Plugin.FetchContacts() ?? new List<DirectMessage>();

            database.Conversations.Write(conversations);
            database.Contacts.Write(contacts);

            AvatarHydrator.HydrateCached(
                database,
                new[] { (Metadata)user }
                    .Concat(conversations.Where(c => c is Group).Cast<Metadata>())
            );
            AvatarHydrator.HydrateCachedDirectMessages(
                database,
                contacts.Concat(conversations.OfType<DirectMessage>())
            );

            return new SkymuSession(user, database, contacts, conversations);
        }

        private async Task InitiateMain()
        {
            Trace.WriteLine($"[LOGIN] Login success. Initiating main window...");
            if (SettingsManager.SaveCredentials)
            {
                SavedCredential cred = await Task.Run(async () =>
                    await Universal.Plugin.StoreCredential().ConfigureAwait(false));
                if (cred != null)
                    CredentialManager.Save(cred);
            }

            SkymuSession session;
            try
            {
                session = await BootstrapAsync();
            }
            catch (Exception ex)
            {
                PendingAutoLogin = null;
                ResetLoginUi(Universal.Lang["sF_LOGIN_WELCOME"]);
                await Dispatcher.UIThread.InvokeAsync(() => Universal.ExceptionHandler(ex));
                return;
            }

            void AttachMainWindow()
            {
                IMainWindowHolder mainWindow = _createMainWindow(session);
                MainWindowReady?.Invoke(mainWindow);
            }

            if (Dispatcher.UIThread.CheckAccess())
                AttachMainWindow();
            else
                await Dispatcher.UIThread.InvokeAsync(AttachMainWindow);
        }

        public class PluginListing
        {
            public PluginListing(string name, int index, string internalName, AuthenticationMethod authType, string textUsername, string textPassword)
            {
                DisplayName = name;
                PluginIndex = index;
                InternalName = internalName;
                AuthenticationType = authType;
                TextUsername = textUsername;
                TextPassword = textPassword;
            }

            public string DisplayName { get; private set; }
            public int PluginIndex { get; private set; }
            public string InternalName { get; private set; }
            public AuthenticationMethod AuthenticationType { get; private set; }
            public string TextUsername { get; private set; }
            public string TextPassword { get; private set; }
        }
    }
}
