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
using Skymu.Managers.Settings;

namespace Skymu.Forms.OptionPages.Skymu
{
    public partial class LookAndFeel : UserControl
    {
        public LookAndFeel()
        {
            InitializeComponent();
            LoadVisualSettings();
        }

        private void LoadVisualSettings()
        {
            StaticSidebarTabsRadio.IsChecked = !SettingsManager.DynamicSidebarTabs;
            DynamicSidebarTabsRadio.IsChecked = SettingsManager.DynamicSidebarTabs;
        }

        private void StaticSidebarTabsRadio_Checked(object sender, RoutedEventArgs e) =>
            SettingsManager.DynamicSidebarTabs = false;

        private void DynamicSidebarTabsRadio_Checked(object sender, RoutedEventArgs e) =>
            SettingsManager.DynamicSidebarTabs = true;
    }
}
