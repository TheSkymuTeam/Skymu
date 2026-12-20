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

// The Themer is a theme manager that loads and applies themes to the application at runtime.
// It supports both Avalonia XAML themes (.axaml) and SeanKype theme format (.sk).
// Avalonia XAML themes can contain RDicts and control themes, control themes are cool because
// they let you theme all the controls in the app, not just the colors.

// SeanKype themes on the other hand are an old simple text format that only supports colors
// and gradients, but they are easier to edit and can be used to quickly change the look of
// the app without needing to know XAML.

// -omega

/*
    SeanKype theme format (.sk) summary
    -----------------------------------
    - Plain text, one entry per line: Key := Value
    - Lines starting with ' are comments; blank lines are ignored.
    - Metadata keys: Theme_Name, Description, Author, Version, IsDarkTheme
    - Color values: RRGGBB or AARRGGBB (with or without #)
    - Gradients: LinearGradient(offset:#AARRGGBB, offset:#RRGGBB, ...)
      Stops are rendered top-to-bottom (StartPoint 0%,0% EndPoint 0%,100%).
    - References: @DynamicResource(Key) or @StaticResource(Key)
      (resolved against values defined in the same theme file)
*/

using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using Skymu.Preferences;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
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

            foreach (string file in Directory.GetFiles(
                dir, "*.sk", SearchOption.TopDirectoryOnly))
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

            if (IsSkTheme(absolutePath))
            {
                loadedTheme = LoadSkTheme(absolutePath);
            }
            else
            {
                // Load the AXAML file.
                using (var stream = File.OpenRead(absolutePath))
                {
                    loadedTheme = AvaloniaRuntimeXamlLoader.Load(
                        stream,
                        typeof(Universal).Assembly);
                }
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

        private static bool IsSkTheme(string path)
        {
            return string.Equals(Path.GetExtension(path), ".sk", StringComparison.OrdinalIgnoreCase);
        }

        private static (string name, bool isDarkTheme) ReadThemeInfo(string path)
        {
            if (IsSkTheme(path))
                return ReadSkThemeInfo(path);

            string name = null;
            bool isDarkTheme = false;

            try
            {
                using (var reader = XmlReader.Create(path))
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
                    $"[THEME-MANAGER] Failed to read {path}: {ex.Message}");

                throw;
            }

            return (name, isDarkTheme);
        }

        private static (string name, bool isDarkTheme) ReadSkThemeInfo(string path)
        {
            string name = null;
            bool isDarkTheme = false;

            try
            {
                foreach (string rawLine in File.ReadAllLines(path))
                {
                    string line = rawLine.Trim();
                    if (line.Length == 0 || line.StartsWith("'"))
                        continue;

                    if (!TryParseSkEntry(line, out string key, out string value))
                        continue;

                    if (string.Equals(key, "Theme_Name", StringComparison.OrdinalIgnoreCase))
                        name = value;
                    else if (string.Equals(key, "IsDarkTheme", StringComparison.OrdinalIgnoreCase))
                        bool.TryParse(value, out isDarkTheme);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(
                    $"[THEME-MANAGER] Failed to read {path}: {ex.Message}");

                throw;
            }

            return (name, isDarkTheme);
        }

        private static ResourceDictionary LoadSkTheme(string path)
        {
            var dict = new ResourceDictionary();

            foreach (string rawLine in File.ReadAllLines(path))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("'"))
                    continue;

                if (!TryParseSkEntry(line, out string key, out string value))
                    continue;

                if (IsSkMetadataKey(key))
                {
                    if (string.Equals(key, "Theme_Name", StringComparison.OrdinalIgnoreCase))
                        dict["Theme.Name"] = value;
                    else if (string.Equals(key, "IsDarkTheme", StringComparison.OrdinalIgnoreCase) && bool.TryParse(value, out bool isDark))
                        dict["Theme.IsDarkTheme"] = isDark;
                    else if (string.Equals(key, "Description", StringComparison.OrdinalIgnoreCase))
                        dict["Theme.Description"] = value;
                    else if (string.Equals(key, "Author", StringComparison.OrdinalIgnoreCase))
                        dict["Theme.Author"] = value;
                    else if (string.Equals(key, "Version", StringComparison.OrdinalIgnoreCase))
                        dict["Theme.Version"] = value;
                    continue;
                }

                object resourceValue = ParseSkValue(key, value, dict);
                if (resourceValue != null)
                    dict[key] = resourceValue;
            }

            return dict;
        }

        private static bool TryParseSkEntry(string line, out string key, out string value)
        {
            key = null;
            value = null;

            int separatorIndex = line.IndexOf(":=", StringComparison.Ordinal);
            if (separatorIndex < 0)
                return false;

            key = line.Substring(0, separatorIndex).Trim();
            value = line.Substring(separatorIndex + 2).Trim();
            return key.Length > 0;
        }

        private static bool IsSkMetadataKey(string key)
        {
            return string.Equals(key, "Theme_Name", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Description", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Author", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Version", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "IsDarkTheme", StringComparison.OrdinalIgnoreCase);
        }

        private static object ParseSkValue(string key, string value, ResourceDictionary dict)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            if (TryParseSkReference(value, out string referenceKind, out string referenceKey))
            {
                if (!dict.TryGetValue(referenceKey, out object referenced))
                    return null;

                if (referenced is Color color)
                {
                    if (IsColorResource(key))
                        return color;

                    return new SolidColorBrush(color);
                }

                return referenced;
            }

            if (value.StartsWith("LinearGradient(", StringComparison.OrdinalIgnoreCase) && value.EndsWith(")"))
                return ParseSkLinearGradient(value);

            if (TryParseSkColor(value, out Color parsedColor))
            {
                if (IsColorResource(key))
                    return parsedColor;

                return new SolidColorBrush(parsedColor);
            }

            return value;
        }

        private static bool TryParseSkReference(string value, out string kind, out string key)
        {
            kind = null;
            key = null;

            if (TryParseWrappedValue(value, "@DynamicResource(", out key))
            {
                kind = "DynamicResource";
                return true;
            }

            if (TryParseWrappedValue(value, "@StaticResource(", out key))
            {
                kind = "StaticResource";
                return true;
            }

            return false;
        }

        private static bool TryParseWrappedValue(string value, string prefix, out string inner)
        {
            inner = null;
            if (!value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || !value.EndsWith(")"))
                return false;

            inner = value.Substring(prefix.Length, value.Length - prefix.Length - 1).Trim();
            return inner.Length > 0;
        }

        private static IBrush ParseSkLinearGradient(string value)
        {
            string inner = value.Substring("LinearGradient(".Length, value.Length - "LinearGradient(".Length - 1);
            string[] parts = inner.Split(',');

            var brush = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative)
            };

            foreach (string part in parts)
            {
                string stopText = part.Trim();
                int colonIndex = stopText.IndexOf(':');
                if (colonIndex < 0)
                    continue;

                string offsetText = stopText.Substring(0, colonIndex).Trim();
                string colorText = stopText.Substring(colonIndex + 1).Trim();

                if (!double.TryParse(offsetText, NumberStyles.Float, CultureInfo.InvariantCulture, out double offset))
                    continue;

                if (!TryParseSkColor(colorText, out Color color))
                    continue;

                brush.GradientStops.Add(new GradientStop(color, offset));
            }

            return brush;
        }

        private static bool TryParseSkColor(string value, out Color color)
        {
            color = default;

            string hex = value.Trim();
            if (hex.StartsWith("#"))
                hex = hex.Substring(1);

            if (hex.Length != 6 && hex.Length != 8)
                return false;

            for (int i = 0; i < hex.Length; i++)
            {
                if (!Uri.IsHexDigit(hex[i]))
                    return false;
            }

            try
            {
                if (hex.Length == 6)
                    color = Color.Parse("#FF" + hex);
                else
                    color = Color.Parse("#" + hex);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool IsColorResource(string key)
        {
            return key.EndsWith("Color", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Avatar.Shadow", StringComparison.OrdinalIgnoreCase)
                || key.EndsWith(".Glow", StringComparison.OrdinalIgnoreCase);
        }
    }
}
