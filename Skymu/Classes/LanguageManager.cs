/*==========================================================*/
// Copyright © The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
/*==========================================================*/
// Modification or redistribution of this code is governed
// by the terms set out in the project license agreement.
// If you do not comply with those terms, you may not
// modify or distribute any original code from the project.
/*==========================================================*/
// License: https://skymu.app/legal/license
// SPDX-License-Identifier: AGPL-3.0-or-later
/*==========================================================*/

using Avalonia;
using Avalonia.Controls;
using Skymu.Preferences;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace Skymu
{
    public class LanguageManager : INotifyPropertyChanged
    {
        private readonly Dictionary<string, string> ldict = new Dictionary<string, string>();
        private readonly Dictionary<string, string> llist = new Dictionary<string, string>(
            StringComparer.OrdinalIgnoreCase
        );
        public IReadOnlyDictionary<string, string> Languages => llist;
        private string currentPath;
        public string this[string key]
        {
            get
            {
                if (!ldict.TryGetValue(key, out var value))
                    return key;

                return value.Replace("Skype", Settings.BrandingName).Replace("skype:", $"{Universal.NAME.ToLowerInvariant()}:");
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public LanguageManager()
        {
             if (!DebugConfig.LocalizeDesigner && Design.IsDesignMode) return; // no localization in designer unless overridden

            string lang = Settings.Language ?? "English";
            if (!Scan())
            {
                Debug.WriteLine(
                    "[LanguageManager] No *.lang files in \"Languages\" under: "
                        + AppDomain.CurrentDomain.BaseDirectory);
            }

            /*  omega: we are not doing this yet, it's very hacky, for now use the 5.10 langs as the base

            if (!DesignerProperties.GetIsInDesignMode(new DependencyObject()))
            {
                if (!Load(llist.TryGetValue("English (Skype 7.39)", out var mlpath) ? mlpath : string.Empty))
                {
                    Universal.ExceptionHandler(new Exception("Could not load the Skype 7.39 language. Certain parts might be untranslated."));
                }
            }

            */

            if (!Load(llist.TryGetValue(lang, out var path) ? path : string.Empty))
            {
                Debug.WriteLine("[LanguageManager] Could not load language \"" + lang + "\".");
            }

            Settings.Default.PropertyChanged += Settings_PropertyChanged;
        }

        private void Settings_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Settings.Language))
            {
                LoadFromSettings();
            }
        }

        private void LoadFromSettings()
        {
            string lang = Settings.Language ?? "English";

            if (llist.TryGetValue(lang, out var path))
            {
                Load(path);
            }
        }

        public bool Load(string path)
        {
            if (String.IsNullOrEmpty(path) || !File.Exists(path))
                return false;
            currentPath = path;
            ldict.Clear(); // omega: well it doesn't hurt
            foreach (string line in File.ReadLines(currentPath))
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#"))
                    continue;
                int idx = line.IndexOf('=');
                if (idx > 0)
                {
                    string key = line.Substring(0, idx).Trim();
                    string value = line.Substring(idx + 1).Trim();
                    ldict[key] = value;
                }
            }
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
            return true;
        }

        public bool Scan()
        {
            string directoryPath = ResolveLanguagesDirectory(AppDomain.CurrentDomain.BaseDirectory);

            if (directoryPath == null)
                return false;

            llist.Clear();
            foreach (var file in Directory.GetFiles(directoryPath, "*.lang"))
            {
                string languageName = null;

                foreach (var line in File.ReadLines(file))
                {
                    if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#"))
                        continue;

                    int idx = line.IndexOf('=');
                    if (idx <= 0)
                        continue;

                    string key = line.Substring(0, idx).Trim();

                    if (key.Equals("s_LANGUAGE_NAME", StringComparison.OrdinalIgnoreCase))
                    {
                        languageName = line.Substring(idx + 1).Trim();
                        break;
                    }
                }

                if (!string.IsNullOrWhiteSpace(languageName))
                {
                    llist[languageName] = file;
                }
            }
            return true;
        }

        private static string ResolveLanguagesDirectory(string baseDirectory)
        {
            string exact = Path.Combine(baseDirectory, "Languages");
            if (Directory.Exists(exact))
                return exact;

            string legacy = Path.Combine(baseDirectory, "languages");
            if (Directory.Exists(legacy))
                return legacy;

            if (!Directory.Exists(baseDirectory))
                return null;

            foreach (string directory in Directory.EnumerateDirectories(baseDirectory))
            {
                if (string.Equals(
                    Path.GetFileName(directory),
                    "languages",
                    StringComparison.OrdinalIgnoreCase
                ))
                {
                    return directory;
                }
            }

            return null;
        }

        public string Format(string key, params object[] args)
        {
            if (!ldict.TryGetValue(key, out var value))
                return key;

            value = value.Replace("%%", "%");

            int index = 0;
            value = System.Text.RegularExpressions.Regex.Replace(
                value,
                "%[dsf]",
                _ => "{" + index++ + "}"
            );

            return string.Format(value, args);
        }
    }
}
