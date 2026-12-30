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
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Skymu.Managers.Settings;
using System;
using System.IO;

namespace Skymu.Forms.OptionPages.Advanced
{
    public partial class Debug : UserControl
    {
        public Debug()
        {
            InitializeComponent();
        }

        private void OPEN_PR_URL(object sender, RoutedEventArgs e) => Universal.OpenURL(Universal.GITHUB_PULLS_URL);

        private async void PluginPathBrowseClick(object sender, RoutedEventArgs e)
        {
            var startPath = Path.GetDirectoryName(
                Path.GetFullPath(Environment.GetCommandLineArgs()[0]));

            var startFolder = await TopLevel.GetTopLevel(this).StorageProvider.TryGetFolderFromPathAsync(startPath);

            var folders = await TopLevel.GetTopLevel(this).StorageProvider.OpenFolderPickerAsync(
                new FolderPickerOpenOptions
                {
                    Title = "Select the plugin folder",
                    AllowMultiple = false,
                    SuggestedStartLocation = startFolder
                });
                
            if (folders.Count > 0)
            {
                SettingsManager.CustomPluginPath = folders[0].Path.LocalPath;
                PluginPathBox.Text = SettingsManager.CustomPluginPath;
            }
        }
    }
}