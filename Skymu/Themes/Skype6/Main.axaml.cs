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
using Skymu.Sounds;
using Skymu.Theming;
using Skymu.WebServices;
using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Layout;
using Avalonia.Interactivity;
using Avalonia;
using Avalonia.Controls;
using Skymu.Controls;
using Skymu.ViewModels;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Yggdrasil;
using Yggdrasil.Models;

namespace Skymu.Skype6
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

        // Constants
        private const string VONAGE = "Hahahahaha... nice try. Get a damn Vonage.";
        private const string VONAGE_CONTACT = "This plugin does not support adding contacts.";
        private const string VONAGE_CAPTION = "Can't you just use your smartphone?";
        private const string MSG_SEND_ERR = "Error sending message.";

        private SliceControl _currentTab;

        private readonly Bitmap contactsBtnImage = ImageHelper.Load("Themeable/main_contacts.png");
        private readonly Bitmap recentsBtnImage = ImageHelper.Load("Themeable/main_recents.png");
        private readonly Bitmap sidebarBtnEmpty = ImageHelper.Load("Themeable/main_empty.png");

        #endregion


        #region Home and Chat window switching

        protected override void ShowHomeView()
        {
            ToggleStatusBoxSelection(true);

            { var __c = Part<global::Skymu.Controls.SliceControl>("Topbar"); if (__c != null) __c.Text = Universal.Lang["sZAPBUTTON_SKYPEHOME"]; }
            ChatProfileArea.IsVisible = false;
            MessageWindow.IsVisible = false;

             HomeFrame.IsVisible = true;
        }

        protected override void ShowChatView()
        {
            ToggleStatusBoxSelection(false);

            ChatProfileArea.IsVisible = true;
            MessageWindow.IsVisible = true;
            HomeFrame.IsVisible = false;
        }

        private void ToggleStatusBoxSelection(bool selected)
        {
            Part<global::Skymu.Controls.SliceControl>("HomeButton")?.SetState(selected ? ButtonVisualState.Pressed : ButtonVisualState.Default);
        }

        #endregion

        #region Sidebar tab selection and population

        protected override void OnTabSelecting(SliceControl tab_to_select)
        {
            SetPlaceholder(SearchBox, Universal.Lang["sCONTACT_QF_HINT"], true);
            _currentTab = tab_to_select;
            { var __c = Part<global::Avalonia.Controls.Control>("AddContactGrid"); if (__c != null) __c.IsVisible = false; }
            SidebarTabs.IsVisible = true;
        }

        private void SelectSidebarTopRowButton(SliceControl to_select)
        {
            if (to_select == Part<global::Skymu.Controls.SliceControl>("AddContactButton")!)
                SetPlaceholder(SearchBox, Universal.Lang["sADD_CONTACT_PANEL_SEARCH_HINT"], true);
            else
                SetPlaceholder(SearchBox, Universal.Lang["sCONTACT_QF_HINT"], true);
            foreach (var tab in new[] { Part<global::Skymu.Controls.SliceControl>("HomeButton")!, Part<global::Skymu.Controls.SliceControl>("AddContactButton")! })
            {
                if (tab == to_select)
                    tab.SetState(ButtonVisualState.Pressed);
                else
                    tab.SetState(ButtonVisualState.Default);
            }
        }

        #endregion

        #region Resizing stuff

        protected override void OnSidebarResized()
        {
            if (btnServers.IsVisible == false)
            {
                btnServers.Width = 0;
                if (SidebarColumn.ActualWidth <= 185)
                {
                    btnContacts.Source = sidebarBtnEmpty;
                    btnRecents.Source = sidebarBtnEmpty;
                    btnContacts.TextLeftMargin = 5;
                    btnRecents.TextLeftMargin = 5;
                    SidebarTabs.ColumnDefinitions[0].MinWidth = 0;
                    SidebarTabs.ColumnDefinitions[0].Width = new GridLength(69);
                    btnContacts.MaxWidth = 69;
                    btnContacts.HorizontalAlignment = HorizontalAlignment.Left;
                    btnContacts.TextHorizontalAlignment = HorizontalAlignment.Center;
                }
                else
                {
                    btnContacts.Source = contactsBtnImage;
                    btnRecents.Source = recentsBtnImage;
                    btnContacts.TextLeftMargin = 31;
                    btnRecents.TextLeftMargin = 31;
                    SidebarTabs.ColumnDefinitions[0].MinWidth = 93;
                    SidebarTabs.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
                    btnContacts.MaxWidth = double.MaxValue;
                    btnContacts.HorizontalAlignment = HorizontalAlignment.Stretch;
                    btnContacts.TextHorizontalAlignment = HorizontalAlignment.Left;
                }
            }
        }

        #endregion

        #region Event handlers

        internal void HomeButton_Click(object sender, PointerReleasedEventArgs e)
        {
            _ = SelectTab(_currentTab);
            SetWindow(WindowType.Home);
            SelectSidebarTopRowButton(Part<global::Skymu.Controls.SliceControl>("HomeButton")!);
        }

        internal async void AddContact_Close(object sender, PointerReleasedEventArgs e)
        {
            await SelectTab(_currentTab);
            if (current_window == WindowType.Home)
                SelectSidebarTopRowButton(Part<global::Skymu.Controls.SliceControl>("HomeButton")!);
            else
            {
                SelectSidebarTopRowButton(null);
                foreach (object item in ConversationList.Items)
                {
                    if (
                        item is Conversation
                        && ((Metadata)item).Identifier == ((Metadata)SelectedContact).Identifier
                    )
                    {
                        ConversationList.SelectedItem = item;
                    }
                }
            }
        }

        internal override void AddContact_Click(object sender, PointerReleasedEventArgs e)
        {
            if (!(Universal.Plugin is IListManagement))
            {
                Part<global::Skymu.Controls.SliceControl>("AddContactButton")?.SetState(ButtonVisualState.Default);
                SoundManager.Play("CALL_ERROR1");
                Universal.ShowMessage(VONAGE_CONTACT, VONAGE_CAPTION);
                return;
            }
            foreach (var tab in new[] { btnContacts, btnRecents, btnServers })
                tab.SetState(ButtonVisualState.Default);
            SidebarTabs.IsVisible = false;
            ConversationList.IsVisible = false;
            ServersList.IsVisible = false;
            var addGrid = Part<global::Avalonia.Controls.Control>("AddContactGrid");
            if (addGrid != null) addGrid.IsVisible = true;
            SelectSidebarTopRowButton(Part<global::Skymu.Controls.SliceControl>("AddContactButton")!);
            SearchBox.Focus();
        }

        internal override void SearchBox_Unfocused(object sender, RoutedEventArgs e)
        {
            PseudoSearchBox.SetState(ButtonVisualState.Default);
            var addGrid2 = Part<global::Avalonia.Controls.Control>("AddContactGrid");
            SetPlaceholder(SearchBox,
                addGrid2?.IsVisible == true ?
                Universal.Lang["sADD_CONTACT_PANEL_SEARCH_HINT"] :
                Universal.Lang["sCONTACT_QF_HINT"],
                true
            );
        }

        internal override void CallPhones_Click(object sender, PointerReleasedEventArgs e)
        {
            SoundManager.Play("CALL_ERROR1");
            Universal.ShowMessage(VONAGE, VONAGE_CAPTION);
        }

        protected override void UpdateMessageSendButtonState() { }

        #endregion

        #region Conversation

        protected override void OnConversationSelecting()
        {
            { var __c = Part<global::Skymu.Controls.SliceControl>("Topbar"); if (__c != null) __c.Text = vmodel.SelectedConversation?.DisplayName; }
        }

        #endregion

        #region Initialization and closing

        protected override void ShowOwnName(string name)
        {
            { var __c = Part<global::Skymu.Controls.SliceControl>("StatusBox"); if (__c != null) __c.Text = name; }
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
            { var __c = Part<global::Avalonia.Controls.TextBlock>("GlobalUserCount"); if (__c != null) __c.Text = text; }
        }

        protected override void OnServersUnsupported()
        {
            SidebarTabs.ColumnDefinitions[0].MinWidth = 93;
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