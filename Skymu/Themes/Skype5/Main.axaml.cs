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
using Skymu.Helpers;
using Skymu.Theming;
using Skymu.WebServices;
using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Layout;
using Skymu.Controls;
using Skymu.ViewModels;
using Avalonia.Media.Imaging;
using Avalonia.Controls;

namespace Skymu.Skype5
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

        #region Variables

        private readonly Bitmap contactsBtnImage = ImageHelper.Load(
            "Themeable/main_contacts.png"
        );
        private readonly Bitmap recentsBtnImage = ImageHelper.Load(
            "Themeable/main_recents.png"
        );
        private readonly Bitmap contactsBtnImageEmpty = ImageHelper.Load(
            "Themeable/main_contacts-empty.png"
        );
        private readonly Bitmap recentsBtnImageEmpty = ImageHelper.Load(
            "Themeable/main_recents-empty.png"
        );
        private readonly Bitmap recentsBtnImageUnreadEmpty = ImageHelper.Load(
            "Themeable/main_recents-unread-empty.png"
        );
        private readonly Bitmap serversBtnImage = ImageHelper.Load(
            "Themeable/main_servers.png"
        );
        private readonly Bitmap serversBtnImageEmpty = ImageHelper.Load(
            "Themeable/main_servers-empty.png"
        );
        private readonly Bitmap serversBtnImageUnreadEmpty = ImageHelper.Load(
            "Themeable/main_servers-unread-empty.png"
        );

        #endregion

        #region Home and Chat window switching

        protected override void ShowHomeView()
        {
            ToggleStatusBoxSelection(true);
            var home = this.FindControl<global::Avalonia.Controls.Control>("HomeHost");
            var chat = this.FindControl<global::Avalonia.Controls.Control>("ChatHost");
            if (home != null) home.IsVisible = true;
            if (chat != null) chat.IsVisible = false;
            Part<Skymu.Controls.SliceControl>("MainPageButton")?.SetState(ButtonVisualState.Pressed);
        }

        protected override void ShowChatView()
        {
            ToggleStatusBoxSelection(false);
            Part<Skymu.Controls.SliceControl>("StatusBox")?.SetState(ButtonVisualState.Default);
            var home = this.FindControl<global::Avalonia.Controls.Control>("HomeHost");
            var chat = this.FindControl<global::Avalonia.Controls.Control>("ChatHost");
            if (home != null) home.IsVisible = false;
            if (chat != null) chat.IsVisible = true;
        }

        private void ToggleStatusBoxSelection(bool selected)
        {
            var statusBox = Part<Skymu.Controls.SliceControl>("StatusBox");
            if (statusBox != null)
            {
                statusBox.SetState(selected ? ButtonVisualState.Pressed : ButtonVisualState.Default);
                statusBox.TextColor = selected
                    ? Brushes.White
                    : (SolidColorBrush)Application.Current.FindResource("Text.HighContrast");
            }
            Part<Skymu.Controls.SliceControl>("SBHomeButton")?.SetState(selected ? ButtonVisualState.Pressed : ButtonVisualState.Default);
        }

        #endregion

        #region Resizing stuff

        protected override void OnSidebarResized()
        {
            if (btnServers.IsVisible == false)
            {
                if (SidebarColumn.Width.Value <= 185)
                {
                    btnContacts.Source = contactsBtnImageEmpty;
                    btnRecents.Source = btnRecents.GetState() == ButtonVisualState.Pressed
                        ? recentsBtnImageUnreadEmpty
                        : recentsBtnImageEmpty;
                    btnContacts.TextLeftMargin = 5;
                    btnRecents.TextLeftMargin = 5;
                    SidebarTabs.ColumnDefinitions[0].Width = GridLength.Auto;
                    btnContacts.HorizontalAlignment = HorizontalAlignment.Left;
                    btnContacts.TextHorizontalAlignment = HorizontalAlignment.Center;
                }
                else
                {
                    btnContacts.Source = contactsBtnImage;
                    btnRecents.Source = recentsBtnImage;
                    btnContacts.TextLeftMargin = 30;
                    btnRecents.TextLeftMargin = 30;
                    SidebarTabs.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
                    btnContacts.HorizontalAlignment = HorizontalAlignment.Stretch;
                    btnContacts.TextHorizontalAlignment = HorizontalAlignment.Left;
                }
            }
            if (SidebarColumn.Width.Value <= 185 && btnServers.IsVisible != false)
                btnServers.Source = btnServers.GetState() == ButtonVisualState.Pressed
                    ? serversBtnImageUnreadEmpty
                    : serversBtnImageEmpty;
            else if (btnServers.IsVisible != false)
                btnServers.Source = serversBtnImage;
            if (SidebarColumn.Width.Value < 195)
            {
                Part<Skymu.Controls.SliceControl>("MakeGroupButton")!.OverlayText.IsVisible = false;
                Part<Skymu.Controls.SliceControl>("MakeGroupButton")!.TextLeftMargin = 0;
            }
            else
            {
                Part<Skymu.Controls.SliceControl>("MakeGroupButton")!.OverlayText.IsVisible = true;
                Part<Skymu.Controls.SliceControl>("MakeGroupButton")!.TextLeftMargin = 41;
            }
            if (SidebarColumn.Width.Value < 245)
                { var __c = Part<Skymu.Controls.SliceControl>("MakeGroupButton"); if (__c != null) __c.Text = Universal.Lang["sCREATE_GROUP_SHORT"]; }
            else
                { var __c = Part<Skymu.Controls.SliceControl>("MakeGroupButton"); if (__c != null) __c.Text = Universal.Lang["sCREATE_GROUP_LONG"]; }
        }

        #endregion

        #region Initialization and closing

        protected override void ShowOwnName(string name)
        {
            { var __c = Part<Skymu.Controls.SliceControl>("StatusBox"); if (__c != null) __c.Text = name; }
        }

        internal void OnFeedbackClick(object sender, PointerReleasedEventArgs e)
        {
            Universal.OpenURL(Universal.DISCORD_SERVER_INVITE);
        }

        protected override Task GenerateHome()
        {
            AttachHome(new global::Skymu.Forms.SkypeHome(
                Universal.CurrentUser,
                vmodel.ContactList.Reverse().ToList(),
                dm => vmodel.EnsureDirectMessageAvatarHydrated(dm)
            ));
            return Task.CompletedTask;
        }

        protected override global::Avalonia.Controls.Window CreateSplitShellWindow(Control content, string title, bool joinEnabled)
        {
            return new Main(content, title, joinEnabled);
        }

        protected override global::Avalonia.Controls.Control GetSplitContent()
        {
            return this.FindControl<global::Avalonia.Controls.Control>("RightPane") ?? base.GetSplitContent();
        }

        protected override void OnUserCountUpdated(string text)
        {
            var c = Part<Avalonia.Controls.TextBlock>("GlobalUserCount");
            if (c != null) { c.Text = text; return; }
            Dispatcher.UIThread.Post(() => { var c2 = Part<Avalonia.Controls.TextBlock>("GlobalUserCount"); if (c2 != null) c2.Text = text; }, DispatcherPriority.Loaded);
        }

        protected override void ShowCreditText(string text)
        {
            var c = Part<Avalonia.Controls.TextBlock>("SkypeCreditBox");
            if (c != null) { c.Text = text; return; }
            Dispatcher.UIThread.Post(() => { var c2 = Part<Avalonia.Controls.TextBlock>("SkypeCreditBox"); if (c2 != null) c2.Text = text; }, DispatcherPriority.Loaded);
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

        #endregion
    }
}
