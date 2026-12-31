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

// Ts is basically just a drop in, XAML and code behind replacement for microdick's Properties.Settings
// thing except it actually writes to a standard JSON config file like a normal person ... -omega

using Skymu.Enumerations;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Skymu.Settings
{
	public static class SettingsManager
	{
		private const int ConfigRevision = 5;

        #region Skymu/Audio

        public static string InputID
        {
            get => SELECT("InputID", string.Empty, "Skymu/Audio");
            set => WRITE("InputID", value, nameof(InputID), "Skymu/Audio");
        }

        public static string OutputID
        {
            get => SELECT("OutputID", string.Empty, "Skymu/Audio");
            set => WRITE("OutputID", value, nameof(OutputID), "Skymu/Audio");
        }

        public static string RingingID
        {
            get => SELECT("RingingID", string.Empty, "Skymu/Audio");
            set => WRITE("RingingID", value, nameof(RingingID), "Skymu/Audio");
        }

        #endregion

        #region Skymu/Behavior

        public static bool QuitWithoutAsking
        {
            get => SELECT("QuitWithoutAsking", false, "Skymu/Behavior");
            set => WRITE("QuitWithoutAsking", value, nameof(QuitWithoutAsking), "Skymu/Behavior");
        }

        #endregion

        #region Skymu/Localization

        public static string Language
        {
            get => SELECT("Language", "English", "Skymu/Localization");
            set => WRITE("Language", value, nameof(Language), "Skymu/Localization");
        }

        public static bool UseSystemCulture
        {
            get => SELECT("UseSystemCulture", true, "Skymu/Localization");
            set => WRITE("UseSystemCulture", value, nameof(UseSystemCulture), "Skymu/Localization");
        }

        #endregion

        #region Skymu/Notifications

        public static bool EnableNotifications
        {
            get => SELECT("EnableNotifications", true, "Skymu/Notifications");
            set => WRITE("EnableNotifications", value, nameof(EnableNotifications), "Skymu/Notifications");
        }

        public static bool NativeNotifsDefaultSet
        {
            get => SELECT("NativeNotifsDefaultSet", false, "Skymu/Notifications");
            set => WRITE("NativeNotifsDefaultSet", value, nameof(NativeNotifsDefaultSet), "Skymu/Notifications");
        }

        public static bool UseNativeNotifications
        {
            get => SELECT("UseNativeNotifications", false, "Skymu/Notifications");
            set => WRITE("UseNativeNotifications", value, nameof(UseNativeNotifications), "Skymu/Notifications");
        }

        /// <summary> true = do not inform </summary>
        public static bool InformDND
        {
            get => SELECT("InformDND", false, "Skymu/Notifications");
            set => WRITE("InformDND", value, nameof(InformDND), "Skymu/Notifications");
        }

        #endregion

        #region Skymu/Compatibility

        /// <summary> true = already closed the "this is converstaions list" popup on Skype 4 </summary>
        public static bool InboxNoticeShown
        {
            get => SELECT("InboxNoticeShown", false, "Skymu/Compatibility");
            set => WRITE("InboxNoticeShown", value, nameof(InboxNoticeShown), "Skymu/Compatibility");
        }

        #endregion

        #region Skymu/Presence

        /// <summary> true = hide the sidebar on call start </summary>
        public static bool HideLeftHandSide
        {
            get => SELECT("HideLeftHandSide", false, "Skymu/Presence");
            set => WRITE("HideLeftHandSide", value, nameof(HideLeftHandSide), "Skymu/Presence");
        }

        #endregion

        #region Skymu/Accounts

        public static bool AutoLogin
        {
            get => SELECT("AutoLogin", true, "Skymu/Accounts");
            set => WRITE("AutoLogin", value, nameof(AutoLogin), "Skymu/Accounts");
        }

        public static bool SaveCredentials
        {
            get => SELECT("SaveCredentials", true, "Skymu/Accounts");
            set => WRITE("SaveCredentials", value, nameof(SaveCredentials), "Skymu/Accounts");
        }

        #endregion

        #region Skymu/MainWindow

        public static double SidebarWidth
        {
            get => SELECT("ConvListWidth", -1.0, "Skymu/MainWindow");
            set => WRITE("ConvListWidth", value, nameof(SidebarWidth), "Skymu/MainWindow");
        }

        public static bool SavePosition
        {
            get => SELECT("SaveWindowPosition", true, "Skymu/MainWindow");
            set => WRITE("SaveWindowPosition", value, nameof(SavePosition), "Skymu/MainWindow");
        }

        public static double Height
        {
            get => SELECT("Height", (double)-1, "Skymu/MainWindow");
            set => WRITE("Height", value, nameof(Height), "Skymu/MainWindow");
        }

        public static bool Maximized
        {
            get => SELECT("Maximized", false, "Skymu/MainWindow");
            set => WRITE("Maximized", value, nameof(Maximized), "Skymu/MainWindow");
        }

        public static double Width
        {
            get => SELECT("Width", (double)-1, "Skymu/MainWindow");
            set => WRITE("Width", value, nameof(Width), "Skymu/MainWindow");
        }

        public static double X
        {
            get => SELECT("X", (double)-1, "Skymu/MainWindow");
            set => WRITE("X", value, nameof(X), "Skymu/MainWindow");
        }

        public static double Y
        {
            get => SELECT("Y", (double)-1, "Skymu/MainWindow");
            set => WRITE("Y", value, nameof(Y), "Skymu/MainWindow");
        }

        #endregion

        #region Skymu/Appearance

        public static WindowChrome WindowFrame
        {
            get => SELECT("WindowFrame", WindowChrome.Unselected, "Skymu/Appearance");
            set => WRITE("WindowFrame", value, nameof(WindowFrame), "Skymu/Appearance");
        }

        public static bool NativeMenuBar
        {
            get => SELECT("NativeMenuBar", false, "Skymu/Appearance");
            set => WRITE("NativeMenuBar", value, nameof(NativeMenuBar), "Skymu/Appearance");
        }

        public static bool RoomCallUI
        {
            get => SELECT("RoomCallUI", false, "Skymu/Appearance");
            set => WRITE("RoomCallUI", value, nameof(RoomCallUI), "Skymu/Appearance");
        }

        public static bool ShowCallWatermark
        {
            get => SELECT("ShowCallWatermark", true, "Skymu/Appearance");
            set => WRITE("ShowCallWatermark", value, nameof(ShowCallWatermark), "Skymu/Appearance");
        }

        public static int EmojiFps
        {
            get => SELECT("EmojiFps", 50, "Skymu/Appearance");
            set => WRITE("EmojiFps", value, nameof(EmojiFps), "Skymu/Appearance");
        }

        public static string Theme
        {
            get => SELECT("Theme", "Default", "Skymu/Appearance");
            set => WRITE("Theme", value, nameof(Theme), "Skymu/Appearance");
        }

        public static string ControlTheme
        {
            get => SELECT("ControlTheme", "Native", "Skymu/Appearance");
            set => WRITE("ControlTheme", value, nameof(ControlTheme), "Skymu/Appearance");
        }

        public static string Skin
        {
            get => SELECT("Skin", "Skype5", "Skymu/Appearance");
            set => WRITE("Skin", value, nameof(Skin), "Skymu/Appearance");
        }

        public static bool DynamicSidebarTabs
        {
            get => SELECT("DynamicSidebarTabs", false, "Skymu/Appearance");
            set => WRITE("DynamicSidebarTabs", value, nameof(DynamicSidebarTabs), "Skymu/Appearance");
        }

        public static bool BlueNotifications
        {
            get => SELECT("BlueNotifications", false, "Skymu/Appearance");
            set => WRITE("BlueNotifications", value, nameof(BlueNotifications), "Skymu/Appearance");
        }

        /// <summary>
        /// If FALSE dynamic window colors will be used, i.e. inactive window = gray gradient, active window = blue gradient.
        /// If TRUE a single solid window color will be maintained whether the window is active or inactive.
        /// </summary>
        public static bool DynamicBackground
        {
            get => SELECT("DynamicBackground", true, "Skymu/Appearance");
            set => WRITE("DynamicBackground", value, nameof(DynamicBackground), "Skymu/Appearance");
        }

        public static bool NikoIcons
        {
            get => SELECT("NikoIcons", false, "Skymu/Appearance");
            set => WRITE("NikoIcons", value, nameof(NikoIcons), "Skymu/Appearance");
        }

        public static bool UseHardwareAcceleration
        {
            get => SELECT("UseHardwareAcceleration", false, "Skymu/Appearance");
            set => WRITE("UseHardwareAcceleration", value, nameof(UseHardwareAcceleration), "Skymu/Appearance");
        }

        #endregion

        #region Skymu/Debug

        public static bool SeparateCredentialsForDebug
        {
            get => SELECT("SeparateCredentialsForDebug", false, "Skymu/Debug");
            set => WRITE("SeparateCredentialsForDebug", value, nameof(SeparateCredentialsForDebug), "Skymu/Debug");
        }

        #endregion

        #region Skymu/Larp

        public static int CredsSubCount
        {
            get => SELECT("CredsSubCount", 0, "Skymu/Larp");
            set => WRITE("CredsSubCount", value, nameof(CredsSubCount), "Skymu/Larp");
        }

        public static string BrandingName
        {
            get => SELECT("BrandingName", "Skype", "Skymu/Larp");
            set => WRITE("BrandingName", value, nameof(BrandingName), "Skymu/Larp");
        }

        public static string CredsText
        {
            get => SELECT("CredsText", "$ 0.00", "Skymu/Larp");
            set => WRITE("CredsText", value, nameof(CredsText), "Skymu/Larp");
        }

        #endregion

        #region Skymu/Messaging

        // TODO Above is not needed if we have a NotificationTrigger of 0.
        // TODO This should be migrated to a check list. The code works fine I believe - we'd like to have a checkbox that calculates the value.
        public static NotificationTriggerType NotificationTrigger
        {
            get => SELECT("NotificationTrigger", NotificationTriggerType.PDM, "Skymu/Messaging");
            set => WRITE("NotificationTrigger", value, nameof(NotificationTrigger), "Skymu/Messaging");
        }

        // TODO This should be merged with above after the change. Make sure to add a Migrator.cs rule detecting this, and merging two variables.
        public static bool AllowImplicitMentions
        {
            get => SELECT("AllowImplicitMentions", true, "Skymu/Messaging");
            set => WRITE("AllowImplicitMentions", value, nameof(AllowImplicitMentions), "Skymu/Messaging");
        }

        public static bool ShowServerNicknames
        {
            get => SELECT("ShowServerNicknames", false, "Skymu/Messaging");
            set => WRITE("ShowServerNicknames", value, nameof(ShowServerNicknames), "Skymu/Messaging");
        }

        public static bool ShowInlineLinkWarning
        {
            get => SELECT("ShowInlineLinkWarning", true, "Skymu/Messaging");
            set => WRITE("ShowInlineLinkWarning", value, nameof(ShowInlineLinkWarning), "Skymu/Messaging");
        }

        public static bool ScrollToBottomOnCall
        {
            get => SELECT("ScrollToBottomOnCall", false, "Skymu/Messaging");
            set => WRITE("ScrollToBottomOnCall", value, nameof(ScrollToBottomOnCall), "Skymu/Messaging");
        }

        public static int MessagesToFetch
        {
            get => SELECT("MessagesToFetch", 30, "Skymu/Messaging");
            set => WRITE("MessagesToFetch", value, nameof(MessagesToFetch), "Skymu/Messaging");
        }

        public static int MsgLoadCount
        {
            get => MessagesToFetch;
            set => MessagesToFetch = value;
        }

        /// <summary>
        /// If FALSE original versions of edited and deleted messages will not be stored.
        /// If TRUE original versions of edited and deleted messages will be stored. Not recommended for message streaming plugins.
        /// </summary>
        public static bool MessageLogger
        {
            get => SELECT("MessageLogger", false, "Skymu/Messaging");
            set => WRITE("MessageLogger", value, nameof(MessageLogger), "Skymu/Messaging");
        }

        #endregion

        #region Skymu/Plugins

        public static string CustomPluginPath
        {
            get => SELECT("CustomPluginPath", string.Empty, "Skymu/Plugins");
            set => WRITE("CustomPluginPath", value, nameof(CustomPluginPath), "Skymu/Plugins");
        }

        #endregion

        #region Skymu/Updater

        public static bool CheckUpdates
        {
            get => SELECT("CheckUpdates", true, "Skymu/Updater");
            set => WRITE("CheckUpdates", value, nameof(CheckUpdates), "Skymu/Updater");
        }

        public static string SkippedVersion
        {
            get => SELECT("SkippedVersion", string.Empty, "Skymu/Updater");
            set => WRITE("SkippedVersion", value, nameof(SkippedVersion), "Skymu/Updater");
        }

        public static bool AllowBetaBuildUpdates
        {
            get => SELECT("AllowBetaBuildUpdates", true, "Skymu/Updater");
            set => WRITE("AllowBetaBuildUpdates", value, nameof(AllowBetaBuildUpdates), "Skymu/Updater");
        }

        #endregion

        #region Skymu/WebServices

        /// <summary>
        /// If FALSE user statistics like display name and username will be sent to Skymu servers. (Opt-in)
        /// If TRUE user statistics will be anonymized and random data will be sent to the servers. (Default)
        /// </summary>
        public static bool Anonymize
        {
            get => SELECT("Anonymize", true, "Skymu/WebServices");
            set => WRITE("Anonymize", value, nameof(Anonymize), "Skymu/WebServices");
        }

        /// <summary>
        /// If FALSE Skymu will make connections to skymu.app servers as usual.
        /// If TRUE Skymu will block all connections to skymu.app servers.
        /// </summary>
        public static bool DisableSWS
        {
            get => SELECT("DisableSWS", false, "Skymu/WebServices");
            set => WRITE("DisableSWS", value, nameof(DisableSWS), "Skymu/WebServices");
        }

        /// <summary>
        /// If FALSE a dialog will be shown
        /// If TRUE no dialog will be shown. Automatically set to TRUE after dialog is shown once.
        /// </summary>
        public static bool SWSOptOutShown
        {
            get => SELECT("SWSOptOutShown", false, "Skymu/WebServices");
            set => WRITE("SWSOptOutShown", value, nameof(SWSOptOutShown), "Skymu/WebServices");
        }

        /// <summary>
        /// If FALSE a dialog will be shown
        /// If TRUE no dialog will be shown. Automatically set to TRUE after dialog is shown once.
        /// </summary>
        public static bool UserDataPublishOptInShown
        {
            get => SELECT("UserDataPublishOptInShown", false, "Skymu/WebServices");
            set => WRITE("UserDataPublishOptInShown", value, nameof(UserDataPublishOptInShown), "Skymu/WebServices");
        }

        public static bool EnableCommunityAds
        {
            get => SELECT("EnableCommunityAds", true, "Skymu/WebServices");
            set => WRITE("EnableCommunityAds", value, nameof(EnableCommunityAds), "Skymu/WebServices");
        }

        public static bool EnableSkypeHome
        {
            get => SELECT("EnableSkypeHome", true, "Skymu/WebServices");
            set => WRITE("EnableSkypeHome", value, nameof(EnableSkypeHome), "Skymu/WebServices");
        }

        #endregion

        #region Skymu/Sounds

        public static bool CallOutToReconnectSound
        {
            get => SELECT("CallOutToReconnectSound", false, "Skymu/Sounds");
            set => WRITE("CallOutToReconnectSound", value, nameof(CallOutToReconnectSound), "Skymu/Sounds");
        }

        public static Soundpack SoundPack
        {
            get => SELECT("SoundPack", Soundpack.Enhanced, "Skymu/Sounds");
            set => WRITE("SoundPack", value, nameof(SoundPack), "Skymu/Sounds");
        }

        #endregion

        #region Skymu/System

        /// <summary>
        /// If FALSE a warning will be shown if you are running a version of Windows or Wine with incompatibilities.
        /// If TRUE no warning will be shown. Automatically set to TRUE after warning is shown once.
        /// </summary>
        public static bool OldPlatformWarningShown
        {
            get => SELECT("OldPlatformWarningShown", false, "Skymu/System");
            set => WRITE("OldPlatformWarningShown", value, nameof(OldPlatformWarningShown), "Skymu/System");
        }

        /// <summary>
        /// If FALSE warnings will be shown if you are running an older version of .NET than the latest supported.
        /// If TRUE no warning will be shown. Set to TRUE if user clicks "Do not show this again" on a warning.
        /// </summary>
        public static bool OldNetWarningShown
        {
            get => SELECT("ShowOldDotNetWarnings", false, "Skymu/System");
            set => WRITE("ShowOldDotNetWarnings", value, nameof(OldNetWarningShown), "Skymu/System");
        }

        #endregion

        #region Skymu/Startup

        public static bool CheckSpeedOnStartup
        {
            get => SELECT("CheckSpeedOnStartup", false, "Skymu/Startup");
            set => WRITE("CheckSpeedOnStartup", value, nameof(CheckSpeedOnStartup), "Skymu/Startup");
        }

        public static bool AllowMultipleInstances
        {
            get => SELECT("AllowMultipleInstances", false, "Skymu/Startup");
            set => WRITE("AllowMultipleInstances", value, nameof(AllowMultipleInstances), "Skymu/Startup");
        }

        public static bool StartMinimized
        {
            get => SELECT("StartMinimized", false, "Skymu/Startup");
            set => WRITE("StartMinimized", value, nameof(StartMinimized), "Skymu/Startup");
        }

        #endregion


        #region Platform specific impl

        /// <summary>
        /// If FALSE Skymu will not start when the computer starts.
        /// If TRUE Skymu will start when the computer starts.
        /// </summary>
        public static bool AutoLaunch
		{
			get => Crossplatform.AutoLaunch.Get();
			set => Crossplatform.AutoLaunch.Set(value);
		}

		#endregion

		public static void Save() { }

		public static void Reset()
		{
			lock (_settingsGate)
			{
				if (File.Exists(FilePath))
					File.Delete(FilePath);
				if (File.Exists(LegacyFilePath))
					File.Delete(LegacyFilePath);
				_settingsDocument = null;
				_settingsStamp = null;
				_yDocument = null;
				_yStamp = null;
			}
		}

		private static readonly string FilePath = Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
			Universal.NAME,
			"config.json"
		);

		private static readonly string LegacyFilePath = Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
			Universal.NAME,
			"shared.xml"
		);

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        private static readonly JsonDocumentOptions ParseOptions = new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };
        private static readonly object _settingsGate = new object();
		private static JsonObject _settingsDocument;
		private static string _settingsStamp;
		private static JsonObject _yDocument;
		private static string _yStamp;

		private static string GetStamp(string path)
		{
			if (!File.Exists(path))
				return null;

			using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
			using (var sha = SHA256.Create())
			{
				var hash = sha.ComputeHash(stream);
				return File.GetLastWriteTimeUtc(path).Ticks + ":" + stream.Length + ":" + Convert.ToBase64String(hash);
			}
		}

        private static JsonObject SortJson(JsonObject obj)
        {
            var sorted = new JsonObject();

            foreach (var item in obj.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
            {
                if (item.Value is JsonObject child)
                    sorted[item.Key] = SortJson(child);
                else if (item.Value is JsonArray array)
                    sorted[item.Key] = array.DeepClone();
                else
                    sorted[item.Key] = item.Value?.DeepClone();
            }

            return sorted;
        }

        private static JsonObject LoadOrCreate()
		{
			lock (_settingsGate)
			{
				if (File.Exists(LegacyFilePath))
				{
					Universal.ConfigResetOnStartup = true;

					try
					{
						File.Delete(LegacyFilePath);
					}
					catch
					{
						return _settingsDocument ?? new JsonObject { ["Revision"] = ConfigRevision };
					}
				}

				string stamp = null;
				bool stampReadFailed = false;
				try
				{
					stamp = GetStamp(FilePath);
				}
				catch
				{
					stampReadFailed = true;
				}

				if (_settingsDocument != null && _settingsStamp == stamp)
					return _settingsDocument;

				if (File.Exists(FilePath))
				{
					if (stampReadFailed)
						return _settingsDocument ?? new JsonObject { ["Revision"] = ConfigRevision };

					bool reset = false;
					try
					{
                        var loaded = JsonNode.Parse(File.ReadAllText(FilePath), documentOptions: ParseOptions) as JsonObject; 
                        if (loaded != null && int.TryParse(loaded["Revision"]?.ToString(), out var revision))
						{
							if (revision == ConfigRevision)
							{
								_settingsDocument = loaded;
								_settingsStamp = stamp;
								return loaded;
							}
						}
						reset = true;
					}
					catch (JsonException)
					{
						reset = true;
					}
					catch
					{
						return _settingsDocument ?? new JsonObject { ["Revision"] = ConfigRevision };
					}

					if (reset)
					{
						Universal.ConfigResetOnStartup = true;
						try
						{
							File.Delete(FilePath);
						}
						catch
						{
							return _settingsDocument ?? new JsonObject { ["Revision"] = ConfigRevision };
						}
					}
				}

				Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
				var doc = new JsonObject { ["Revision"] = ConfigRevision };

                File.WriteAllText(FilePath, SortJson(doc).ToJsonString(JsonOptions)); 
                _settingsDocument = doc;
				try
				{
					_settingsStamp = GetStamp(FilePath);
				}
				catch
				{
					_settingsStamp = null;
				}
				return doc;
			}
		}

		private static JsonObject GetOrCreateNode(JsonObject doc, string path)
		{
			var parts = path.Split('/');
			JsonObject current = doc;
			foreach (var part in parts)
			{
				if (!(current[part] is JsonObject next))
				{
					next = new JsonObject();
					current[part] = next;
				}
				current = next;
			}
			return current;
		}

        private static JsonNode Get(string key, string path_json)
        {
            try
            {
                var doc = LoadOrCreate();
                return GetOrCreateNode(doc, path_json)[key];
            }
            catch
            {
                return null;
            }
        }

        private static bool Set<T>(string key, T value, string path_json)
        {
            try
            {
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    lock (_settingsGate)
                    {
                        var doc = LoadOrCreate();
                        string stamp = _settingsStamp;
                        var node = GetOrCreateNode(doc, path_json);

                        node[key] = JsonSerializer.SerializeToNode(value, JsonOptions);

                        if (GetStamp(FilePath) != stamp)
                            continue;

                        File.WriteAllText(FilePath, SortJson(doc).ToJsonString(JsonOptions)); _settingsStamp = GetStamp(FilePath);
                        return true;
                    }
                }
            }
            catch { }

            lock (_settingsGate)
            {
                _settingsDocument = null;
                _settingsStamp = null;
            }
            return false;
        }

        private static string SELECT(string key, string default_value, string path_json)
        {
            var node = Get(key, path_json);

            if (node == null)
            {
                Set(key, default_value, path_json);
                return default_value;
            }

            try
            {
                return node.GetValue<string>();
            }
            catch
            {
                Set(key, default_value, path_json);
                return default_value;
            }
        }

        private static bool SELECT(string key, bool default_value, string path_json)
        {
            var node = Get(key, path_json);

            if (node == null)
            {
                Set(key, default_value, path_json);
                return default_value;
            }

            try
            {
                return node.GetValue<bool>();
            }
            catch
            {
                Set(key, default_value, path_json);
                return default_value;
            }
        }

        private static int SELECT(string key, int default_value, string path_json)
        {
            var node = Get(key, path_json);

            if (node == null)
            {
                Set(key, default_value, path_json);
                return default_value;
            }

            try
            {
                return node.GetValue<int>();
            }
            catch
            {
                Set(key, default_value, path_json);
                return default_value;
            }
        }

        private static double SELECT(string key, double default_value, string path_json)
        {
            var node = Get(key, path_json);

            if (node == null)
            {
                Set(key, default_value, path_json);
                return default_value;
            }

            try
            {
                return node.GetValue<double>();
            }
            catch
            {
                Set(key, default_value, path_json);
                return default_value;
            }
        }

        private static TEnum SELECT<TEnum>(string key, TEnum default_value, string path_json)
            where TEnum : struct, Enum
        {
            var node = Get(key, path_json);

            if (node == null)
            {
                Set(key, default_value.ToString(), path_json);
                return default_value;
            }

            if (Enum.TryParse<TEnum>(node.ToString(), true, out var result))
                return result;

            Set(key, default_value.ToString(), path_json);
            return default_value;
        }

        private static void WRITE<T>(string key, T value, string propName, string path_json)
        {
            if (Set(key, value, path_json))
                Proxy.Notify(propName);
        }

        private static void WRITE<T>(string key, T value, string path_json)
        {
            Set(key, value, path_json);
        }

        private static readonly string Y_FilePath = Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
			"Yggdrasil",
			"ratatoskr.json"
		);

		private static JsonObject Y_LoadOrCreate()
		{
			lock (_settingsGate)
			{
				string stamp = GetStamp(Y_FilePath);
				if (_yDocument != null && _yStamp == stamp)
					return _yDocument;

				if (File.Exists(Y_FilePath))
				{
                    _yDocument = JsonNode.Parse(File.ReadAllText(Y_FilePath), documentOptions: ParseOptions) as JsonObject; 
                    if (_yDocument == null)
						throw new JsonException();

					_yStamp = GetStamp(Y_FilePath);
					return _yDocument;
				}

				Directory.CreateDirectory(Path.GetDirectoryName(Y_FilePath));
				var doc = new JsonObject();
				File.WriteAllText(Y_FilePath, doc.ToJsonString(JsonOptions));
				_yDocument = doc;
				_yStamp = GetStamp(Y_FilePath);
				return doc;
			}
		}

		private static T Y_SELECT<T>(string key, T def)
			where T : struct, Enum
		{
			try
			{
				var doc = Y_LoadOrCreate();
				var raw = doc[key]?.ToString();
				if (raw != null && Enum.TryParse<T>(raw, true, out var result))
					return result;
				return def;
			}
			catch
			{
				return def;
			}
		}

		private static string Y_SELECT(string key, string def)
		{
			try
			{
				var doc = Y_LoadOrCreate();
				return doc[key]?.ToString() ?? def;
			}
			catch
			{
				return def;
			}
		}

		private static void Y_WRITE<T>(string key, T value, string propName)
		{
			try
			{
				bool saved = false;
				for (int attempt = 0; attempt < 8; attempt++)
				{
					lock (_settingsGate)
					{
						var doc = Y_LoadOrCreate();
						string stamp = _yStamp;
						doc[key] = value.ToString();

						try
						{
							if (GetStamp(Y_FilePath) != stamp)
								continue;

							File.WriteAllText(Y_FilePath, doc.ToJsonString(JsonOptions));
							_yStamp = GetStamp(Y_FilePath);
						}
						catch
						{
							_yDocument = null;
							_yStamp = null;
							break;
						}

						saved = true;
						break;
					}
				}

				if (!saved)
				{
					lock (_settingsGate)
					{
						_yDocument = null;
						_yStamp = null;
					}
					return;
				}
				Proxy.Notify(propName);
			}
			catch { }
		}

		private static string PluginPath(string pluginInternalName, Yggdrasil.Enumerations.PluginSettingScope scope, string userIdentifier)
		{
			string basePath = "Plugins/" + (pluginInternalName ?? string.Empty);
			if (scope == Yggdrasil.Enumerations.PluginSettingScope.User && !string.IsNullOrEmpty(userIdentifier))
				return basePath + "/" + userIdentifier;
			return basePath;
		}

		private sealed class PluginSettingsStore : Yggdrasil.IPluginSettingsStore
		{
			public string GetString(string pluginInternalName, Yggdrasil.Enumerations.PluginSettingScope scope, string key, string defaultValue, string userIdentifier)
			{
				return SELECT(key, defaultValue ?? string.Empty, PluginPath(pluginInternalName, scope, userIdentifier));
			}

			public void SetString(string pluginInternalName, Yggdrasil.Enumerations.PluginSettingScope scope, string key, string value, string userIdentifier)
			{
				WRITE(key, value ?? string.Empty, PluginPath(pluginInternalName, scope, userIdentifier));
			}

			public bool GetBool(string pluginInternalName, Yggdrasil.Enumerations.PluginSettingScope scope, string key, bool defaultValue, string userIdentifier)
			{
				return SELECT(key, defaultValue, PluginPath(pluginInternalName, scope, userIdentifier));
			}

			public void SetBool(string pluginInternalName, Yggdrasil.Enumerations.PluginSettingScope scope, string key, bool value, string userIdentifier)
			{
				WRITE(key, value, PluginPath(pluginInternalName, scope, userIdentifier));
			}

			public int GetInt(string pluginInternalName, Yggdrasil.Enumerations.PluginSettingScope scope, string key, int defaultValue, string userIdentifier)
			{
				return SELECT(key, defaultValue, PluginPath(pluginInternalName, scope, userIdentifier));
			}

			public void SetInt(string pluginInternalName, Yggdrasil.Enumerations.PluginSettingScope scope, string key, int value, string userIdentifier)
			{
				WRITE(key, value, PluginPath(pluginInternalName, scope, userIdentifier));
			}
		}

		static SettingsManager()
		{
			Yggdrasil.PluginSettings.Store = new PluginSettingsStore();
		}

		public static readonly SettingsProxy Proxy = new SettingsProxy();

		public class SettingsProxy : INotifyPropertyChanged
		{
			public event PropertyChangedEventHandler PropertyChanged;

			internal void Notify(string n) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));

			private static readonly Dictionary<string, PropertyInfo> _props = new Dictionary<string, PropertyInfo>();

			static SettingsProxy()
			{
				foreach (var p in typeof(SettingsManager).GetProperties(BindingFlags.Public | BindingFlags.Static))
					_props[p.Name] = p;
			}

			public object this[string key]
			{
				get => _props.TryGetValue(key, out var p) ? p.GetValue(null) : null;
				set
				{
					if (!_props.TryGetValue(key, out var p))
						return;
					try
					{
						var converted = Convert.ChangeType(value, p.PropertyType);
						p.SetValue(null, converted);
						Notify(key);
					}
					catch { }
				}
			}
		}
	}
}
