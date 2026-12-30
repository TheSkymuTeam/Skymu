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
    - Gradients: Gradient(color:offset, color:offset, ..., [startXxstartY], [endXxendY], [Absolute|Relative])
      Default points: top-to-bottom (0x0 to 0%x100%, Relative).
      Example: Gradient(FFFFFF:0, D9E8F0:1, 0x0, 0x37, Absolute)
    - References: @DynamicResource(Key) or @StaticResource(Key)
      (resolved against values defined in the same theme file)
*/

using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using Skymu.Managers.Settings;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Xml;

namespace Skymu.Managers.Themes
{
    public static class ThemeManager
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

            SettingsManager.Proxy.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(SettingsManager.Theme))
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
                string themeName = SettingsManager.Theme;

                if (!string.IsNullOrEmpty(themeName) &&
                    _themeList.TryGetValue(themeName, out string path))
                {
                    LoadFromPath(path);
                    return;
                }

                if (_themeList.TryGetValue(FallbackTheme, out string fallbackPath))
                {
                    Trace.WriteLine(
                        $"[THEME-MANAGER] Falling back to '{FallbackTheme}'");

                    LoadFromPath(fallbackPath);
                    SettingsManager.Theme = FallbackTheme;
                    return;
                }

                foreach (var kv in _themeList)
                {
                    Trace.WriteLine(
                        $"[THEME-MANAGER] '{FallbackTheme}' not found, loading first available: '{kv.Key}'");

                    LoadFromPath(kv.Value);
                    SettingsManager.Theme = kv.Key;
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

            Trace.WriteLine($"[THEME-MANAGER] Loaded: {absolutePath}");
            Trace.WriteLine($"[THEME-MANAGER] Theme: {(information.Item2 ? "Dark" : "Light")}");
            Trace.WriteLine($"[THEME-MANAGER] Root type: {loadedTheme.GetType().Name}");
            Trace.WriteLine($"[THEME-MANAGER] MergedDictionaries count: {appResources.MergedDictionaries.Count}");
            Trace.WriteLine($"[THEME-MANAGER] Application styles count: {appStyles.Count}");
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
                Trace.WriteLine(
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
                Trace.WriteLine(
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

            if (value.StartsWith("Gradient(", StringComparison.OrdinalIgnoreCase) && value.EndsWith(")"))
                return ParseSkLinearGradient(value, "Gradient(");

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

        private static IBrush ParseSkLinearGradient(string value, string prefix)
        {
            string inner = value.Substring(prefix.Length, value.Length - prefix.Length - 1);
            string[] parts = inner.Split(',');

            var startPoint = new RelativePoint(0, 0, RelativeUnit.Relative);
            var endPoint = new RelativePoint(0, 1, RelativeUnit.Relative);
            RelativeUnit? pointUnit = null;
            var stops = new List<GradientStop>();
            var points = new List<RelativePoint>();

            foreach (string part in parts)
            {
                string token = part.Trim();
                if (token.Length == 0)
                    continue;

                if (TryParseSkPointUnitSetting(token, out RelativeUnit parsedUnit))
                {
                    pointUnit = parsedUnit;
                    continue;
                }

                if (TryParseSkPoint(token, pointUnit ?? RelativeUnit.Relative, out RelativePoint parsedPoint))
                {
                    points.Add(parsedPoint);
                    continue;
                }

                if (TryParseSkGradientStop(token, out GradientStop stop))
                {
                    stops.Add(stop);
                    continue;
                }
            }

            if (pointUnit.HasValue)
            {
                for (int i = 0; i < points.Count; i++)
                    points[i] = new RelativePoint(points[i].Point, pointUnit.Value);
            }

            if (points.Count > 0)
                startPoint = new RelativePoint(points[0].Point, pointUnit ?? points[0].Unit);
            if (points.Count > 1)
                endPoint = new RelativePoint(points[1].Point, pointUnit ?? points[1].Unit);

            var brush = new LinearGradientBrush
            {
                StartPoint = startPoint,
                EndPoint = endPoint
            };

            foreach (GradientStop stop in stops)
                brush.GradientStops.Add(stop);

            return brush;
        }

        private static bool TryParseSkPointUnitSetting(string token, out RelativeUnit unit)
        {
            unit = RelativeUnit.Relative;

            if (string.Equals(token, "Absolute", StringComparison.OrdinalIgnoreCase))
            {
                unit = RelativeUnit.Absolute;
                return true;
            }

            if (string.Equals(token, "Relative", StringComparison.OrdinalIgnoreCase))
            {
                unit = RelativeUnit.Relative;
                return true;
            }

            return false;
        }

        private static bool TryParseSkPoint(string value, RelativeUnit unit, out RelativePoint point)
        {
            point = default;

            int separatorIndex = value.IndexOf('x');
            if (separatorIndex < 0)
                separatorIndex = value.IndexOf('X');
            if (separatorIndex < 0)
                return false;

            string xText = value.Substring(0, separatorIndex).Trim();
            string yText = value.Substring(separatorIndex + 1).Trim();

            if (xText.Length == 0 || yText.Length == 0)
                return false;

            bool relativeX = xText.EndsWith("%");
            bool relativeY = yText.EndsWith("%");
            if (relativeX) xText = xText.Substring(0, xText.Length - 1);
            if (relativeY) yText = yText.Substring(0, yText.Length - 1);

            if (!double.TryParse(xText, NumberStyles.Float, CultureInfo.InvariantCulture, out double x))
                return false;
            if (!double.TryParse(yText, NumberStyles.Float, CultureInfo.InvariantCulture, out double y))
                return false;

            if (relativeX || relativeY)
                unit = RelativeUnit.Relative;

            if (unit == RelativeUnit.Relative)
            {
                if (relativeX) x /= 100.0;
                if (relativeY) y /= 100.0;
            }

            point = new RelativePoint(x, y, unit);
            return true;
        }

        private static bool TryParseSkGradientStop(string token, out GradientStop stop)
        {
            stop = default;

            int colonIndex = token.IndexOf(':');
            if (colonIndex < 0)
                return false;

            string left = token.Substring(0, colonIndex).Trim();
            string right = token.Substring(colonIndex + 1).Trim();

            string colorText;
            string offsetText;

            if (TryParseSkColor(left, out _))
            {
                colorText = left;
                offsetText = right;
            }
            else if (TryParseSkColor(right, out _))
            {
                colorText = right;
                offsetText = left;
            }
            else
            {
                return false;
            }

            if (!double.TryParse(offsetText, NumberStyles.Float, CultureInfo.InvariantCulture, out double offset))
                return false;

            if (!TryParseSkColor(colorText, out Color color))
                return false;

            stop = new GradientStop(color, offset);
            return true;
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
