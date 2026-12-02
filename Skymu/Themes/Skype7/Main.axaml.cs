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

using Avalonia.Animation;
using Avalonia.Threading;
using Skymu.Forms;
using Skymu.Helpers;
using Skymu.Sounds;
using Skymu.Theming;
using Skymu.WebServices;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia.Layout;
using Avalonia.Interactivity;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using Skymu.Controls;
using Skymu.Formatting;
using Avalonia.Input;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Yggdrasil;
using Yggdrasil.Models;
using Skymu.ViewModels;

namespace Skymu.Skype7
{
    public partial class Main : MainWindowBase
    {
        #region Variables

        // Constants
        private const string VONAGE = "Hahahahaha... nice try. Get a damn Vonage.";
        private const string VONAGE_CONTACT = "This plugin does not support adding contacts.";
        private const string VONAGE_CAPTION = "Can't you just use your smartphone?";
        private const string MSG_SEND_ERR = "Error sending message.";

        private SliceControl _currentTab;

        protected override bool ResizesTabColumns => false;

        static readonly SolidColorBrush TabBlue = new(Color.FromRgb(0x00, 0x95, 0xCC));
        static readonly SolidColorBrush TabDark = new(Color.FromRgb(0x2B, 0x2B, 0x30));
        static readonly SolidColorBrush ComposerHintBrush = new(Color.FromRgb(0x73, 0xD3, 0xF7));

        public static readonly StyledProperty<Thickness> ChatContentMarginProperty =
            AvaloniaProperty.Register<Main, Thickness>(nameof(ChatContentMargin));

        public Thickness ChatContentMargin
        {
            get => GetValue(ChatContentMarginProperty);
            set => SetValue(ChatContentMarginProperty, value);
        }

        private MessageGrouper _messageGrouper;
        private double _composerInset = 17;
        private double _desiredColumn = 768;
        private bool _composerWidthCustom;

        #endregion


        #region Home and Chat window switching

        protected override void SetWindow(WindowType type, bool force = false)
        {
            base.SetWindow(type, force);
            // clearing recent selection refreshse DisplayName binding and wipes the title set inside ShowHomeView, this add it back
            if (type == WindowType.Home)
                Topbar.Text = Universal.Lang["sZAPBUTTON_SKYPEHOME"];
        }

        protected override void ShowHomeView()
        {
            ToggleStatusBoxSelection(true);
            CallButton.Text = "";
            CallDropdown.Opacity = 0;
            HeaderStar.IsVisible = false;
            HeaderSubtitle.Text = "";
            ParticipantStrip.IsVisible = false;
            ParticipantStrip.Height = 0;

            Topbar.Text = Universal.Lang["sZAPBUTTON_SKYPEHOME"];
            ChatProfileArea.IsVisible = false;
            MessageWindow.IsVisible = false;
            ChatTopBarBorder.IsVisible = false;
            HomeFrame.IsVisible = false;
            HomeUnavailableFrame.IsVisible = true;
        }

        protected override void ShowChatView()
        {
            ToggleStatusBoxSelection(false);
            CallButton.Text = "";
            CallDropdown.Opacity = 0;
            HeaderStar.IsVisible = true;
            if (vmodel.SelectedConversation is DirectMessage dm)
            {
                string status = dm.Partner?.Status;
                HeaderSubtitle.Text = string.IsNullOrWhiteSpace(status)
                    || status.IndexOf("participant", StringComparison.OrdinalIgnoreCase) >= 0
                    ? ""
                    : status;
            }
            else
            {
                var group = vmodel.SelectedConversation as Group;
                HeaderSubtitle.Text = group?.Members == null
                    ? ""
                    : group.Members.Length + " participants";
            }
            ParticipantStrip.IsVisible = false;
            ParticipantStrip.Height = 0;

            ChatTopBarBorder.IsVisible = true;
            ChatProfileArea.IsVisible = true;
            MessageWindow.IsVisible = true;
            HomeUnavailableFrame.IsVisible = false;
            HomeFrame.IsVisible = false;
            UseComposerHint();
            LayoutChatColumn();
        }

        private void ToggleStatusBoxSelection(bool selected)
        {
            HomeButton.SetState(selected ? ButtonVisualState.Pressed : ButtonVisualState.Default);
        }

        #endregion

        #region Sidebar tab selection and population

        protected override void OnTabSelecting(SliceControl tab_to_select)
        {
            SetPlaceholder(SearchBox, Universal.Lang["sCONTACT_QF_HINT"], true);
            _currentTab = tab_to_select;
            AddContactGrid.IsVisible = false;
            SidebarTabs.IsVisible = true;
            ApplyTabColors();
        }

        void ApplyTabColors()
        {
            bool contacts = _currentTab != null && _currentTab.Name == "btnContacts";
            TabContactsLabel.Foreground = contacts ? TabBlue : TabDark;
            TabRecentsLabel.Foreground = contacts ? TabDark : TabBlue;
            TabContactsMark.IsVisible = contacts;
            TabRecentsMark.IsVisible = !contacts;
        }

        private void SidebarTab_Hover(object sender, PointerEventArgs e)
        {
            var tab = sender as SliceControl;
            if (tab == null || tab == _currentTab)
                return;
            if (tab.Name == "btnContacts")
                TabContactsLabel.Foreground = TabBlue;
            else if (tab.Name == "btnRecents")
                TabRecentsLabel.Foreground = TabBlue;
        }

        private void SidebarTab_Leave(object sender, PointerEventArgs e)
        {
            ApplyTabColors();
        }

        private void SelectSidebarTopRowButton(SliceControl to_select)
        {
            if (to_select == AddContactButton)
                SetPlaceholder(SearchBox, Universal.Lang["sADD_CONTACT_PANEL_SEARCH_HINT"], true);
            else
                SetPlaceholder(SearchBox, Universal.Lang["sCONTACT_QF_HINT"], true);
            foreach (var tab in new[] { HomeButton, AddContactButton })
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
                btnServers.Width = 0;
        }

        #endregion

        #region Event handlers

        private void HomeButton_Click(object sender, PointerReleasedEventArgs e)
        {
            _ = SelectTab(_currentTab);
            SetWindow(WindowType.Home);
            SelectSidebarTopRowButton(HomeButton);
        }

        private async void AddContact_Close(object sender, PointerReleasedEventArgs e)
        {
            await SelectTab(_currentTab);
            if (current_window == WindowType.Home)
                SelectSidebarTopRowButton(HomeButton);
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

        protected override void AddContact_Click(object sender, PointerReleasedEventArgs e)
        {
            if (!(Universal.Plugin is IListManagement))
            {
                AddContactButton.SetState(ButtonVisualState.Default);
                SoundManager.Play("CALL_ERROR1");
                Universal.ShowMessage(VONAGE_CONTACT, VONAGE_CAPTION);
                return;
            }
            foreach (var tab in new[] { btnContacts, btnRecents, btnServers })
                tab.SetState(ButtonVisualState.Default);
            SidebarTabs.IsVisible = false;
            ConversationList.IsVisible = false;
            ServersList.IsVisible = false;
            AddContactGrid.IsVisible = true;
            SelectSidebarTopRowButton(AddContactButton);
            SearchBox.Focus();
        }

        protected override void SearchBox_Unfocused(object sender, RoutedEventArgs e)
        {
            PseudoSearchBox.SetState(ButtonVisualState.Default);
            SetPlaceholder(SearchBox,
                AddContactGrid.IsVisible == true ?
                Universal.Lang["sADD_CONTACT_PANEL_SEARCH_HINT"] :
                Universal.Lang["sCONTACT_QF_HINT"],
                true
            );
        }

        protected override void CallPhones_Click(object sender, PointerReleasedEventArgs e)
        {
            SoundManager.Play("CALL_ERROR1");
            Universal.ShowMessage(VONAGE, VONAGE_CAPTION);
        }

        protected override void UpdateMessageSendButtonState() { }

        #endregion

        #region Conversation

        protected override void OnConversationSelecting()
        {
            Topbar.Text = vmodel.SelectedConversation?.DisplayName;
        }

        protected override void OnConversationItemsBound()
        {
            _messageGrouper?.Clear();
            var conversation = vmodel.SelectedConversation;
            if (conversation == null || vmodel.ActiveConversation == null)
                return;

            _messageGrouper = new MessageGrouper(vmodel.ActiveConversation);
            _messageGrouper.Build(conversation);
            ConversationItemsList.ItemsSource = _messageGrouper.Grouped;
            UseComposerHint();
            LayoutChatColumn();
        }

        private void UseComposerHint()
        {
            if (MessageTextBox == null)
                return;
            var field = typeof(MainWindowBase).GetField(
                "PlaceholderTextMTB",
                BindingFlags.Instance | BindingFlags.NonPublic);
            field?.SetValue(this, "Type a message here");
            SetPlaceholder(MessageTextBox, "Type a message here", true);
            if (MessageTextBox.Tag as string == "PLACEHOLDER")
                MessageTextBox.Foreground = ComposerHintBrush;
        }

        protected override void MessageTextBox_Focused(object sender, GotFocusEventArgs e)
        {
            base.MessageTextBox_Focused(sender, e);
            if (ComposerLine != null)
                ComposerLine.Background = new SolidColorBrush(Color.FromRgb(0x00, 0xAF, 0xF0));
        }

        protected override void MessageTextBox_Unfocused(object sender, RoutedEventArgs e)
        {
            base.MessageTextBox_Unfocused(sender, e);
            if (ComposerLine != null)
                ComposerLine.Background = new SolidColorBrush(Color.FromRgb(0x66, 0xCF, 0xF6));
            if (MessageTextBox?.Tag as string == "PLACEHOLDER")
                MessageTextBox.Foreground = ComposerHintBrush;
        }

        private void LayoutChatColumn()
        {
            double pane = ChatArea?.Bounds.Width ?? 0;
            if (pane < 80)
                pane = MessageWindow?.Bounds.Width ?? 0;
            if (pane < 80)
                return;
            // keep a dragged column width, resizing the window only mess up the side margins
            double desired = _composerWidthCustom ? _desiredColumn : 768;
            double column = Math.Min(desired, Math.Max(0, pane - 34));
            _composerInset = (pane - column) / 2.0;
            if (_composerInset < 17)
                _composerInset = 17;
            ApplyComposerInset();
            ChatContentMargin = new Thickness(Math.Max(0, _composerInset - 17), 0, Math.Max(0, _composerInset - 17), 0);
        }

        private void ApplyComposerInset()
        {
            if (ComposerVia == null || MessageTextBox == null)
                return;
            double inset = _composerInset;
            double extra = inset - 17;
            ComposerVia.Margin = new Thickness(inset, 1, 0, 0);
            ComposerLine.Margin = new Thickness(inset, 20, inset, 0);
            MessageTextBox.Margin = new Thickness(inset - 5, 38, inset + 123, 8);
            ComposerActions.Margin = new Thickness(0, 0, 57 + extra, 11);
            SendIcon.Margin = new Thickness(0, 0, inset, 11);
            SendHoverIcon.Margin = new Thickness(0, 0, inset, 11);
            SendMsgButton.Margin = new Thickness(0, 0, inset, 11);
            ComposerGripLeft.Margin = new Thickness(inset, 0, 0, 0);
            ComposerGripRight.Margin = new Thickness(0, 0, inset, 0);
        }

        #endregion

        #region Initialization and closing

        protected override void ShowOwnName(string name)
        {
            StatusBox.Text = name;
        }

        protected override Task GenerateHome()
        {
            // shared home control is 5/6 banner, 7 don't have that so keep it invisible like Skymu's money
            HomeFrame.IsVisible = false;
            HomeUnavailableFrame.IsVisible = true;
            return Task.CompletedTask;
        }

        protected override void OnUserCountUpdated(string text)
        {
            GlobalUserCount.Text = text;
        }

        protected override void OnServersUnsupported()
        {
            btnServers.IsVisible = false;
            ServersColumn.Width = new GridLength(0);
        }

        protected override void ShowLogin()
        {
            new Login().Show();
        }

        public Main(SkymuSession session)
        {

            InitializeComponent();
            InitializeMainWindow(session);
            HookTranscriptSelection();
            // native hints wait about 250ms and then fade, delay is per control
            ToolTip.TipProperty.Changed.AddClassHandler<Control>((control, change) =>
            {
                if (change.NewValue != null)
                    ToolTip.SetShowDelay(control, 250);
            });
            Loaded += (_, _) => LayoutChatColumn();
            SizeChanged += (_, _) => LayoutChatColumn();
            if (ConversationItemsList != null)
                ConversationItemsList.SizeChanged += (_, _) => LayoutChatColumn();
            if (MessageWindow != null)
                MessageWindow.SizeChanged += (_, _) => LayoutChatColumn();

            StyleEmojiGrid();
            if (EmojiFlyout != null)
            {
                EmojiFlyout.Opened += (_, _) =>
                {
                    if (EmojiFlyout.Child is InputElement child)
                    {
                        child.Focusable = true;
                        child.Focus();
                    }
                };
            }
            AddHandler(KeyDownEvent, Window_Escape, RoutingStrategies.Tunnel, true);
            if (ConversationItemsList != null)
            {
                ConversationItemsList.AddHandler(
                    PointerReleasedEvent,
                    Chat_RightClick,
                    RoutingStrategies.Tunnel,
                    true);
            }
            if (ConversationList != null)
            {
                ConversationList.AddHandler(
                    PointerReleasedEvent,
                    ConversationList_RightClick,
                    RoutingStrategies.Tunnel,
                    true);
            }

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


        private string _composerEdge;
        private Point _composerStart;
        private double _composerStartHeight;
        private double _composerStartInset;
        private bool _stickChatToComposer;

        private ScrollViewer ChatScroll()
        {
            return ConversationItemsList?.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
        }

        private bool ChatIsAtBottom()
        {
            var scroll = ChatScroll();
            if (scroll == null)
                return true;
            double scrollable = scroll.Extent.Height - scroll.Viewport.Height;
            return scrollable <= 0 || scroll.Offset.Y >= scrollable - 8;
        }

        private double ComposerMaxHeight()
        {
            double available = MessageWindow.Bounds.Height - 37;
            return Math.Max(73, available / 2.0);
        }

        private void ComposerEdge_Down(object sender, PointerPressedEventArgs e)
        {
            var edge = sender as Control;
            _composerEdge = edge?.Tag as string;
            _composerStart = e.GetPosition(MessageWindow);
            _composerStartHeight = MessageBoxPanel.Height;
            _composerStartInset = _composerInset;
            _stickChatToComposer = _composerEdge == "top" && ChatIsAtBottom();
            e.Pointer.Capture(edge);
            e.Handled = true;
        }

        private void ComposerEdge_Move(object sender, PointerEventArgs e)
        {
            if (_composerEdge == null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                return;
            Point now = e.GetPosition(MessageWindow);
            if (_composerEdge == "top")
            {
                double h = _composerStartHeight + (_composerStart.Y - now.Y);
                h = Math.Clamp(h, 73, ComposerMaxHeight());
                MessageBoxPanel.Height = h;
                if (_stickChatToComposer)
                    ChatScroll()?.ScrollToEnd();
            }
            else
            {
                double pane = MessageWindow.Bounds.Width;
                double delta = _composerEdge == "right"
                    ? _composerStart.X - now.X
                    : now.X - _composerStart.X;
                double inset = _composerStartInset + delta;
                double maxInset = pane <= 34 ? 17 : (pane - Math.Min(486, pane - 34)) / 2.0;
                inset = Math.Clamp(inset, 17, Math.Max(17, maxInset));
                _composerInset = inset;
                _desiredColumn = Math.Max(486, pane - (inset * 2));
                _composerWidthCustom = true;
                ApplyComposerInset();
                ChatContentMargin = new Thickness(Math.Max(0, inset - 17), 0, Math.Max(0, inset - 17), 0);
            }
        }

        private void ComposerEdge_Up(object sender, PointerReleasedEventArgs e)
        {
            e.Pointer.Capture(null);
            _composerEdge = null;
        }
        private void FilterAll_Click(object sender, PointerReleasedEventArgs e)
        {
            var win = new Window
            {
                Title = "Skype",
                Width = 360,
                Height = 140,
                CanResize = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Content = new TextBlock
                {
                    Text = "Work in progress.",
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = 16,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            _ = win.ShowDialog(this);
        }

        private void HeaderAvatar_Click(object sender, PointerReleasedEventArgs e)
        {
            if (vmodel.SelectedConversation is Group group)
                new GroupProfileWindow(group).Show(this);
            else
                Universal.ShowMessage("Profile for this conversation is still being built.", "Profile");
        }

        private void Participants_Click(object sender, PointerReleasedEventArgs e)
        {
            var group = vmodel.SelectedConversation as Group;
            if (group?.Members == null || group.Members.Length == 0)
                return;
            bool open = !ParticipantStrip.IsVisible || ParticipantStrip.Height < 20;
            if (open)
                ParticipantList.ItemsSource = group.Members;
            AnimateParticipants(open);
            e.Handled = true;
        }

        private void AnimateParticipants(bool open)
        {
            ParticipantStrip.IsVisible = true;
            ParticipantStrip.Transitions = new Transitions
            {
                new DoubleTransition
                {
                    Property = Layoutable.HeightProperty,
                    Duration = TimeSpan.FromMilliseconds(60),
                    Easing = new Avalonia.Animation.Easings.LinearEasing()
                }
            };
            ParticipantStrip.Height = open ? 41 : 0;
            if (!open)
            {
                DispatcherTimer.RunOnce(() =>
                {
                    if (ParticipantStrip.Height < 1)
                        ParticipantStrip.IsVisible = false;
                }, TimeSpan.FromMilliseconds(60));
            }
        }
        private void SendHover_Enter(object sender, PointerEventArgs e) => Fade(SendHoverIcon, 1, 270);
        private void SendHover_Leave(object sender, PointerEventArgs e) => Fade(SendHoverIcon, 0, 270);
        private void StatusArea_MouseEnter(object sender, PointerEventArgs e) { }
        private void StatusArea_MouseLeave(object sender, PointerEventArgs e) { }
        private void StripHover_Enter(object sender, PointerEventArgs e)
        {
            if ((sender as Control)?.Tag is Visual overlay)
                Fade(overlay, 1, FadeInMs(overlay));
        }

        private void StripHover_Leave(object sender, PointerEventArgs e)
        {
            if ((sender as Control)?.Tag is Visual overlay)
                Fade(overlay, 0, FadeOutMs(overlay));
        }

        private static int FadeInMs(Visual overlay)
        {
            switch ((overlay as Control)?.Name)
            {
                case "ClipHoverLayer": return 410;
                case "VideoHoverLayer":
                case "VoiceHoverLayer": return 370;
                case "EmojiHoverLayer": return 280;
                default: return 270;
            }
        }

        private static int FadeOutMs(Visual overlay)
        {
            switch ((overlay as Control)?.Name)
            {
                case "VideoHoverLayer":
                case "VoiceHoverLayer": return 310;
                case "AddHoverLayer": return 300;
                default: return 270;
            }
        }
        private bool _titleHover;

        private void TitleWash_Enter(object sender, PointerEventArgs e)
        {
            _titleHover = true;
            TitleEdit.IsVisible = true;
            Fade(TitleWashFill, 1, 180);
            Fade(TitleEdit, 1, 180);
        }

        private void TitleWash_Leave(object sender, PointerEventArgs e)
        {
            _titleHover = false;
            Fade(TitleWashFill, 0, 340);
            Fade(TitleEdit, 0, 340);
            HideTitleEditAfterFade();
        }

        private async void HideTitleEditAfterFade()
        {
            await Task.Delay(340);
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (!_titleHover)
                    TitleEdit.IsVisible = false;
            });
        }

        private void Wash_Enter(object sender, PointerEventArgs e)
        {
            Fade(NameWash, 1, 300);
        }

        private void Wash_Leave(object sender, PointerEventArgs e)
        {
            Fade(NameWash, 0, 270);
        }

        private static readonly IBrush EmojiHotBrush = new SolidColorBrush(Color.FromRgb(0x00, 0xAF, 0xF0));
        private Border _emojiHot;

        private void Pill_Enter(object sender, PointerEventArgs e)
        {
            Fade(PillOf(sender), 1, 300);
        }

        private void Pill_Leave(object sender, PointerEventArgs e)
        {
            Fade(PillOf(sender), 0, 270);
        }

        private static void Fade(Visual target, double to, int ms)
        {
            if (target == null)
                return;
            DoubleTransition opacity = null;
            if (target.Transitions != null)
            {
                foreach (var transition in target.Transitions)
                {
                    if (transition is DoubleTransition existing && existing.Property == Visual.OpacityProperty)
                    {
                        opacity = existing;
                        break;
                    }
                }
            }
            if (opacity == null)
            {
                opacity = new DoubleTransition { Property = Visual.OpacityProperty };
                if (target.Transitions == null)
                    target.Transitions = new Transitions { opacity };
                else
                    target.Transitions.Add(opacity);
            }
            opacity.Duration = TimeSpan.FromMilliseconds(ms);
            target.Opacity = to;
        }

        private static Avalonia.Controls.Shapes.Path PillOf(object sender)
        {
            if (sender is not Control control)
                return null;
            var grid = control.Parent as Grid ?? control as Grid;
            if (grid == null)
                return null;
            foreach (var child in grid.Children)
            {
                if (child is Avalonia.Controls.Shapes.Path path)
                    return path;
            }
            return null;
        }

        private void Window_Escape(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape || EmojiFlyout?.IsOpen != true)
                return;
            EmojiFlyout.IsOpen = false;
            e.Handled = true;
        }

        private void EmojiButton_Open(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;
            e.Handled = true;
            Dispatcher.UIThread.Post(() =>
            {
                if (EmojiFlyout != null)
                    EmojiFlyout.IsOpen = true;
            });
        }

        private void StyleEmojiGrid()
        {
            if (EmojiWrapPanel == null)
                return;
            foreach (var child in EmojiWrapPanel.Children)
            {
                if (child is not Border border)
                    continue;
                border.Width = 27;
                border.Height = 27;
                border.Margin = new Thickness(0);
                border.BorderThickness = new Thickness(2);
                border.CornerRadius = new CornerRadius(2);
                border.BorderBrush = Brushes.Transparent;
                border.Background = Brushes.Transparent;
                border.PointerEntered += EmojiCell_Enter;
            }
            if (EmojiWrapPanel.Children.Count > 0 && EmojiWrapPanel.Children[0] is Border first)
            {
                MarkEmojiHot(first);
                ShowEmojiPreview(first);
            }
        }

        private void EmojiCell_Enter(object sender, PointerEventArgs e)
        {
            if (sender is Border border)
            {
                border.Background = Brushes.Transparent;
                MarkEmojiHot(border);
                ShowEmojiPreview(border);
            }
        }

        private void MarkEmojiHot(Border border)
        {
            if (_emojiHot != null && _emojiHot != border)
                _emojiHot.BorderBrush = Brushes.Transparent;
            _emojiHot = border;
            if (border != null)
                border.BorderBrush = EmojiHotBrush;
        }

        private void ShowEmojiPreview(Border border)
        {
            if (border == null)
                return;
            string code = (border.Child as SliceControl)?.Tag as string ?? "";
            if (EmojiPreviewName != null)
                EmojiPreviewName.Text = code.Length == 0 ? "" : char.ToUpper(code[0]) + code.Substring(1);
            if (EmojiPreviewCode != null)
                EmojiPreviewCode.Text = code.Length == 0 ? "" : "(" + code + ")";
            if (EmojiPreviewHost == null)
                return;
            if (code.Length == 0)
            {
                EmojiPreviewHost.Content = null;
                return;
            }
            try
            {
                var slice = Formatter.MakeEmoji(code);
                slice.Width = 22;
                slice.Height = 20;
                EmojiPreviewHost.Content = new Viewbox
                {
                    Width = 44,
                    Height = 40,
                    Stretch = Stretch.Uniform,
                    Child = slice,
                };
            }
            catch
            {
                EmojiPreviewHost.Content = null;
            }
        }

        private void EmojiTabAll_Click(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;
            if (EmojiGridScroll != null)
                EmojiGridScroll.IsVisible = true;
            if (EmojiRecentEmpty != null)
                EmojiRecentEmpty.IsVisible = false;
        }

        private void EmojiTabRecent_Click(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;
            if (EmojiGridScroll != null)
                EmojiGridScroll.IsVisible = false;
            if (EmojiRecentEmpty != null)
                EmojiRecentEmpty.IsVisible = true;
        }

        private void StatusBadge_Click(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;
            if (StatusArea == null)
                return;
            object res = null;
            StatusArea.Resources.TryGetResource("StatusMenu", ActualThemeVariant, out res);
            if (res is not Avalonia.Controls.ContextMenu)
                StatusArea.TryFindResource("StatusMenu", ActualThemeVariant, out res);
            if (res is not Avalonia.Controls.ContextMenu menu)
                return;
            e.Handled = true;
            var host = StatusArea;
            Dispatcher.UIThread.Post(() =>
            {
                try
                {
                    menu.Placement = PlacementMode.BottomEdgeAlignedLeft;
                    menu.Open(host);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine("[Skype7] status menu: " + ex);
                }
            });
        }

        private void Chat_RightClick(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Right)
                return;
            e.Handled = true;
            Message message = MessageUnder(e.Source as Visual);
            var screen = this.PointToScreen(e.GetPosition(this));
            Dispatcher.UIThread.Post(() => ShowChatMenu(screen.X, screen.Y, message));
        }

        private void ConversationList_RightClick(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Right)
                return;
            e.Handled = true;
            var screen = this.PointToScreen(e.GetPosition(this));
            Dispatcher.UIThread.Post(() => ShowConversationMenu(screen.X, screen.Y));
        }

        private void Header_RightClick(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Right)
                return;
            e.Handled = true;
            var screen = this.PointToScreen(e.GetPosition(this));
            Dispatcher.UIThread.Post(() => ShowConversationMenu(screen.X, screen.Y));
        }

        private static Message MessageUnder(Visual node)
        {
            while (node != null)
            {
                if (node is Control control && control.DataContext is MessageGroup group && group.Messages.Count > 0)
                    return group.Messages[group.Messages.Count - 1];
                node = node.GetVisualParent();
            }
            return null;
        }

        private IntPtr WindowHandle()
        {
            return TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        }

        private void ShowChatMenu(int x, int y, Message message)
        {
            int command = NativeMenu.Show(WindowHandle(), x, y, new[]
            {
                NativeMenu.Item("Search with Bing", 1, false),
                NativeMenu.Sep(),
                NativeMenu.Item("Jump Back", 2),
                NativeMenu.Sep(),
                NativeMenu.Item("Copy Selection", 3, false),
                NativeMenu.Item("Copy Message", 4, message != null),
                NativeMenu.Item("Select All", 5),
                NativeMenu.Sep(),
                NativeMenu.Item("Move Bookmark Here", 6, message != null),
            });
            switch (command)
            {
                case 2:
                    Universal.NotImplemented("Jump Back");
                    break;
                case 4:
                    if (message != null)
                        vmodel.CopyMessage(message);
                    break;
                case 6:
                    if (message != null)
                        vmodel.MoveBookmark(message);
                    break;
            }
        }

        private void ShowConversationMenu(int x, int y)
        {
            var entries = new List<NativeMenu.Entry>
            {
                NativeMenu.Item("Call Group", 1),
                NativeMenu.Item("Video Call", 2),
                NativeMenu.Item("Send IM", 3),
                NativeMenu.Item("Send Video Message", 4),
                NativeMenu.Item("Send SMS Message", 5),
                NativeMenu.Item("Send Contacts...", 6),
                NativeMenu.Item("Send files...", 7),
                NativeMenu.Item("Share Screens...", 8),
                NativeMenu.Sep(),
                NativeMenu.Item("View Profile", 9, false),
                NativeMenu.Item("Change topic...", 10, false),
                NativeMenu.Item("Leave Conversation", 11, false),
                NativeMenu.Sep(),
                NativeMenu.Item("Add to Favorites", 12, false),
                NativeMenu.Item("Add to List", 13, false),
                NativeMenu.Item("Mark as Unread", 14, false),
                NativeMenu.Item("View Old Messages", 15, false),
                NativeMenu.Item("Save Group in Your Contacts", 16, false),
                NativeMenu.Sep(),
                NativeMenu.Item("Hide conversation", 17),
            };
            int command = NativeMenu.Show(WindowHandle(), x, y, entries.ToArray());
            if (command <= 0)
                return;
            string[] names =
            {
                "", "Call Group", "Video Call", "Send IM", "Send Video Message", "Send SMS Message",
                "Send Contacts", "Send files", "Share Screens", "View Profile", "Change topic",
                "Leave Conversation", "Add to Favorites", "Add to List", "Mark as Unread",
                "View Old Messages", "Save Group in Your Contacts", "Hide conversation",
            };
            if (command < names.Length)
                Universal.NotImplemented(names[command]);
        }

        #endregion

        #region Transcript selection

        TextBlock _selAnchor;
        int _selAnchorIndex;
        TextBlock _selEnd;
        int _selEndIndex;
        TranscriptSelectionOverlay _selectionOverlay;
        static readonly IBrush TranscriptHighlight = new SolidColorBrush(Color.FromRgb(0x00, 0x78, 0xD7));
        static readonly IBrush TranscriptSelectedText = Brushes.White;

        void HookTranscriptSelection()
        {
            if (ConversationItemsList == null)
                return;
            ConversationItemsList.AddHandler(PointerPressedEvent, TranscriptDown, RoutingStrategies.Tunnel);
            ConversationItemsList.AddHandler(PointerMovedEvent, TranscriptMove, RoutingStrategies.Tunnel);
            ConversationItemsList.AddHandler(PointerReleasedEvent, TranscriptUp, RoutingStrategies.Tunnel);
            AddHandler(KeyDownEvent, TranscriptCopy, RoutingStrategies.Tunnel);
            _selectionOverlay = new TranscriptSelectionOverlay(this);
            _selectionOverlay.IsHitTestVisible = false;
            Grid.SetRow(_selectionOverlay, Grid.GetRow(ConversationItemsList));
            Grid.SetRowSpan(_selectionOverlay, Grid.GetRowSpan(ConversationItemsList));
            _selectionOverlay.Margin = ConversationItemsList.Margin;
            if (ConversationItemsList.Parent is Grid grid)
                grid.Children.Add(_selectionOverlay);
        }

        void TranscriptDown(object sender, PointerPressedEventArgs e)
        {
            if (!e.GetCurrentPoint(ConversationItemsList).Properties.IsLeftButtonPressed)
                return;
            var blocks = TranscriptBlocks();
            TextBlock hit = HitTranscript(e.GetPosition(ConversationItemsList), blocks);
            if (hit == null)
            {
                _selAnchor = null;
                _selEnd = null;
                PaintTranscript();
                return;
            }
            _selAnchor = hit;
            _selAnchorIndex = IndexInBlock(hit, e.GetPosition(hit));
            _selEnd = hit;
            _selEndIndex = _selAnchorIndex;
            e.Pointer.Capture(ConversationItemsList);
            PaintTranscript();
        }

        void TranscriptMove(object sender, PointerEventArgs e)
        {
            if (e.Pointer.Captured != ConversationItemsList || _selAnchor == null)
                return;
            if (!e.GetCurrentPoint(ConversationItemsList).Properties.IsLeftButtonPressed)
                return;
            TextBlock hit = HitTranscript(e.GetPosition(ConversationItemsList), TranscriptBlocks());
            if (hit == null)
                return;
            _selEnd = hit;
            _selEndIndex = IndexInBlock(hit, e.GetPosition(hit));
            PaintTranscript();
        }

        void TranscriptUp(object sender, PointerReleasedEventArgs e)
        {
            if (e.Pointer.Captured == ConversationItemsList)
                e.Pointer.Capture(null);
        }

        void TranscriptCopy(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.C || (e.KeyModifiers & KeyModifiers.Control) == 0)
                return;
            var blocks = TranscriptBlocks();
            var parts = new List<string>();
            foreach (TextBlock block in blocks)
            {
                var range = RangeFor(block, blocks);
                if (range.length <= 0)
                    continue;
                string raw = SourceText(block);
                int start = Math.Clamp(range.start, 0, raw.Length);
                int length = Math.Clamp(range.length, 0, raw.Length - start);
                parts.Add(raw.Substring(start, length));
            }
            if (parts.Count == 0)
                return;
            TopLevel.GetTopLevel(this)?.Clipboard?.SetTextAsync(string.Join(Environment.NewLine, parts));
            e.Handled = true;
        }

        List<TextBlock> TranscriptBlocks()
        {
            var blocks = new List<TextBlock>();
            if (ConversationItemsList != null)
                WalkTranscript(ConversationItemsList, blocks);
            return blocks;
        }

        static void WalkTranscript(Visual node, List<TextBlock> blocks)
        {
            foreach (Visual child in node.GetVisualChildren())
            {
                if (child is TextBlock block && block.Tag as string == "transcript" && block.IsVisible)
                    blocks.Add(block);
                else
                    WalkTranscript(child, blocks);
            }
        }

        TextBlock HitTranscript(Point listPoint, List<TextBlock> blocks)
        {
            TextBlock nearest = null;
            double nearestDy = double.MaxValue;
            foreach (TextBlock block in blocks)
            {
                if (block.Bounds.Height <= 0)
                    continue;
                Point origin = block.TranslatePoint(new Point(0, 0), ConversationItemsList) ?? new Point(double.NaN, double.NaN);
                if (double.IsNaN(origin.X))
                    continue;
                var rect = new Rect(origin, block.Bounds.Size);
                if (rect.Contains(listPoint))
                    return block;
                double dy = listPoint.Y < rect.Top ? rect.Top - listPoint.Y : listPoint.Y - rect.Bottom;
                if (dy < nearestDy)
                {
                    nearestDy = dy;
                    nearest = block;
                }
            }
            return nearest;
        }

        int IndexInBlock(TextBlock block, Point local)
        {
            string text = SourceText(block);
            if (text.Length == 0)
                return 0;
            var layout = new TextLayout(
                text,
                new Typeface(block.FontFamily, block.FontStyle, block.FontWeight),
                block.FontSize,
                Brushes.Black,
                TextAlignment.Left,
                block.TextWrapping,
                block.TextTrimming,
                null,
                FlowDirection.LeftToRight,
                Math.Max(1, block.Bounds.Width),
                double.PositiveInfinity,
                double.NaN,
                0,
                0);
            int index = layout.HitTestPoint(local).TextPosition;
            return Math.Clamp(index, 0, text.Length);
        }

        static string SourceText(TextBlock block) => block.Text ?? "";

        void PaintTranscript()
        {
            _selectionOverlay?.InvalidateVisual();
        }

        (int start, int length) RangeFor(TextBlock block, List<TextBlock> blocks)
        {
            if (_selAnchor == null || _selEnd == null)
                return (0, 0);
            int a = blocks.IndexOf(_selAnchor);
            int b = blocks.IndexOf(_selEnd);
            int i = blocks.IndexOf(block);
            if (a < 0 || b < 0 || i < 0)
                return (0, 0);
            int anchorIndex = _selAnchorIndex;
            int endIndex = _selEndIndex;
            if (a > b || (a == b && anchorIndex > endIndex))
            {
                int swap = a;
                a = b;
                b = swap;
                int swapIndex = anchorIndex;
                anchorIndex = endIndex;
                endIndex = swapIndex;
            }
            string raw = SourceText(block);
            if (i < a || i > b)
                return (0, 0);
            if (a == b)
                return (anchorIndex, Math.Max(0, endIndex - anchorIndex));
            if (i == a)
                return (anchorIndex, Math.Max(0, raw.Length - anchorIndex));
            if (i == b)
                return (0, Math.Min(raw.Length, endIndex));
            return (0, raw.Length);
        }

        #endregion

        sealed class TranscriptSelectionOverlay : Control
        {
            readonly Main _main;

            public TranscriptSelectionOverlay(Main main)
            {
                _main = main;
            }

            public override void Render(DrawingContext context)
            {
                var blocks = _main.TranscriptBlocks();
                foreach (TextBlock block in blocks)
                {
                    var range = _main.RangeFor(block, blocks);
                    string raw = SourceText(block);
                    int start = Math.Clamp(range.start, 0, raw.Length);
                    int length = Math.Clamp(range.length, 0, raw.Length - start);
                    if (length <= 0 || block.Bounds.Width <= 1)
                        continue;
                    Point origin = block.TranslatePoint(new Point(0, 0), this) ?? new Point(double.NaN, double.NaN);
                    if (double.IsNaN(origin.X))
                        continue;
                    var layout = new TextLayout(
                        raw,
                        new Typeface(block.FontFamily, block.FontStyle, block.FontWeight),
                        block.FontSize,
                        TranscriptSelectedText,
                        TextAlignment.Left,
                        block.TextWrapping,
                        block.TextTrimming,
                        null,
                        FlowDirection.LeftToRight,
                        block.Bounds.Width,
                        double.PositiveInfinity,
                        double.NaN,
                        0,
                        0);
                    foreach (Rect rect in layout.HitTestTextRange(start, length))
                    {
                        var drawn = rect.Translate(new Vector(origin.X, origin.Y));
                        context.FillRectangle(TranscriptHighlight, drawn);
                        using (context.PushClip(new RoundedRect(drawn)))
                            layout.Draw(context, origin);
                    }
                }
            }
        }
    }
}
