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

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Themes.Simple;
using Avalonia.Threading;
using Classic.Avalonia.Theme;
using NativeTheme.Avalonia;
using Yggdrasil.Bifrost.Http;
using Skymu.Avalonia;
using Skymu.Caching;
using Skymu.Crossplatform;
using Skymu.Forms;
using Skymu.Forms.Pages;
using Skymu.UI;
using Skymu.Managers.Plugins;
using Skymu.Managers.Settings;
using Skymu.Managers.Language;
using Skymu.Managers.Sounds;
using Skymu.Managers.Themes;
using Skymu.Versioning;
using Skymu.WebServices;
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Yggdrasil;
using Yggdrasil.Audio;
using Yggdrasil.Bottles;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Skymu
{
    public partial class Universal : Application
    {
        // -----------------------------------------------------------------------------
        // Build information
        // -----------------------------------------------------------------------------

        public const string NAME = "Skymu";
        public static readonly BuildInfo BUILD_INFO = new BuildInfo(
            major: 0,
            update: 5,
            revision: 5,
            patch: 3,
            codename: "Wyrmwood",
            is_beta: false,
            beta_number: 0
            );

        // -----------------------------------------------------------------------------
        // Skymu controlled URLs
        // -----------------------------------------------------------------------------

        public const string GITHUB_OWNER = "TheSkymuTeam";
        public const string GITHUB_REPO = "Skymu";
        public const string DISCORD_SERVER_INVITE = "https://www.skymu.app/discord";
        public const string SKYMU_WEBSITE_HELP = "https://www.skymu.app/wiki/about";
        public const string SKYMU_WEBSITE = "https://www.skymu.app";
        public const string SKYMU_WEBSITE_PRIVACY = "https://www.skymu.app/privacy";
        public const string SKYMU_WEBSITE_DONATE = "https://www.skymu.app/donate";
        public const string SKYMU_WEBSERVICES_ADS = "https://www.skymu.app/ads";
        public const string SKYMU_WEBSERVICES_PACKAGE_REPO = "https://www.skymu.app/packages";
        public const string SKYMU_WEBSERVICES_DIRECTORY = "https://www.skymu.app/directory/";

        // -----------------------------------------------------------------------------
        // Third party URLs
        // -----------------------------------------------------------------------------

        public const string NET_DOWNLOAD_LINK = "https://dotnet.microsoft.com/en-us/download/dotnet";
        public const string NET_SIX_DOWNLOAD_LINK = "https://dotnet.microsoft.com/en-us/download/dotnet/6.0";
        public const string EASTER_SKYPE_SOUNDS_REMIX = "https://www.youtube.com/watch?v=kVsH_ySm5_E";
        public const string EASTER_CHANTE_SKYPE = "https://www.youtube.com/watch?v=cdtNIyx10DM";
        public const string GITHUB_BASE_URL = "https://api.github.com/repos/" + GITHUB_OWNER + "/" + GITHUB_REPO;
        public const string GITHUB_RELEASES_URL = GITHUB_BASE_URL + "/releases/latest";
        public const string GITHUB_PULLS_URL = GITHUB_BASE_URL + "/pulls";

        // -----------------------------------------------------------------------------
        // Globals
        // -----------------------------------------------------------------------------

        public static ICore Plugin;
        public static ICall CallPlugin;
        public static ICore[] PluginList;
        public static bool SignedIn = false;
        public static string Skin = SettingsManager.Skin;
        public static Platform Platform = Runtime.GetPlatformInfo();
        public static string PlatformStr = Runtime.GetPlatformInfo().OSDisplayName;
        public static string NetVersion = RuntimeInformation.FrameworkDescription;
        public static User CurrentUser;
        public static Bitmap AnonymousAvatar, GroupAvatar, UnknownAvatar, PlaceholderImage;
        public static ViewModels.MainViewModel ActiveViewModel;
        /// <summary>Registered by the login window so startup failures can return to the login form.</summary>
        public static Action RequestLoginSpinnerOff;
        private static Mutex mutex;
        private static CancellationTokenSource _pipeCts;
        private static bool _cleanedUp;
        private static string _logFilePath;
        internal static bool ConfigResetOnStartup = false;
        /// <summary>Suppress restart prompts while themes / migrator touch settings at startup.</summary>
        internal static bool SuppressSettingsRestartPrompt = true;
        public static LanguageManager Lang => (LanguageManager)Current.Resources["Lang"];

        public static event Action ThemeChanged;

        private static bool _isDarkTheme = false;
        public static bool IsDarkTheme
        {
            get => _isDarkTheme;
            set
            {
                if (_isDarkTheme == value) return;
                _isDarkTheme = value;
                ThemeChanged?.Invoke();
            }
        }

        private static void PluginPopup(
            object sender,
            DialogBottle e,
            string prefix,
            SkinnedWindow.IconType itype
        )
        {
            Dispatcher.UIThread.Post(() =>
            {
                var core = (ICore)sender;
                new Dialog(
                    itype,
                    e.Message,
                    prefix + core.Name,
                    blEnabled: !string.IsNullOrEmpty(e.CopyToClipboardText),
                    blText: "Copy to clipboard",
                    blAction: async () =>
                    {
                        await AvaloniaHelpers.SetClipboardText(e.CopyToClipboardText);
                        ShowMessage("Copied to clipboard.");
                    }
                ).Show();
            });
        }

        public static void PluginDialogHandler(object sender, DialogBottle e)
        {
            switch (e.Type)
            {
                case DialogType.Warning:
                    PluginPopup(sender, e, "Warning from plugin ", SkinnedWindow.IconType.Information);
                    break;
                case DialogType.Error:
                    PluginPopup(sender, e, "Error in plugin ", SkinnedWindow.IconType.Error);
                    break;
                case DialogType.Information:
                    PluginPopup(sender, e, "Message from plugin ", SkinnedWindow.IconType.Information);
                    break;
                case DialogType.Choice:
                    Dispatcher.UIThread.Post(() =>
                    {
                        Dialog dialog = new Dialog(
                            type: SkinnedWindow.IconType.Information,
                            content: e.Message,
                            header: ((ICore)sender).Name + " requests your choice",
                            brText: Lang["sF_CONFIRM_NO_BTN"],
                            blEnabled: true,
                            blText: Lang["sF_CONFIRM_YES"]
                        );
                        dialog.window.ButtonRightAction = () =>
                        {
                            e.Action(false);
                            dialog.Close();
                        };
                        dialog.window.ButtonLeftAction = () =>
                        {
                            e.Action(true);
                            dialog.Close();
                        };
                        dialog.Show();
                    }

                    );
                    break;
            }
        }

        public static void PluginNotificationHandler(object sender, MessageBottle e)
        {
            Dispatcher.UIThread.Post(() =>
            {
                ActiveViewModel?.HandleIncoming(e);
            });
        }

        static Universal()
        {
            InitLogging();

            if (!SettingsManager.AllowMultipleInstances)
            {
                try
                {
                    mutex = new Mutex(
                        true,
                        "Local\\Skymu_SingleInstance_"
                            + Assembly.GetExecutingAssembly().GetCustomAttribute<GuidAttribute>()
                            ?? "INVALIDGUID",
                        out var created
                    );

                    Trace.WriteLine($"[Universal] Mutex creation: {created}");

                    if (!created)
                    {
                        foreach (var arg in Environment.GetCommandLineArgs())
                        {
                            if (arg.StartsWith("/uri:"))
                            {
                                var uri = arg.Substring(5 + 6);
                                WriteToPipe("URI:" + uri);
                            }
                        }
                        WriteToPipe("WINDOW_ACTIVATE");
                        ShowMessage(
                            $"{NAME} is already running.\n\nYou can configure {NAME} to allow running multiple instances at the same time in the Options menu."
                        );
                        Terminate();
                        return;
                    }
                }
                catch
                {
                    try
                    {
                        Terminate();
                    }
                    catch
                    {
                        try
                        {
                            AvaloniaHelpers.ShutdownApp();
                        }
                        catch
                        {
                            Environment.Exit(1);
                        }
                    }
                }
            }
            AppDomain.CurrentDomain.ProcessExit += (e, s) =>
            {
                Tray.DisposeIcon();
            };
        }

        private static void Cleanup()
        {
            lock (typeof(Universal))
            {
                if (_cleanedUp)
                    return;
                _cleanedUp = true;
            }

            _pipeCts?.Cancel();

            try
            {
                ActiveViewModel?.Dispose();
            }
            catch { }
            try
            {
                Tray.DisposeIcon();
            }
            catch { }
            try
            {
                PluginManager.DisposeAll();
            }
            catch { }
            try
            {
                _ = DirectoryAPI.StopPolling();
            }
            catch { }
            try
            {
                ImageHelper.Clear();
                AnimatedGifCache.ClearDefault();
                NativeTheme.Avalonia.NativeThemeCore.Invalidate();
                SettingsManager.Save();
            }
            catch { }

            _pipeCts?.Dispose();
            _pipeCts = null;
            mutex?.Dispose();
            mutex = null;
        }

        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
            //Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) => { new SkypeAeroFrame(window).Apply(); }); // diddy.exe
        }

        private Bitmap GenerateAvatarImage(string avatar)
        {
            return ImageHelper.Load("Themeable/profile_pictures_" + avatar + ".png");
        }

        private void ApplyNativeNotificationDefault()
        {
            if (SettingsManager.ShouldDefaultToNativeNotifications)
                return;

            OS os = Universal.Platform?.OS ?? OS.Unknown;
            bool nativeDefault = os == OS.MacOS || os == OS.Linux;
            SettingsManager.UseNativeNotifications = nativeDefault;
            SettingsManager.ShouldDefaultToNativeNotifications = true;
        }

        public override void OnFrameworkInitializationCompleted()
        {
            AudioDevices.Provider = new Skymu.Crossplatform.Audio.SkymuAudioDeviceProvider();
            GroupAvatar = GenerateAvatarImage("group");
            AnonymousAvatar = GenerateAvatarImage("anonymous");
            UnknownAvatar = GenerateAvatarImage("unknown");
            Trace.WriteLine("[UNIVERSAL] Starting login window using skin " + Skin);

            ApplyControlTheme(SettingsManager.ControlTheme);
            var desktop = ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
            if (desktop != null)
            {
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                desktop.Exit += (s, e) =>
                {
                    Trace.WriteLine("[UNIVERSAL] Exiting application...");
                    Cleanup();
                    if (SignedIn)
                        SoundManager.PlaySynchronous("LOGOUT");
                };
            }
            Dispatcher.UIThread.UnhandledException += App_DispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
            if (!ThemeManager.Scan())
                Universal.ExceptionHandler(
                    new Exception("Could not find any compatible themes in directory /Themes.")
                );
            ThemeManager.LoadFromSettings();
            ApplyNativeNotificationDefault();
            if (SettingsManager.WindowChrome == Enumerations.WindowChrome.Unselected)
            {
                if (Platform.DwmIsCompositionEnabled) SettingsManager.WindowChrome = Enumerations.WindowChrome.SkypeAero; // We are able to draw the Skype Aero frame.
                else if (OperatingSystem.IsWindows() && Platform.NTVersion < 6) SettingsManager.WindowChrome = Enumerations.WindowChrome.SkypeXP; 
                else SettingsManager.WindowChrome = Enumerations.WindowChrome.Native;
            }
            SkymuHttpClient.DefaultRequestHeaders.UserAgent.ParseAdd($"{NAME}Client-" + Universal.BUILD_INFO.GetVersionString().Replace(":", "--"));
            SettingsManager.Proxy.PropertyChanged += (sender, args) =>
            {
                switch (args.PropertyName)
                {
                    case "ControlTheme":
                        ApplyControlTheme(SettingsManager.ControlTheme);
                        break;
                    case "WindowFrame":
                    case "Theme":
                    case "NativeMenuBar":
                    case "UseSystemCulture":
                        if (SuppressSettingsRestartPrompt)
                            break;
                        Dialog dialog = new Dialog(
                                   type: SkinnedWindow.IconType.Question,
                                   content: "You need to restart " + SettingsManager.BrandingName + " to fully apply this change. Would you like to save your settings and restart?",
                                   header: "Restart " + SettingsManager.BrandingName + "?",
                                   brText: Lang["sF_CONFIRM_NO_BTN"],
                                   blEnabled: true,
                                   blText: Lang["sF_CONFIRM_YES"]
                               );
                        dialog.window.ButtonRightAction = () =>
                        {
                            dialog.Close();
                        };
                        dialog.window.ButtonLeftAction = () =>
                        {
                            SettingsManager.Save();
                            Universal.Restart();
                        };
                        dialog.Show();
                        break;
                }
            };
            if (!SettingsManager.UseSystemCulture)
                CultureInfo.CurrentCulture = new CultureInfo(
                    GetCultureCode(SettingsManager.Language),
                    false
                );
            // TODO: Dynamically switch language without restart
            Trace.WriteLine("[UNIVERSAL] Starting login window using skin " + Skin);
            //Universal.ExceptionHandler(new Exception("Test!")); // goy
            switch (Skin)
            {
                case "Skype7":
                    new Skype7.Login().Show();
                    break;
                case "Skype6":
                    new Skype6.Login().Show();
                    break;
                case "Skype4":
                    new Skype4.Login().Show();
                    break;
                case "Skype5":
                default:
                    new Skype5.Login().Show();
                    break;
            }

            SuppressSettingsRestartPrompt = false;

            if (ConfigResetOnStartup)
            {
                ShowMessage(
                    $"{Universal.NAME} has discovered that your configuration file is corrupt or from an incompatible version of the application. " +
                    "It has been reset and your settings have been wiped.",
                    "Configuration file reset"
                );
            }

            _pipeCts = new CancellationTokenSource();
            CancellationToken pipeToken = _pipeCts.Token;

            Task.Run(async () =>
            {
                try
                {
                    while (!pipeToken.IsCancellationRequested)
                    {
                        using (var pipe = new NamedPipeServerStream($"{NAME}Pipe", PipeDirection.In))
                        {
                            await pipe.WaitForConnectionAsync(pipeToken).ConfigureAwait(false);
                            using (var reader = new StreamReader(pipe))
                            {
                                string msg = await reader.ReadLineAsync().ConfigureAwait(false);
                                if (string.IsNullOrEmpty(msg))
                                    continue;

                                if (msg == "WINDOW_ACTIVATE")
                                    Dispatcher.UIThread.Invoke(() =>
                                    {
                                        if (AvaloniaHelpers.GetMainWindow()?.WindowState == WindowState.Minimized)
                                            AvaloniaHelpers.GetMainWindow().WindowState = WindowState.Normal;
                                        AvaloniaHelpers.GetMainWindow()?.Show();
                                        AvaloniaHelpers.GetMainWindow()?.Activate();
                                    });
                                else if (msg.StartsWith("URI:"))
                                {
                                    msg = msg.Substring(msg.IndexOf(":") + 1);
                                    Trace.WriteLine($"[Universal] Got skymu URI: {msg}");
                                    URIHandler(msg);
                                }
                            }
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                }
                catch (IOException) when (pipeToken.IsCancellationRequested)
                {
                }
            });
            base.OnFrameworkInitializationCompleted();
        }

        public static string GetCultureCode(string displayName)
        {
            try
            {
                return CultureInfo
                        .GetCultures(CultureTypes.AllCultures)
                        .FirstOrDefault(c =>
                            c.NativeName.StartsWith(displayName)
                            || c.DisplayName.StartsWith(displayName)
                            || c.EnglishName.StartsWith(displayName)
                        )
                        ?.Name
                    ?? "en-US";
            }
            catch { }
            return "en-US";
        }

        public static void URIHandler(string uri)
        {
            if (uri.StartsWith("?"))
            {
                var cmd = uri.Substring(1);
                // TODO: Handle URI commands
            }
            else if (uri.StartsWith("#"))
            {
                // TODO: Handle "add" with AddContact thing
            }
            else
            {
                var questionmark = uri.IndexOf("?");
                var skypename = uri.Substring(0, questionmark == -1 ? uri.Length : questionmark);
                if (ActiveViewModel != null)
                {
                    Conversation found = null;
                    foreach (var c in ActiveViewModel.ConversationList)
                        if ((c is DirectMessage u) && u.Partner.Username == skypename)
                        {
                            found = c;
                            break;
                        }
                    if (found == null)
                        foreach (DirectMessage u in ActiveViewModel.ContactList)
                            if (u.Partner.Username == skypename)
                            {
                                found = u;
                                break;
                            }
                    if (found != null)
                        Dispatcher.UIThread.Invoke(() => ActiveViewModel.SelectConversation(found));
                }
            }
        }

        public static void Restart()
        {
            Cleanup();
            string exePath = Process.GetCurrentProcess().MainModule.FileName;
            Process.Start(exePath);
            AvaloniaHelpers.ShutdownApp();
        }

        internal static readonly HttpClient SkymuHttpClient = new HttpClient(new BifrostEngine())
        {
            Timeout = TimeSpan.FromSeconds(10),
        };

        private void App_DispatcherUnhandledException(
            object sender,
            DispatcherUnhandledExceptionEventArgs ev
        )
        {
            ExceptionHandler(ev.Exception);
            ev.Handled = true;
        }

        private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs ev)
        {
            Exception exception = ev.ExceptionObject as Exception;

            if (exception != null)
            {
                ExceptionHandler(exception);
            }
            else
            {
                ExceptionHandler(
                    new Exception(
                        $"{NAME} Exception Handling: CurrentDomain non-exception object thrown of an unknown nature.\n\n"
                            + ev.ToString()
                    )
                );
            }
        }

        public static void Hide(WindowClosingEventArgs ev = null)
        {
            Trace.WriteLine("[UNIVERSAL] Hiding application windows...");
            try
            {
                if (ev != null)
                {
                    ev.Cancel = true;
                }
                foreach (Window window in ((IClassicDesktopStyleApplicationLifetime)Current.ApplicationLifetime).Windows.ToList())
                {
                    window.Hide();
                }
            }
            catch
            {
                // butt
            }
        }

        public static void Close(bool donotask = true)
        {
            Trace.WriteLine("[UNIVERSAL] Closing application...");

            if (SettingsManager.QuitWithoutAsking)
                Terminate();
            try
            {
                string brand = SettingsManager.BrandingName;
                Dialog dialog = new Dialog(
                    SkinnedWindow.IconType.Question,
                    Lang["sQUIT_PROMPT"],
                    Lang["sQUIT_PROMPT_CAP"],
                    Lang["sQUIT_PROMPT_TITLE"],
                    null,
                    Lang["sZAPBUTTON_CANCEL"],
                    true,
                    null,
                    Lang["sF_CONFIRM_QUIT"],
                    false,
                    null,
                    null,
                    false,
                    null,
                    null,
                    donotask
                );
                dialog.window.ButtonLeftAction = () =>
                {
                    if (dialog.IsCheckBoxTicked())
                        SettingsManager.QuitWithoutAsking = true;
                    Terminate();
                };
                dialog.Show();
            }
            catch
            {
                Terminate(); // in case app is already too dead to show dialog by the time this is called
            }
        }

        public static void Terminate()
        {
            Cleanup();
            AvaloniaHelpers.ShutdownApp();
        }

        public static void ExceptionHandler(Exception ex)
        {
            Trace.WriteLine("[UNIVERSAL] Exception caught: " + ex);
            string brand = SettingsManager.BrandingName;
            Forms.Pages.ErrorWindow page = new Forms.Pages.ErrorWindow(ex.ToString());
            SkinnedWindow frame = new SkinnedWindow(page)
            {
                HeaderIcon = SkinnedWindow.IconType.Crash,
                HeaderText = "That wasn't supposed to happen...",
                Title = brand + " Error"
            };
            frame.ButtonRightAction = () => frame.Close();
            try
            {
                frame.ButtonRightText = Universal.Lang?["sZAPBUTTON_CLOSE"] ?? "Close";
            }
            catch
            {
                frame.ButtonRightText = "Close";
            }
            // Copy stack trace to clipboard
            frame.ButtonLeftEnabled = true;
            frame.ButtonLeftAction = () => page.CopyToClipboard();
            frame.ButtonLeftText = "Copy to clipboard";
            // Show logs
            frame.ButtonEdgeLeftEnabled = true;
            frame.ButtonEdgeLeftAction = () => ShowLog();
            frame.ButtonEdgeLeftText = "Show program log";
            AvaloniaHelpers.PresentSkinnedWindow(frame);
        }



        private static void InitLogging()
        {
            // why should the user opt out?
            // if (!Environment.GetCommandLineArgs().Contains("/log")) return;

            try
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    NAME, "logs");
                Directory.CreateDirectory(dir);

                string file = Path.Combine(dir,
                    $"skymu-{DateTime.Now:yyyyMMdd-HHmmss}-{Process.GetCurrentProcess().Id}.log");

                _logFilePath = file;
                Trace.Listeners.Add(new TextWriterTraceListener(file));
                Trace.AutoFlush = true; 
            }
            catch { } // logging must never stop startup
        }

        public static void ShowLog()
        {
            if (_logFilePath == null)
            {
                ShowMessage($"Logging is disabled or there was an error creating the log file.");
                return;
            }

            try
            {
                Trace.Flush();

                string text;
                using (var stream = new FileStream(_logFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream))
                    text = reader.ReadToEnd();

                var page = new LogWindow(text);
                var frame = new SkinnedWindow(page)
                {
                    HeaderIcon = SkinnedWindow.IconType.Crash,
                    HeaderText = "Program log",
                    Title = SettingsManager.BrandingName + " Log"
                };
                frame.ButtonRightAction = () => frame.Close();
                frame.ButtonRightText = Lang["sZAPBUTTON_CLOSE"];
                frame.ButtonLeftAction = () => page.CopyToClipboard();
                frame.ButtonLeftText = "Copy to clipboard";
                AvaloniaHelpers.PresentSkinnedWindow(frame);
            }
            catch (Exception ex)
            {
                ShowMessage($"Could not open the log: {ex.Message}");
            }
        }

        public static void ShowMessage(
            string content,
            string title = null,
            SkinnedWindow.IconType icon = SkinnedWindow.IconType.Information
        )
        {
            if (title is null) title = Universal.Lang["sF_INFORM_DEFAULT_CAPTION"];
            new Dialog(
                icon,
                content,
                title,
                null,
                null,
                Universal.Lang["sF_CONFIRM_OK_BTN"]
            ).Show();
        }

        public static void NotImplemented(string feature)
        {
            new Dialog(
                SkinnedWindow.IconType.Information,
                feature + " hasn't been added to " + SettingsManager.BrandingName + " yet.",
                "Feature not implemented",
                null,
                null,
                "OK"
            ).Show();
        }

        private static void WriteToPipe(string data)
        {
            try
            {
                var pipe = new NamedPipeClientStream(".", $"{NAME}Pipe", PipeDirection.Out);

                pipe.Connect(1000);

                var writer = new StreamWriter(pipe);
                writer.AutoFlush = true;

                writer.WriteLine(data);

                writer.Dispose();
                pipe.Dispose();
            }
            catch { }
        }

        private void ApplyControlTheme(string themeName)
        {
            if (string.IsNullOrEmpty(themeName))
                themeName = "Native";

            IStyle theme;
            if (themeName.Contains("Fluent")) theme = new FluentTheme();
            else if (themeName.Contains("Classic")) theme = new ClassicTheme();
            else if (themeName.Contains("Native")) theme = NativeThemeCore.Generate(); // TODO crossplatform Native theme?
            else theme = new SimpleTheme();

            try
            {
                foreach (var existing in Styles.Where(s => s is FluentTheme || s is SimpleTheme).ToList())
                    Styles.Remove(existing);

                Styles.Insert(0, theme);
            }
            catch (Exception ex)
            {
                Universal.ShowMessage($"Failed to apply Avalonia theme: {ex.Message}");
            }
        }

        public static void OpenURL(string url, bool safety_mode = false)
        {
            if (safety_mode)
            {
                bool notWebpage = false;
                if (!url.StartsWith("http://") && !url.StartsWith("https://") && !url.StartsWith("ftp://") && !url.StartsWith("sftp://") && !url.StartsWith("gopher://")) notWebpage = true;
                if (!notWebpage && !SettingsManager.ShowInlineLinkWarning)
                {
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                    return;
                }
                Dialog dialog = new Dialog(
                type: notWebpage ? SkinnedWindow.IconType.Information : SkinnedWindow.IconType.Question,
                content: notWebpage ?
                "You've clicked on an inline link that does not point to a webpage, Gopher site, or FTP/SFTP server:\n" + url + "\n\nThis is most likely a harmless custom protocol registered " +
                "by a program you have installed, but it could also be an attempt to trick you into running malicious code that compromises the security of your " +
                "computer."
                :
                "You just clicked on an inline link that points to the following URL:\n" + url + "\n\nWould you still like to open it?",
                header: notWebpage ? "Open non-Web inline link?" : "Open inline link?",
                brText: Lang["sF_CONFIRM_NO_BTN"],
                blEnabled: true,
                blText: Lang["sF_CONFIRM_YES"],
                cbEnabled: !notWebpage,
                        onClosing: (s, e) =>
                        {
                            if (!notWebpage)
                            {
                                if (((Dialog)s).IsCheckBoxTicked())
                                {
                                    SettingsManager.ShowInlineLinkWarning = false;
                                }
                                else
                                {
                                    SettingsManager.ShowInlineLinkWarning = true;
                                }
                            }

                        }
            ); ;
                dialog.window.ButtonRightAction = () =>
                {
                    dialog.Close();
                };
                dialog.window.ButtonLeftAction = () =>
                {
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                    dialog.Close();
                };
                dialog.Show();
            }
            else Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

        }
    }
}
