/*========================================================== */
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
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Skymu.AvaloniaTools;
using Skymu.Theming;
using Skymu.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Yggdrasil;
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

            Opened += async (_, _) =>
            {
                ApplyToolWindowStyle();
                await LoadRichProfileAsync();
            };

            closeButton.Click += (_, _) => Close();
            chatButton.PointerReleased += ChatButton_Click;
            callButton.PointerReleased += CallButton_Click;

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

        private Conversation ResolveJumpTarget(out bool existsInLists)
        {
            existsInLists = false;
            MainViewModel vm = Universal.ActiveViewModel;
            if (Conversation is DirectMessage dm)
            {
                string id = dm.Identifier;
                string partnerId = dm.Partner?.Identifier;
                Conversation found = vm?.ConversationList?.FirstOrDefault(c => c.Identifier == id)
                    ?? vm?.ContactList?.FirstOrDefault(c => c.Identifier == id);
                if (found == null && !string.IsNullOrEmpty(partnerId))
                {
                    found = vm?.ConversationList?.OfType<DirectMessage>().FirstOrDefault(c => c.Partner?.Identifier == partnerId)
                        ?? vm?.ContactList?.OfType<DirectMessage>().FirstOrDefault(c => c.Partner?.Identifier == partnerId);
                }
                if (found != null)
                {
                    existsInLists = true;
                    return found;
                }
                return dm;
            }
            if (Conversation != null)
            {
                string id = Conversation.Identifier;
                Conversation found = vm?.ConversationList?.FirstOrDefault(c => c.Identifier == id)
                    ?? vm?.ContactList?.FirstOrDefault(c => c.Identifier == id);
                if (found == null)
                    found = vm?.ServerList?.SelectMany(s => s.Channels ?? Enumerable.Empty<ServerChannel>()).FirstOrDefault(c => c.Identifier == id);
                if (found != null)
                {
                    existsInLists = true;
                    return found;
                }
                return Conversation;
            }
            return null;
        }

        private async void ChatButton_Click(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;
            Conversation target = ResolveJumpTarget(out bool existsInLists);
            if (target == null)
                return;
            if (Conversation is DirectMessage && !existsInLists)
            {
                Universal.ShowMessage("No direct message exists with this user yet.", "Cannot open conversation", Forms.SkinnedWindow.IconType.Error);
                return;
            }
            MainWindowBase mainWindow = AvaloniaHelpers.GetMainWindow() as MainWindowBase;
            if (mainWindow == null)
                return;
            if (existsInLists)
                await mainWindow.ActivateFromNotification(target.Identifier, null);
            else
            {
                Universal.ActiveViewModel.SelectedConversation = target;
                mainWindow.Show();
                mainWindow.Activate();
            }
            Close();
        }

        private async void CallButton_Click(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;
            Conversation target = ResolveJumpTarget(out bool existsInLists);
            if (target == null)
                return;
            if (Conversation is DirectMessage && !existsInLists)
            {
                Universal.ShowMessage("No direct message exists with this user yet.", "Cannot start call", Forms.SkinnedWindow.IconType.Error);
                return;
            }
            MainWindowBase mainWindow = AvaloniaHelpers.GetMainWindow() as MainWindowBase;
            if (mainWindow == null)
                return;
            if (existsInLists)
                await mainWindow.ActivateFromNotification(target.Identifier, null);
            else
            {
                Universal.ActiveViewModel.SelectedConversation = target;
                mainWindow.Show();
                mainWindow.Activate();
            }
            mainWindow.InitiateCall(target);
            Close();
        }

        private async Task LoadRichProfileAsync()
        {
            User user = (Conversation as DirectMessage)?.Partner;
            if (user == null)
                return;

            if (!(Universal.Plugin is IProfile profileProvider))
                return;

            try
            {
                await profileProvider.PopulateProfileData(user);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("[Profile] Failed to populate rich profile: " + ex.Message);
                return;
            }

            if (!IsVisible)
                return;

            PopulateInfoRows(Conversation);
        }

        private void PopulateInfoRows(Conversation conversation)
        {
            if (conversation == null)
                return;

            infoPanel.Children.Clear();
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

            if (!string.IsNullOrEmpty(partner.Pronouns))
                AddInfoRow("Pronouns", partner.Pronouns);

            if (partner.CreationDate.HasValue)
                AddInfoRow("Account created", partner.CreationDate.Value.ToLocalTime().ToString("MMMM dd, yyyy", System.Globalization.CultureInfo.InvariantCulture));

            if (!string.IsNullOrEmpty(partner.Biography))
                AddInfoRow("Biography", partner.Biography);

            if (partner.HasRichProfile)
            {
                AddInfoRow("Mutual friends", partner.MutualFriends.ToString());
                AddInfoRow("Mutual servers", partner.MutualServers.ToString());
            }

            List<Role> roles = GetServerRolesForUser(partner.Identifier);
            if (roles != null && roles.Count > 0)
            {
                string rolesText = string.Join(", ", roles
                    .Where(r => r != null && !string.IsNullOrEmpty(r.DisplayName))
                    .OrderByDescending(r => r.Position)
                    .Select(r => r.DisplayName));
                if (!string.IsNullOrEmpty(rolesText))
                    AddInfoRow("Server roles", rolesText);
            }

            if (partner.AdditionalInfo != null)
            {
                foreach (KeyValuePair<string, string> field in partner.AdditionalInfo)
                {
                    if (!string.IsNullOrEmpty(field.Key) && !string.IsNullOrEmpty(field.Value))
                        AddInfoRow(field.Key, field.Value);
                }
            }
        }

        private static List<Role> GetServerRolesForUser(string userId)
        {
            if (string.IsNullOrEmpty(userId))
                return null;

            ServerChannel selected = Universal.ActiveViewModel?.SelectedConversation as ServerChannel;
            if (selected == null)
                return null;

            Server server = Universal.ActiveViewModel?.ServerList?.FirstOrDefault(s => s.Identifier == selected.ParentServerID);
            if (server?.Members == null)
                return null;

            ServerMember member = server.Members.FirstOrDefault(m => m?.User?.Identifier == userId);
            if (member?.Roles == null)
                return null;

            return member.Roles.Where(r => r != null && r.Identifier != server.Identifier).ToList();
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
                TextWrapping = Avalonia.Media.TextWrapping.Wrap
            };
            value.Classes.Add("paramContent");
            Grid.SetColumn(value, 1);

            row.Children.Add(name);
            row.Children.Add(value);
            infoPanel.Children.Add(row);
        }
    }
}