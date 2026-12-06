/*==========================================================*/
// Copyright c The Skymu Team and other contributors.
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

using Avalonia.Controls;
using Avalonia.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using Yggdrasil.Models;

namespace Skymu.Controls
{
    public partial class MentionMenu : UserControl
    {
        private ListBox _listBox;

        public event EventHandler<User> UserChosen;

        public MentionMenu()
        {
            InitializeComponent();
            _listBox = this.FindControl<ListBox>("ItemsListBox");
            if (_listBox != null)
            {
                _listBox.AddHandler(InputElement.TappedEvent, OnItemTapped, Avalonia.Interactivity.RoutingStrategies.Bubble, true);
            }
        }

        public int SelectedIndex
        {
            get => _listBox?.SelectedIndex ?? -1;
            set
            {
                if (_listBox == null)
                    return;
                _listBox.SelectedIndex = value;
            }
        }

        public User SelectedUser => (_listBox?.SelectedItem as MentionEntry)?.User;

        public int Count => (_listBox?.ItemCount) ?? 0;

        public void SetItems(IEnumerable<User> users)
        {
            if (_listBox == null)
                return;

            var list = users?.Where(u => u != null).ToList() ?? new List<User>();
            var counts = list
                .GroupBy(u => u.DisplayName ?? string.Empty)
                .ToDictionary(g => g.Key, g => g.Count());

            var entries = list.Select(u =>
            {
                string displayName = u.DisplayName ?? string.Empty;
                bool duplicate = counts.TryGetValue(displayName, out int count) && count >= 2;
                string label = duplicate && !string.IsNullOrEmpty(u.Username)
                    ? displayName + " (" + u.Username + ")"
                    : displayName;
                return new MentionEntry(u, label);
            }).ToList();

            _listBox.ItemsSource = entries;
        }

        public void MoveSelection(int delta)
        {
            if (_listBox == null || _listBox.ItemCount == 0)
                return;

            int count = _listBox.ItemCount;
            int current = _listBox.SelectedIndex;
            int next = current + delta;
            if (next < 0)
                next = count - 1;
            else if (next >= count)
                next = 0;

            _listBox.SelectedIndex = next;
        }

        public void SelectTop()
        {
            if (_listBox != null && _listBox.ItemCount > 0)
                _listBox.SelectedIndex = 0;
        }

        public void ChooseSelected()
        {
            User user = SelectedUser;
            if (user != null)
                UserChosen?.Invoke(this, user);
        }

        private void OnItemTapped(object sender, TappedEventArgs e)
        {
            ChooseSelected();
        }

        public class MentionEntry
        {
            public User User { get; }
            public string Label { get; }

            public MentionEntry(User user, string label)
            {
                User = user;
                Label = label;
            }
        }
    }
}
