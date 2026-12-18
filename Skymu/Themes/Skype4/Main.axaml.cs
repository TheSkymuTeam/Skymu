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

using Avalonia.Threading;
using Skymu.Forms;
using Skymu.Preferences;
using Skymu.Theming;
using System;
using Avalonia;
using Avalonia.Interactivity;
using Avalonia.Controls;
using Skymu.Controls;
using Skymu.ViewModels;
using Avalonia.Input;

namespace Skymu.Skype4
{
    public partial class Main : MainWindowBase, ISplitShellWindow
    {
        public bool JoinEnabled { get; set; } = true;
        public Action JoinAction { get; set; }

        public Main(Control detachedContent, string title, bool joinEnabled)
        {
            InitializeComponent();
            _shellWindow = true;
            Title = string.IsNullOrWhiteSpace(title) ? "Skymu" : title;
            JoinEnabled = joinEnabled;
            InitializeShellWindow(useNativeFrame: !joinEnabled);
            var contentArea = this.FindControl<Grid>("ContentArea");
            if (contentArea != null)
            {
                contentArea.Children.Clear();
                contentArea.ColumnDefinitions.Clear();
                contentArea.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                detachedContent.HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Stretch;
                detachedContent.VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Stretch;
                Grid.SetColumn(detachedContent, 0);
                contentArea.Children.Add(detachedContent);
            }
            try { this.Icon = new WindowIcon(global::Avalonia.Platform.AssetLoader.Open(new Uri("avares://Skymu/Themes/" + Universal.Theme + "/Assets/Universal/chat.ico"))); } catch { }
        }

        protected override string AeroTitleFont => "Arial";
        protected override bool ResizesTabColumns => false;

        protected override CallScreen.LocationChangeEventArgs GetInitialCallLocation()
        {
            return initial_location;
        }

        #region Home and Chat window switching

        protected override void ShowHomeView()
        {
            Home.IsVisible = true;
            ChatArea.IsVisible = false;
        }

        protected override void ShowChatView()
        {
            Part<global::Skymu.Controls.SliceControl>("StatusHeader")?.SetState(ButtonVisualState.Default);
            Home.IsVisible = false;
            ChatArea.IsVisible = true;
        }

        #endregion

        #region Sidebar tab selection and population

        protected override void OnTabSelecting(SliceControl tab_to_select)
        {
            { var __c = Part<global::Avalonia.Controls.Control>("ConversationsHint"); if (__c != null) __c.IsVisible = false; }
        }

        protected override void OnTabSelected(SliceControl tab_to_select)
        {
            switch (tab_to_select.Name)
            {
                case "btnServers":
                    SplashHeader.Text = "Servers";
                    SplashDescription.Text = "Find a community and connect with the world.";
                    break;
                case "btnContacts":
                    SplashHeader.Text = Universal.Lang["sZAPBUTTON_CONTACTS"];
                    SplashDescription.Text = "Choose a contact and start talking.";
                    break;
                case "btnRecents":
                    SplashHeader.Text = "Conversations";
                    SplashDescription.Text = "Choose a conversation to pick up again.";
                    if (Settings.InboxNoticeShown != true)
                        { var __c = Part<global::Avalonia.Controls.Control>("ConversationsHint"); if (__c != null) __c.IsVisible = false; }
                    break;
            }
        }

        #endregion

        #region Event handlers

        internal void SBNewBtn_Click(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;
            var menu = (ContextMenu)Part<global::Skymu.Controls.SliceControl>("SBNewBtn")!.Resources["Menu"];
            menu.PlacementTarget = Part<global::Skymu.Controls.SliceControl>("SBNewBtn")!;
            menu.Placement = PlacementMode.Bottom;
            menu.Open();
        }

        internal void NewMenuItemClick(object sender, RoutedEventArgs e)
        {
            string name = ((MenuItem)sender).Name.Substring(3);
            switch (name)
            {
                case "contact":
                    vmodel.ShowAddContactWindow();
                    break;
                case "group":
                    Universal.NotImplemented("Creating group conversations");
                    break;
                case "import":
                    Universal.NotImplemented("Importing contacts");
                    break;
            }
        }

        internal async void OnContactsLink(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;
            await SelectTab(btnContacts);
        }

        internal void CloseConversationHint(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;
            { var __c = Part<global::Avalonia.Controls.Control>("ConversationsHint"); if (__c != null) __c.IsVisible = false; }
            Settings.InboxNoticeShown = true;
            Settings.Save();
        }

        internal void Directory_Click(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;
            Universal.NotImplemented("Directory");
        }

        #endregion

        #region Initialization and closing

        protected override void ShowOwnName(string name)
        {
            { var __c = Part<global::Skymu.Controls.SliceControl>("StatusHeader"); if (__c != null) __c.Text = name; }
        }

        protected override void ShowCreditText(string text)
        {
            { var __c = Part<global::Avalonia.Controls.TextBlock>("SkypeCreditBox"); if (__c != null) __c.Text = text; }
        }

        protected override void ShowLogin()
        {
            new Login().Show();
        }

        public Main(SkymuSession session)
        {
            InitializeComponent();
            InitializeMainWindow(session);

            if (Universal.CallPlugin != null)
            {
                Universal.CallPlugin.IncomingCallTube += (sender, e) =>
                {
                    Dispatcher.UIThread.Post(() =>
                    {
                        IncomingCall ic = new IncomingCall(e);
                        EventHandler handler = null;
                        handler = (s, args) =>
                        {
                            ic.Answered -= handler;
                            InitiateCall(e.Caller, true);
                        };
                        ic.Answered += handler;
                        ic.Show();
                    });
                };
            }
        }

        protected override global::Avalonia.Controls.Window CreateSplitShellWindow(Control content, string title, bool joinEnabled)
        {
            return new Main(content, title, joinEnabled);
        }

        protected override global::Avalonia.Controls.Control GetSplitContent()
        {
            return this.FindControl<global::Avalonia.Controls.Control>("RightPane") ?? base.GetSplitContent();
        }

        #endregion
    }

}