/*==========================================================*/
// Yggdrasil API copyright © OmegaAOL 2026.
/*==========================================================*/
// License: https://opensource.org/license/mit
// SPDX-License-Identifier: MIT
/*==========================================================*/

using Yggdrasil.Enumerations;

namespace Yggdrasil
{
	/// <summary>
	/// Provides plugin setting persistence through a host-supplied store.
	/// </summary>
	public static class PluginSettings
	{
		public static IPluginSettingsStore Store { get; set; }

		public static string GetString(ICore plugin, string key, string defaultValue = "", PluginSettingScope scope = PluginSettingScope.Global, string userIdentifier = null)
		{
			if (Store == null || plugin == null || string.IsNullOrEmpty(key))
				return defaultValue;
			return Store.GetString(plugin.InternalName, scope, key, defaultValue, userIdentifier);
		}

		public static void SetString(ICore plugin, string key, string value, PluginSettingScope scope = PluginSettingScope.Global, string userIdentifier = null)
		{
			if (Store == null || plugin == null || string.IsNullOrEmpty(key))
				return;
			Store.SetString(plugin.InternalName, scope, key, value ?? string.Empty, userIdentifier);
		}

		public static bool GetBool(ICore plugin, string key, bool defaultValue = false, PluginSettingScope scope = PluginSettingScope.Global, string userIdentifier = null)
		{
			if (Store == null || plugin == null || string.IsNullOrEmpty(key))
				return defaultValue;
			return Store.GetBool(plugin.InternalName, scope, key, defaultValue, userIdentifier);
		}

		public static void SetBool(ICore plugin, string key, bool value, PluginSettingScope scope = PluginSettingScope.Global, string userIdentifier = null)
		{
			if (Store == null || plugin == null || string.IsNullOrEmpty(key))
				return;
			Store.SetBool(plugin.InternalName, scope, key, value, userIdentifier);
		}

		public static int GetInt(ICore plugin, string key, int defaultValue = 0, PluginSettingScope scope = PluginSettingScope.Global, string userIdentifier = null)
		{
			if (Store == null || plugin == null || string.IsNullOrEmpty(key))
				return defaultValue;
			return Store.GetInt(plugin.InternalName, scope, key, defaultValue, userIdentifier);
		}

		public static void SetInt(ICore plugin, string key, int value, PluginSettingScope scope = PluginSettingScope.Global, string userIdentifier = null)
		{
			if (Store == null || plugin == null || string.IsNullOrEmpty(key))
				return;
			Store.SetInt(plugin.InternalName, scope, key, value, userIdentifier);
		}
	}

	/// <summary>
	/// Host-implemented storage for plugin settings.
	/// </summary>
	public interface IPluginSettingsStore
	{
		string GetString(string pluginInternalName, PluginSettingScope scope, string key, string defaultValue, string userIdentifier);
		void SetString(string pluginInternalName, PluginSettingScope scope, string key, string value, string userIdentifier);
		bool GetBool(string pluginInternalName, PluginSettingScope scope, string key, bool defaultValue, string userIdentifier);
		void SetBool(string pluginInternalName, PluginSettingScope scope, string key, bool value, string userIdentifier);
		int GetInt(string pluginInternalName, PluginSettingScope scope, string key, int defaultValue, string userIdentifier);
		void SetInt(string pluginInternalName, PluginSettingScope scope, string key, int value, string userIdentifier);
	}
}
