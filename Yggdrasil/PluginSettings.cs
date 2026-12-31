/*==========================================================*/
// Yggdrasil API copyright © OmegaAOL 2026.
/*==========================================================*/
// License: https://opensource.org/license/mit
// SPDX-License-Identifier: MIT
/*==========================================================*/

using Yggdrasil.Enumerations;

namespace Yggdrasil
{
	// Why isn't this in Models? Well, it's not really a model...
	/// <summary>
	/// Allows plugins to save and read settings using a store managed by the client, this 
	/// helps abstraction on multiple platforms instead of having the plugin reach implement
	/// crossplatform support for reading and writing files to disk.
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
}
