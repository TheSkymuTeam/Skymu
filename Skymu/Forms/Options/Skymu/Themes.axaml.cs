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
using System;
using Avalonia.Interactivity;
using Avalonia.Media;
using Skymu.Crossplatform;
using Skymu.Managers.Settings;

namespace Skymu.Forms.OptionPages.Skymu
{
    public partial class Themes : UserControl
    {
        // don't write settings while the lists sync on load! It opens the restart prompt
        private bool _syncing;

        public Themes()
        {
            InitializeComponent();

            _syncing = true;
            try
            {
                EraList.ItemsSource = new[]
                {
                    new EraItem("Skype4", "Skype 4", "Skymu Team"),
                    new EraItem("Skype5", "Skype 5", "Skymu Team"),
                    new EraItem("Skype6", "Skype 6", "Skymu Team"),
                    new EraItem("Skype7", "Skype 7", "Skymu Team"),
                };

                EraList.SelectedValue = SettingsManager.Skin;
                ColorList.SelectedValue = SettingsManager.Theme;
            }
            finally
            {
                _syncing = false;
            }

                BtnViewList.IsChecked = true;

            SetView(list: true);
        }


        private void ShowDropdownView(object sender, RoutedEventArgs e) => SetView(list: false);

        private void ShowListView(object sender, RoutedEventArgs e) => SetView(list: true);

        // toggles both sections
        private void SetView(bool list)
        {
            EraDropdownPanel.IsVisible = !list;
            EraListPanel.IsVisible = list;
            ColorDropdownPanel.IsVisible = !list;
            ColorListPanel.IsVisible = list;
        }

        private void EraList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_syncing)
                return;
            if (EraList.SelectedItem is EraItem item && item.Id != SettingsManager.Skin)
                SettingsManager.Skin = item.Id;
        }

        private void ColorList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_syncing)
                return;
            if (ColorList.SelectedValue is string key && key != SettingsManager.Theme)
                SettingsManager.Theme = key;
        }

        public sealed class EraItem
        {
            public EraItem(string id, string name, string author)
            {
                Id = id;
                Name = name;
                Author = author;
            }

            public string Id { get; }
            public string Name { get; }
            public string Author { get; }
        }
    }
}
