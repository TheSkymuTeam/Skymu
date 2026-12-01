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
using System;
using Avalonia.Interactivity;
using Avalonia.Media;
using Skymu.Crossplatform;
using Skymu.Preferences;

namespace Skymu.Forms.OptionPages.SkymuPages
{
    public partial class ThemesPacks : UserControl
    {
        // don't write settings while the lists sync on load! It opens the restart prompt
        private bool _syncing;

        public ThemesPacks()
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
                    new EraItem("Skype7", "Skype 7 (experimental)", "Skymu Team"),
                };

                EraList.SelectedValue = Settings.Theme;
                ColorList.SelectedValue = Settings.Colorway;
            }
            finally
            {
                _syncing = false;
            }

            if (OperatingSystem.IsWindows())
                AddNativeViewToolbar();
            else
                // non-Windows: radios
                BtnViewList.IsChecked = true;

            SetView(list: true);
        }

        // native toolbar instead of radios
        private void AddNativeViewToolbar()
        {
            BtnViewDropdown.IsVisible = false;
            BtnViewList.IsVisible = false;

            // 1 = dropdown, 2 = list
            var toolbar = new NativeToolbar(new[] { 1, 2 })
            {
                Width = 48,
                Height = 24,
            };
            toolbar.ButtonClicked += id => SetView(list: id == 2);
            toolbar.CheckButton(2);
            ViewToggleHost.Children.Add(toolbar);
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
            if (EraList.SelectedItem is EraItem item && item.Id != Settings.Theme)
                Settings.Theme = item.Id;
        }

        private void ColorList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_syncing)
                return;
            if (ColorList.SelectedValue is string key && key != Settings.Colorway)
                Settings.Colorway = key;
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
