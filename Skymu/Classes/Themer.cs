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
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Skymu.Preferences;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Xml;

namespace Skymu.Theming
{
    public static class Themer
    {
        private static ResourceDictionary _currentTheme;
        private static Styles _currentStyles;

        private const string FallbackTheme = "Default";
        private static bool _loading = false;

        private static readonly Dictionary<string, string> _themeList =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static List<KeyValuePair<string, string>> Themes =>
            new List<KeyValuePair<string, string>>(_themeList);

        public static bool Scan()
        {
            string dir = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "Themes");

            if (!Directory.Exists(dir))
                return false;

            _themeList.Clear();

            foreach (string file in Directory.GetFiles(
                dir, "*.axaml", SearchOption.TopDirectoryOnly))
            {
                (string, bool) information = ReadThemeInfo(file);

                if (!string.IsNullOrWhiteSpace(information.Item1))
                    _themeList[information.Item1] = file;
            }

            Settings.Default.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(Settings.Theme))
                    LoadFromSettings();
            };

            return _themeList.Count > 0;
        }

        public static void LoadFromSettings()
        {
            if (_loading)
                return;

            _loading = true;

            try
            {
                string themeName = Settings.Theme;

                if (!string.IsNullOrEmpty(themeName) &&
                    _themeList.TryGetValue(themeName, out string path))
                {
                    LoadFromPath(path);
                    return;
                }

                if (_themeList.TryGetValue(FallbackTheme, out string fallbackPath))
                {
                    Debug.WriteLine(
                        $"[THEME-MANAGER] Falling back to '{FallbackTheme}'");

                    LoadFromPath(fallbackPath);
                    Settings.Theme = FallbackTheme;
                    return;
                }

                foreach (var kv in _themeList)
                {
                    Debug.WriteLine(
                        $"[THEME-MANAGER] '{FallbackTheme}' not found, loading first available: '{kv.Key}'");

                    LoadFromPath(kv.Value);
                    Settings.Theme = kv.Key;
                    return;
                }

                Universal.ExceptionHandler(
                    new InvalidOperationException("No themes available to load."));
            }
            finally
            {
                _loading = false;
            }
        }

        public static void Load(string theme_name)
        {
            if (_themeList.TryGetValue(theme_name, out string path))
            {
                LoadFromPath(path);
            }
            else
            {
                Universal.ExceptionHandler(
                    new FileNotFoundException(
                        $"Theme '{theme_name}' not found. Did you call Scan() first?"));
            }
        }

        private static void LoadFromPath(string absolutePath)
        {
            object loadedTheme;

            // Load the AXAML file.
            using (var stream = File.OpenRead(absolutePath))
            {
                loadedTheme = AvaloniaRuntimeXamlLoader.Load(
                    stream,
                    typeof(Universal).Assembly);
            }

            ResourceDictionary newTheme = null;
            Styles newStyles = null;

            // Determine the root type.
            if (loadedTheme is ResourceDictionary)
            {
                // Legacy resource-only theme.
                newTheme = (ResourceDictionary)loadedTheme;
            }
            else if (loadedTheme is Styles)
            {
                // Full theme containing styles and resources.
                newStyles = (Styles)loadedTheme;
            }
            else
            {
                throw new InvalidOperationException(
                    $"Unsupported theme root type: {loadedTheme.GetType().FullName}");
            }

            // Read theme metadata.
            (string, bool) information = ReadThemeInfo(absolutePath);

            var appResources = Application.Current.Resources;
            var appStyles = Application.Current.Styles;

            // Remove the previous theme.
            if (_currentTheme != null)
                appResources.MergedDictionaries.Remove(_currentTheme);

            if (_currentStyles != null)
                appStyles.Remove(_currentStyles);

            // Apply the theme variant.
            Universal.IsDarkTheme = information.Item2;

            Application.Current.RequestedThemeVariant =
                Universal.IsDarkTheme
                    ? ThemeVariant.Dark
                    : ThemeVariant.Light;

            // Apply resources.
            if (newTheme != null)
                appResources.MergedDictionaries.Add(newTheme);

            // Apply styles and their associated resources.
            if (newStyles != null)
                appStyles.Add(newStyles);

            // Store the active theme.
            _currentTheme = newTheme;
            _currentStyles = newStyles;

            Debug.WriteLine($"[THEME-MANAGER] Loaded: {absolutePath}");
            Debug.WriteLine($"[THEME-MANAGER] Theme: {(information.Item2 ? "Dark" : "Light")}");
            Debug.WriteLine($"[THEME-MANAGER] Root type: {loadedTheme.GetType().Name}");
            Debug.WriteLine($"[THEME-MANAGER] MergedDictionaries count: {appResources.MergedDictionaries.Count}");
            Debug.WriteLine($"[THEME-MANAGER] Application styles count: {appStyles.Count}");
        }

        private static (string name, bool isDarkTheme) ReadThemeInfo(string xamlPath)
        {
            string name = null;
            bool isDarkTheme = false;

            try
            {
                using (var reader = XmlReader.Create(xamlPath))
                {
                    while (reader.Read())
                    {
                        if (reader.NodeType == XmlNodeType.Element &&
                            reader.LocalName == "String")
                        {
                            string key = reader.GetAttribute(
                                "Key",
                                "http://schemas.microsoft.com/winfx/2006/xaml");

                            if (key == "Theme.Name")
                                name = reader.ReadElementContentAsString();
                        }
                        else if (reader.NodeType == XmlNodeType.Element &&
                                 reader.LocalName == "Boolean")
                        {
                            string key = reader.GetAttribute(
                                "Key",
                                "http://schemas.microsoft.com/winfx/2006/xaml");

                            if (key == "Theme.IsDarkTheme")
                                isDarkTheme = bool.Parse(
                                    reader.ReadElementContentAsString());
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(
                    $"[THEME-MANAGER] Failed to read {xamlPath}: {ex.Message}");

                throw;
            }

            return (name, isDarkTheme);
        }
    }
}
