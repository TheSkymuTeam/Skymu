/*========================================================== */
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
using Avalonia.Interactivity;
using Avalonia.Layout;
using Skymu.ViewModels;
using System;
using System.Linq;
using System.Runtime.InteropServices;
using Yggdrasil.Models;

namespace Skymu.Forms
{
    public partial class Profile : Window
    {
        private const double ParamColumnWidth = 104;

        #region Tool window style
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_APPWINDOW = 0x00040000;
        private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOZORDER = 0x0004,
                           SWP_NOACTIVATE = 0x0010, SWP_FRAMECHANGED = 0x0020;

        [DllImport("user32.dll")] private static extern int GetWindowLongW(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] private static extern int SetWindowLongW(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(
            IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        private void ApplyToolWindowStyle()
        {
            // Skype showed the profile card as a ToolWindow, which is of course a Windows-specific feature that doesn't
            // exist on other platforms. So we only apply this style on Windows.
            // If we don't do this, the profile card will show up in the taskbar and Alt+Tab list, which is not what we want.
            // However, this is unavoidable on platforms like Linux and macOS. 
            if (!OperatingSystem.IsWindows()) return;

            var hwnd = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
            if (hwnd == IntPtr.Zero) return;

            int ex = GetWindowLongW(hwnd, GWL_EXSTYLE);
            ex = (ex | WS_EX_TOOLWINDOW) & ~WS_EX_APPWINDOW;
            SetWindowLongW(hwnd, GWL_EXSTYLE, ex);

            SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
        }
        #endregion

        public string DisplayName { get; }

        public Conversation Conversation { get; }

        public Profile() : this(null) { }

        public Profile(Conversation conversation)
        {
            Conversation = conversation;
            DisplayName = conversation?.DisplayName ?? string.Empty;
            DataContext = this;
            InitializeComponent();

            Opened += (_, _) => ApplyToolWindowStyle();

            closeButton.Click += (_, _) => Close();

            Title = Universal.Lang.Format("sF_USERINFO_PROFILE_FOR_2", DisplayName);

            try
            {
                if (closeButton != null)
                    closeButton.Content = Universal.Lang["sZAPBUTTON_CLOSE"];
            }
            catch
            {
            }

            PopulateInfoRows(conversation);
        }

        private void PopulateInfoRows(Conversation conversation)
        {
            if (conversation == null)
                return;

            avatarImage.Source = Skymu.Helpers.ImageHelper.GenerateFromArray(conversation.Avatar);

            if (conversation is DirectMessage dm)
            {
                Title = Universal.Lang.Format("sF_USERINFO_PROFILE_FOR_2", dm.Partner?.Username ?? DisplayName);
                statusIcon.DefaultIndex = dm.Partner != null
                    ? MainViewModel.GetIntFromStatus(dm.Partner.ConnectionStatus)
                    : 0;
                PopulateDirectMessageRows(dm);
            }
            else if (conversation is Group group)
            {
                statusIcon.DefaultIndex = 21;
                PopulateGroupRows(group);
            }
            else
            {
                if (!string.IsNullOrEmpty(conversation.DisplayName))
                    AddInfoRow(Universal.Lang["sF_USERPROFILE_LB_FULLNAME"], conversation.DisplayName);
            }
        }

        private void PopulateDirectMessageRows(DirectMessage dm)
        {
            User partner = dm.Partner;

            if (partner == null)
            {
                if (!string.IsNullOrEmpty(dm.DisplayName))
                    AddInfoRow(Universal.Lang["sF_USERPROFILE_LB_FULLNAME"], dm.DisplayName);
                return;
            }

            if (!string.IsNullOrEmpty(partner.DisplayName))
                AddInfoRow(Universal.Lang["sF_USERPROFILE_LB_FULLNAME"], partner.DisplayName);

            if (!string.IsNullOrEmpty(partner.Username))
                AddInfoRow(Universal.Lang["sF_USERENTRY_LABEL_USERNAME"], partner.Username);
        }

        private void PopulateGroupRows(Group group)
        {
            if (!string.IsNullOrEmpty(group.DisplayName))
                AddInfoRow(Universal.Lang["sF_USERPROFILE_LB_FULLNAME"], group.DisplayName);

            var members = group.Members ?? Array.Empty<User>();
            foreach (User member in members.Where(m => m != null))
            {
                string memberName = member.DisplayName ?? member.Username ?? string.Empty;
                string memberValue = !string.IsNullOrEmpty(member.Username) ? member.Username : string.Empty;
                AddInfoRow(memberName, memberValue);
            }
        }

        private void AddInfoRow(string paramName, string content)
        {
            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions
                {
                    new ColumnDefinition(new GridLength(ParamColumnWidth)),
                    new ColumnDefinition(GridLength.Star)
                },
                HorizontalAlignment = HorizontalAlignment.Stretch
            };

            var name = new TextBlock { Text = paramName };
            name.Classes.Add("paramName");
            Grid.SetColumn(name, 0);

            var value = new TextBlock
            {
                Text = content,
                TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis
            };
            value.Classes.Add("paramContent");
            Grid.SetColumn(value, 1);

            row.Children.Add(name);
            row.Children.Add(value);
            infoPanel.Children.Add(row);
        }
    }
}