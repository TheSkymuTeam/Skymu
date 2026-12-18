/*==========================================================*/
// Copyright ï¿½ The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
/*==========================================================*/
// Modification or redistribution of this code is governed
// by the terms set out in the GNU GPL 2.0 or later.
/*==========================================================*/
// License: https://www.skymu.app/licenses/gpl-2.0
// SPDX-License-Identifier: GPL-2.0-or-later
/*==========================================================*/

using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Skymu.AvaloniaTools;
using Skymu.Controls;
using Skymu.Converters;
using Skymu.Crossplatform;
using Skymu.Emoji;
using Skymu.Enumerations;
using Skymu.Formatting;
using Skymu.Forms;
using Skymu.Forms.Pages;
using Skymu.Helpers;
using Skymu.Infrastructure;
using Skymu.Preferences;
using Skymu.Sounds;
using Skymu.ViewModels;
using Skymu.WebServices;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Yggdrasil;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Skymu.Theming
{
    public abstract partial class MainWindowBase : Window, IMainWindowHolder
    {
        #region Parts
        protected T Part<T>(string name) where T : class
        {
            object found = NameScope.GetNameScope(this)?.Find(name);
            if (found is T t) return t;
            global::Avalonia.Controls.Control self = this.FindControl<global::Avalonia.Controls.Control>(name);
            if (self is T t2) return t2;

            string[] hosts = new[] { "ChatHost", "SidebarHost", "HomeHost", "RightPane" };
            foreach (string hostName in hosts)
            {
                global::Avalonia.Controls.Control host = this.FindControl<global::Avalonia.Controls.Control>(hostName);
                if (host == null)
                    continue;
                object found2 = NameScope.GetNameScope(host)?.Find(name);
                if (found2 is T t3) return t3;
                global::Avalonia.Controls.Control c2 = host.FindControl<global::Avalonia.Controls.Control>(name);
                if (c2 is T t4) return t4;
                foreach (global::Avalonia.Visual visual in host.GetVisualDescendants())
                {
                    if (visual is global::Avalonia.Controls.Control vc && vc.Name == name && vc is T t5)
                        return t5;
                }
            }

            foreach (global::Avalonia.Visual visual in this.GetVisualDescendants())
            {
                if (visual is global::Avalonia.Controls.Control c && c.Name == name && c is T t6)
                    return t6;
            }
            return null;
        }

        protected global::Avalonia.Controls.ContentControl HomeFrame => Part<global::Avalonia.Controls.ContentControl>(nameof(HomeFrame));
        protected global::Skymu.Controls.SliceControl btnContacts => Part<global::Skymu.Controls.SliceControl>(nameof(btnContacts));
        protected global::Skymu.Controls.SliceControl btnRecents => Part<global::Skymu.Controls.SliceControl>(nameof(btnRecents));
        protected global::Skymu.Controls.SliceControl btnServers => Part<global::Skymu.Controls.SliceControl>(nameof(btnServers));
        protected global::Skymu.Controls.SliceControl CallButton => Part<global::Skymu.Controls.SliceControl>(nameof(CallButton));
        protected global::Skymu.Controls.SliceControl CallDropdown => Part<global::Skymu.Controls.SliceControl>(nameof(CallDropdown));
        protected global::Skymu.Controls.SliceControl VideoCallButton => Part<global::Skymu.Controls.SliceControl>(nameof(VideoCallButton));
        protected global::Skymu.Controls.SliceControl SendMsgButton => Part<global::Skymu.Controls.SliceControl>(nameof(SendMsgButton));
        protected global::Skymu.Controls.SliceControl WifiButton => Part<global::Skymu.Controls.SliceControl>(nameof(WifiButton));
        protected global::Skymu.Controls.SliceControl PseudoSearchBox => Part<global::Skymu.Controls.SliceControl>(nameof(PseudoSearchBox));
        protected global::Skymu.Controls.SliceControl StatusIcon => Part<global::Skymu.Controls.SliceControl>(nameof(StatusIcon));
        protected global::Skymu.Controls.SliceControl close => Part<global::Skymu.Controls.SliceControl>(nameof(close));
        protected global::Skymu.Controls.SliceControl minimize => Part<global::Skymu.Controls.SliceControl>(nameof(minimize));
        protected global::Skymu.Controls.SliceControl maximize => Part<global::Skymu.Controls.SliceControl>(nameof(maximize));
        protected global::Skymu.Controls.SliceControl split => Part<global::Skymu.Controls.SliceControl>(nameof(split));
        protected global::Avalonia.Controls.Grid ChatArea => Part<global::Avalonia.Controls.Grid>(nameof(ChatArea));
        protected global::Avalonia.Controls.Grid ContentArea => Part<global::Avalonia.Controls.Grid>(nameof(ContentArea));
        protected global::Avalonia.Controls.Grid WindowArea => Part<global::Avalonia.Controls.Grid>(nameof(WindowArea));
        protected global::Avalonia.Controls.Grid FrameArea => Part<global::Avalonia.Controls.Grid>(nameof(FrameArea));
        protected global::Avalonia.Controls.Grid TitleBar => Part<global::Avalonia.Controls.Grid>(nameof(TitleBar));
        protected global::Avalonia.Controls.ContentControl ChatProfileArea => Part<global::Avalonia.Controls.ContentControl>(nameof(ChatProfileArea));
        protected global::Avalonia.Controls.ContentControl FillMessagePanelHost => Part<global::Avalonia.Controls.ContentControl>(nameof(FillMessagePanelHost));
        protected global::Avalonia.Controls.ContentControl FillWindowHost => Part<global::Avalonia.Controls.ContentControl>(nameof(FillWindowHost));
        protected global::Avalonia.Controls.Shapes.Rectangle ChatTopBarSplitter => Part<global::Avalonia.Controls.Shapes.Rectangle>(nameof(ChatTopBarSplitter));
        protected global::Avalonia.Controls.Shapes.Rectangle ContentBgTop => Part<global::Avalonia.Controls.Shapes.Rectangle>(nameof(ContentBgTop));
        protected global::Avalonia.Controls.Shapes.Rectangle ContentBgBottom => Part<global::Avalonia.Controls.Shapes.Rectangle>(nameof(ContentBgBottom));
        protected global::Avalonia.Controls.Shapes.Rectangle MenuBarDivider => Part<global::Avalonia.Controls.Shapes.Rectangle>(nameof(MenuBarDivider));
        protected global::Avalonia.Controls.ItemsControl ConversationItemsList => Part<global::Avalonia.Controls.ItemsControl>(nameof(ConversationItemsList));
        protected global::Avalonia.Controls.ListBox ConversationList => Part<global::Avalonia.Controls.ListBox>(nameof(ConversationList));
        protected global::Avalonia.Controls.TreeView ServersList => Part<global::Avalonia.Controls.TreeView>(nameof(ServersList));
        protected global::Avalonia.Controls.Primitives.Popup EmojiFlyout => Part<global::Avalonia.Controls.Primitives.Popup>(nameof(EmojiFlyout));
        protected global::Avalonia.Controls.WrapPanel EmojiWrapPanel => Part<global::Avalonia.Controls.WrapPanel>(nameof(EmojiWrapPanel));
        protected global::Avalonia.Controls.StackPanel MenuBarArea => Part<global::Avalonia.Controls.StackPanel>(nameof(MenuBarArea));
        protected global::Avalonia.Controls.StackPanel StatusArea => Part<global::Avalonia.Controls.StackPanel>(nameof(StatusArea));
        protected global::Avalonia.Controls.StackPanel TypingIndicator => Part<global::Avalonia.Controls.StackPanel>(nameof(TypingIndicator));
        protected global::Skymu.Controls.MainMenuBar MenuBar => Part<global::Skymu.Controls.MainMenuBar>(nameof(MenuBar));
        protected global::Avalonia.Controls.MenuItem MenubarStatusHolder => Part<global::Avalonia.Controls.MenuItem>(nameof(MenubarStatusHolder));
        protected global::Avalonia.Controls.MenuItem ExtrasMenu => Part<global::Avalonia.Controls.MenuItem>(nameof(ExtrasMenu));
        protected global::Avalonia.Controls.MenuItem GetExtrasMenuItem => Part<global::Avalonia.Controls.MenuItem>(nameof(GetExtrasMenuItem));
        protected global::Avalonia.Controls.TextBox MessageTextBox => Part<global::Avalonia.Controls.TextBox>(nameof(MessageTextBox));
        protected global::Avalonia.Controls.Border MessageWindow => Part<global::Avalonia.Controls.Border>(nameof(MessageWindow));
        protected global::Avalonia.Controls.TextBox SearchBox => Part<global::Avalonia.Controls.TextBox>(nameof(SearchBox));
        protected global::Avalonia.Controls.Image Spinner => Part<global::Avalonia.Controls.Image>(nameof(Spinner));
        protected private global::Avalonia.Controls.TextBlock TitleMain => Part<global::Avalonia.Controls.TextBlock>(nameof(TitleMain));
        protected global::Avalonia.Controls.TextBlock TypingIndicatorText => Part<global::Avalonia.Controls.TextBlock>(nameof(TypingIndicatorText));
        protected global::Avalonia.Controls.Control ProfileGrid => Part<global::Avalonia.Controls.Control>(nameof(ProfileGrid));
        protected Image TitleBarIcon => Part<Image>(nameof(TitleBarIcon));

        protected global::Avalonia.Controls.Grid SidebarTabs => Part<global::Avalonia.Controls.Grid>(nameof(SidebarTabs));
        protected RowDefinition ChatTopBarRow => ChatArea?.RowDefinitions[0];
        protected RowDefinition TopbarWindowRow => ChatArea?.RowDefinitions[1];
        protected RowDefinition ChatTopbarSplitterRow => ChatArea?.RowDefinitions[2];
        protected RowDefinition MessageWindowRow => ChatArea?.RowDefinitions[3];
        protected RowDefinition ChatButtonRow => ((Grid)MessageWindow?.Child)?.RowDefinitions[0];
        protected ColumnDefinition SidebarColumn => ContentArea?.ColumnDefinitions[0];
        protected ColumnDefinition SkypeSplitterColumn => ContentArea?.ColumnDefinitions[1];
        protected ColumnDefinition ContactsColumn => SidebarTabs?.ColumnDefinitions[0];
        protected ColumnDefinition ServersColumn => SidebarTabs?.ColumnDefinitions[1];
        protected ColumnDefinition RecentsColumn => SidebarTabs?.ColumnDefinitions[2];
        #endregion

        #region Variables

        // ViewModel
        protected MainViewModel vmodel;
        private PropertyChangedEventHandler _currentUserHandler;
        private bool _emojiPickerInitialized;

        // Other file-level variables
        private Enumerations.WindowChrome _currentFrame = Settings.WindowChrome;
        private Thickness OriginalWindowAreaMargin;
        private bool noCloseEvent;
        private ScrollViewer _conversationScrollViewer;
        private int _conversationScrollResolveAttempts;
        private bool _userScrolledUp = false;
        private Bitmap img_maximize,
            img_restore,
            img_split,
            img_join;
        private Dictionary<SliceControl, ColumnDefinition> buttonToColumn;
        private readonly List<Control> _chromeClickable = new List<Control>();
        private bool IsLoadingConversation => vmodel?.IsLoadingConversation ?? false;
        protected WindowType current_window = WindowType.Chat;
        private string PlaceholderTextMTB = string.Empty;
        private SliceControl _activeSidebarTab;
        private readonly Dictionary<string, string> _lastConversationByTab = new Dictionary<string, string>();
        private string _searchQuery = string.Empty;

        protected enum WindowType
        {
            Home,
            Chat,
        }

        public static readonly StyledProperty<string> WindowTitleProperty =
            AvaloniaProperty.Register<MainWindowBase, string>("WindowTitle");

        static MainWindowBase()
        {
            WindowTitleProperty.Changed.AddClassHandler<MainWindowBase>(
                (d, e) =>
                {
                    d.Title = (string)e.NewValue;
                }
            );
        }

        public string WindowTitle
        {
            get { return (string)GetValue(WindowTitleProperty); }
            set { SetValue(WindowTitleProperty, value); }
        }

        private readonly Bitmap sendBtnSmall = ImageHelper.Load(
            "Universal/main_msg-send-button.png"
        );
        private readonly Bitmap sendBtnFull = ImageHelper.Load(
            "Universal/main_msg-send-button-full.png"
        );

        protected Metadata SelectedContact;

        #endregion



        protected abstract void ShowHomeView();
        protected abstract void ShowChatView();
        protected abstract void ShowOwnName(string name);
        protected abstract void ShowLogin();

        protected virtual void ShowCreditText(string text) { }
        protected virtual Task GenerateHome() => Task.CompletedTask;
        protected virtual void OnUserCountUpdated(string text) { }
        protected virtual void OnServersUnsupported() { }
        protected virtual void OnConversationSelecting() { }

        #region Home and Chat window switching

        private void SetCallDropdownVisibility(bool visible)
        {
            if (CallDropdown != null)
                CallDropdown.IsVisible = visible;
        }

        private void ConfigureCallButton()
        {
            if (vmodel.SelectedConversation is Group)
            {
                VideoCallButton.IsVisible = true;
                CallButton.IsVisible = true;
                SetCallDropdownVisibility(true);
                CallButton.Text = Universal.Lang["sZAPBUTTON_CALLGROUP"];
            }
            else if (vmodel.SelectedConversation is ServerChannel s)
            {
                VideoCallButton.IsVisible = false;
                if (s.ChannelType == ChannelType.Voice)
                {
                    CallButton.IsVisible = true;
                    SetCallDropdownVisibility(true);
                    CallButton.Text = "Join voice channel";
                }
                else
                {
                    CallButton.IsVisible = false;
                    SetCallDropdownVisibility(false);
                }
            }
            else
            {
                VideoCallButton.IsVisible = true;
                CallButton.IsVisible = true;
                SetCallDropdownVisibility(true);
                CallButton.Text = Universal.Lang["sZAPBUTTON_CALL"];
            }

            CallButton.Width = double.NaN;
            CallButton.InvalidateMeasure();
            CallButton.UpdateLayout();
        }

        protected virtual void SetWindow(WindowType type, bool force = false)
        {
            ConfigureCallButton();

            if (type == current_window && !force)
                return;

            current_window = type;
            if (vmodel != null)
                vmodel.IsChatOpen = type == WindowType.Chat;
            switch (type)
            {
                case WindowType.Home:
                    ClearConversation();
                    ShowHomeView();

                    MessageWindowRow.Height = new GridLength(0);
                    ConversationList.SelectedItem = null;
                    SelectedContact = null;
                    ClearTreeSelection(ServersList);

                    MessageWindowRow.Height = new GridLength(0);

                    ChatTopBarSplitter.IsVisible = false;
                    ChatTopbarSplitterRow.MaxHeight = 0;
                    TWR_ORIGINAL_HEIGHT = TopbarWindowRow.Height.Value;
                    TopbarWindowRow.Height = new GridLength(1, GridUnitType.Star);
                    MessageWindowRow.Height = new GridLength(0);
                    TopbarWindowRow.MaxHeight = Double.PositiveInfinity;
                    break;

                case WindowType.Chat:
                    ShowChatView();

                    MessageWindowRow.Height = new GridLength(1, GridUnitType.Star);

                    ChatTopBarSplitter.IsVisible = true;
                    ChatTopbarSplitterRow.MaxHeight = CTR_ORIGINAL_MAXHEIGHT;
                    TopbarWindowRow.Height = new GridLength(TWR_ORIGINAL_HEIGHT);
                    TopbarWindowRow.MaxHeight = screen == null ? TWR_ORIGINAL_MAXHEIGHT : ChatArea.Height * 0.7;
                    if (location != null)
                        SetCallPageLocation(location);
                    break;
            }
        }

        #endregion

        #region Custom window logic

        private bool IsSkinned => TitleBar != null;

        protected virtual string AeroTitleFont => "Segoe UI";

        private IBrush GetBrush(string key)
        {
            Application.Current.TryGetResource(key, ActualThemeVariant, out var resource);
            return (IBrush)resource;
        }

        private bool SidebarTabUnreadEnabled =>
            Universal.Theme == "Skype4"
            || Universal.Theme == "Skype5"
            || Universal.Theme == "Skype6";

        private bool SidebarTabUnreadSourceEnabled =>
            Universal.Theme == "Skype5" || Universal.Theme == "Skype6";

        private readonly List<Conversation> _trackedUnreadConversations =
            new List<Conversation>();
        private readonly Dictionary<SliceControl, Bitmap> _sidebarTabOriginalSources =
            new Dictionary<SliceControl, Bitmap>();
        private readonly Dictionary<SliceControl, Bitmap> _sidebarTabUnreadSources =
            new Dictionary<SliceControl, Bitmap>();
        private readonly Dictionary<SliceControl, IBrush> _sidebarTabOriginalTextColors =
            new Dictionary<SliceControl, IBrush>();
        private readonly Dictionary<SliceControl, IBrush> _sidebarTabOriginalTextPressedColors =
            new Dictionary<SliceControl, IBrush>();

        public void UpdateSidebarTabUnread()
        {
            if (!SidebarTabUnreadEnabled)
                return;

            SyncTrackedUnreadConversations();

            int conversationCount = vmodel?.ConversationList?.Count(c =>
                c != null && c.UnreadCount > 0
            ) ?? 0;
            int serverCount = CountUnreadServerChannels();

            SetSidebarTabUnread(
                btnRecents,
                Part<Border>(nameof(btnRecents) + "Unread"),
                conversationCount,
                "Themeable/main_recents-unread.png"
            );
            SetSidebarTabUnread(
                btnServers,
                Part<Border>(nameof(btnServers) + "Unread"),
                serverCount,
                "Themeable/main_servers-unread.png"
            );
        }

        private int CountUnreadServerChannels()
        {
            if (vmodel?.ServerList == null)
                return 0;

            int count = 0;
            foreach (Server server in vmodel.ServerList)
            {
                if (server?.Channels == null)
                    continue;
                count += server.Channels.Count(c => c != null && c.UnreadCount > 0);
            }
            return count;
        }

        private void SetSidebarTabUnread(
            SliceControl tab,
            Border bubble,
            int count,
            string unreadSourcePath
        )
        {
            bool unread = count > 0;
            bool selected =
                tab != null
                && (
                    ReferenceEquals(_activeSidebarTab, tab)
                    || tab.GetState() == ButtonVisualState.Pressed
                );
            bool unreadTabSource =
                unread && !selected && SidebarTabUnreadSourceEnabled;

            if (bubble != null)
            {
                bubble.IsVisible = unread && !unreadTabSource;
                if (bubble.Child is TextBlock text)
                    text.Text = count.ToString();
                bubble.Background = Universal.Theme == "Skype6" && bubble.Name == "btnRecentsUnread"
                    ? GetBrush("Unread.Badge.Foreground")
                    : GetBrush("Unread.Badge.Background");
                if (bubble.Child is TextBlock bubbleText)
                    bubbleText.Foreground = GetBrush("Text.VeryLowContrast");
            }

            if (tab != null && SidebarTabUnreadSourceEnabled)
                SetSidebarTabSource(tab, unreadTabSource, unreadSourcePath);
        }

        private void SetSidebarTabSource(
            SliceControl tab,
            bool unread,
            string unreadSourcePath
        )
        {
            if (!_sidebarTabOriginalSources.TryGetValue(tab, out Bitmap original))
            {
                original = tab.Source;
                _sidebarTabOriginalSources[tab] = original;
            }

            Bitmap target;
            if (unread)
            {
                if (!_sidebarTabUnreadSources.TryGetValue(tab, out Bitmap unreadSource))
                {
                    unreadSource = ImageHelper.Load(unreadSourcePath);
                    _sidebarTabUnreadSources[tab] = unreadSource;
                }
                target = unreadSource;
            }
            else
            {
                target = original;
            }

            if (!ReferenceEquals(tab.Source, target))
                tab.Source = target;

            if (!_sidebarTabOriginalTextColors.TryGetValue(tab, out IBrush originalTextColor))
            {
                originalTextColor = tab.TextColor;
                _sidebarTabOriginalTextColors[tab] = originalTextColor;
            }
            if (!_sidebarTabOriginalTextPressedColors.TryGetValue(tab, out IBrush originalTextPressedColor))
            {
                originalTextPressedColor = tab.TextColorPressed;
                _sidebarTabOriginalTextPressedColors[tab] = originalTextPressedColor;
            }

            IBrush textColor = unread ? Brushes.White : originalTextColor;
            IBrush textPressedColor = unread ? Brushes.White : originalTextPressedColor;
            if (tab.TextColorPressed != textPressedColor)
                tab.TextColorPressed = textPressedColor;
            if (tab.TextColor != textColor)
                tab.TextColor = textColor;
            tab.SetState(tab.GetState());
        }

        private void SyncTrackedUnreadConversations()
        {
            foreach (Conversation conversation in _trackedUnreadConversations)
                conversation.PropertyChanged -= OnTrackedUnreadPropertyChanged;
            _trackedUnreadConversations.Clear();

            if (vmodel?.ConversationList != null)
                _trackedUnreadConversations.AddRange(
                    vmodel.ConversationList.Where(c => c != null)
                );

            if (vmodel?.ServerList != null)
            {
                foreach (Server server in vmodel.ServerList)
                {
                    if (server?.Channels == null)
                        continue;
                    _trackedUnreadConversations.AddRange(
                        server.Channels.Where(c => c != null)
                    );
                }
            }

            foreach (Conversation conversation in _trackedUnreadConversations)
                conversation.PropertyChanged += OnTrackedUnreadPropertyChanged;
        }

        private void OnTrackedUnreadPropertyChanged(
            object sender,
            PropertyChangedEventArgs e
        )
        {
            if (e.PropertyName == nameof(Conversation.UnreadCount) || e.PropertyName == null)
                UpdateSidebarTabUnread();
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property == WindowStateProperty)
                Window_StateChanged(this, EventArgs.Empty);
        }


        public void InitializeWindowFrame()
        {
            if (_currentFrame == WindowChrome.SkypeXP || _currentFrame == WindowChrome.Acrylic) // using Skymu's custom border
            {
                // avalonia extend the window frame into the client area
                ExtendClientAreaToDecorationsHint = true;
                TitleBar.PointerPressed += TitleBar_PointerPressed;
                SetClickable(TitleBarIcon, close, minimize, maximize, split);
                TitleMain.IsVisible = true;
                if (_currentFrame == Enumerations.WindowChrome.Acrylic) // switch configuration from SkypeXP to Acrylic
                {
                    // to have transparency
                    TitleBar.Background = Brushes.Transparent;
                    TransparencyLevelHint = new[] { WindowTransparencyLevel.AcrylicBlur };
                    // acrylic tint
                    this.Background = new SolidColorBrush(Color.FromArgb(0x60, 0x74, 0xA3, 0xD2));
                    // Titlebar font styling
                    TitleMain.FontFamily = new FontFamily(AeroTitleFont);
                    TitleMain.FontWeight = FontWeight.Normal;
                    TitleMain.FontSize = 12;
                    TitleMain.Foreground = Brushes.White;
                    TitleBarIcon.Margin = new Thickness(8, 5, 0, 0);
                }

                img_maximize = GenerateTitlebarButtonImage("maximize", _currentFrame);
                img_restore = GenerateTitlebarButtonImage("restore", _currentFrame);
                img_split = GenerateTitlebarButtonImage("split", _currentFrame);
                img_join = GenerateTitlebarButtonImage("join", _currentFrame);

                close.Source = GenerateTitlebarButtonImage("close", _currentFrame);
                maximize.Source = img_maximize;
                minimize.Source = GenerateTitlebarButtonImage("minimize", _currentFrame);
                split.Source = _chatSplit ? img_join : img_split;
            }

            else // NOT using the custom border
            {
                SystemDecorations = SystemDecorations.Full;
                TitleBar.IsVisible = false;
                WindowArea.Margin = new Thickness(0);
                if (_currentFrame == WindowChrome.SkypeAero) // oh my aeros
                {
                    new SkypeAeroFrame(this).Apply();
                }
            }
        }
        



        private DropShadowEffect CreateDropShadow(string color)
        {
            Application.Current.TryGetResource(color, ActualThemeVariant, out var resource);
            return new DropShadowEffect()
            {
                Color = (Color)resource,
                BlurRadius = 15,
                OffsetX = 0,
                OffsetY = 0,
                Opacity = 1,
            };
        }

        private void SetClickable(params IInputElement[] buttons)
        {
            foreach (var b in buttons)
                if (b is Control c)
                    _chromeClickable.Add(c);
        }

        private void TitleBar_PointerPressed(object sender, PointerPressedEventArgs e)
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                return;

            if (e.Source is Visual source)
                foreach (var c in _chromeClickable)
                    if (ReferenceEquals(c, source) || c.IsVisualAncestorOf(source))
                        return;

            if (e.ClickCount == 2)
                WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            else
                BeginMoveDrag(e);
        }

        private void HandleWindowStateChanged()
        {
            if (OriginalWindowAreaMargin.Top != 0)
            {
                if (WindowState == WindowState.Maximized)
                {
                    maximize.Source = img_restore;
                    FrameArea.Margin = new Thickness(0, 5, 0, 0);
                    Thickness ReducedWinAreaMargin = new Thickness(
    OriginalWindowAreaMargin.Left,
    OriginalWindowAreaMargin.Top - 4,
    OriginalWindowAreaMargin.Right,
    OriginalWindowAreaMargin.Bottom);
                    WindowArea.Margin = ReducedWinAreaMargin;
                }
                else
                {
                    maximize.Source = img_maximize;
                    FrameArea.Margin = new Thickness(0);
                    WindowArea.Margin = OriginalWindowAreaMargin;
                }
            }
        }

        private void HandleWindowButtonEnter(SliceControl button)
        {
            if (button != null && _currentFrame != WindowChrome.SkypeXP)
            {
                if (button.Name == "close")
                {
                    button.Effect = CreateDropShadow("WindowFrame.Button.Close.Glow");
                }
                else
                {
                    button.Effect = CreateDropShadow("WindowFrame.Button.Generic.Glow");
                }
            }
        }

        private void HandleWindowButtonLeave(SliceControl button)
        {
            if (vmodel.IsWindowActive)
            {
                if (button != null)
                {
                    button.Effect = null;
                }
            }
            else if (!vmodel.IsWindowActive)
            {
                button.Effect = null;
            }
        }

        private void FillSolid()
        {
            ContentBgTop.Fill = GetBrush("Background");
            ContentBgBottom.Fill = GetBrush("Background");
            if (_currentFrame != Enumerations.WindowChrome.Native) MenuBar.Background = GetBrush("Background");
            MenuBarDivider.Fill = GetBrush("Card.Border");
            MenuBarArea.Background = GetBrush("Background");
            if (_currentFrame == Enumerations.WindowChrome.SkypeXP)
            {
                TitleBar.Background = GetBrush("Background");
                this.Background = GetBrush("Background");
            }
        }

        private void HandleWindowActivated()
        {
            if (vmodel != null)
            {
                vmodel.IsWindowActive = true;
                vmodel.OnWindowActivated();
            }

            if (!IsSkinned)
                return;

            foreach (var button in new[] { close, minimize, maximize, split })
            {
                button.DefaultIndex = 0;
            }

            if (Settings.FallbackFillColors)
            {
                FillSolid();
                return;
            }

            ContentBgTop.Fill = GetBrush("Active.Window");
            ContentBgBottom.Fill = GetBrush("Active.Background");
            if (_currentFrame != Enumerations.WindowChrome.Native) MenuBar.Background = GetBrush("Active.Menubar");
            if (_currentFrame != Enumerations.WindowChrome.Native) MenuBarDivider.Fill = GetBrush("Active.Background");

            if (_currentFrame == Enumerations.WindowChrome.SkypeXP)
            {
                TitleBar.Background = GetBrush("Active.Titlebar");
                this.Background = GetBrush("Active.Background");
            }
        }

        private void HandleWindowDeactivated()
        {
            if (vmodel != null)
                vmodel.IsWindowActive = false;


            if (!IsSkinned)
                return;

            foreach (var button in new[] { close, minimize, maximize, split })
            {
                button.DefaultIndex = 3;
            }

            if (Settings.FallbackFillColors)
            {
                FillSolid();
                return;
            }

            ContentBgTop.Fill = GetBrush("Inactive.Window");
            ContentBgBottom.Fill = GetBrush("Inactive.Background");
            if (_currentFrame != Enumerations.WindowChrome.Native) MenuBar.Background = GetBrush("Inactive.Menubar");
            if (_currentFrame != Enumerations.WindowChrome.Native) MenuBarDivider.Fill = GetBrush("Inactive.Background");

            if (_currentFrame == Enumerations.WindowChrome.SkypeXP)
            {
                TitleBar.Background = GetBrush("Inactive.Titlebar");
                this.Background = GetBrush("Inactive.Background");
            }
        }

        private void HandleWindowButtonClick(SliceControl button)
        {
            if (button != null)
            {
                switch (button.Name)
                {
                    case "close":
                        Close();
                        break;
                    case "split":
                        ToggleSplitWindow();
                        break;
                    case "minimize":
                        WindowState = WindowState.Minimized;
                        break;
                    case "maximize":
                        if (WindowState == WindowState.Normal)
                            WindowState = WindowState.Maximized;
                        else
                            WindowState = WindowState.Normal;
                        break;
                }
            }
        }

        #endregion

        #region Skymu Home

        private global::Skymu.Forms.SkypeHome _home;


        protected void AttachHome(global::Skymu.Forms.SkypeHome home)
        {
            DetachHome();
            _home = home;

            home.ContactClicked += Home_ContactClicked;

            HomeFrame.Content = home;
        }

        private void DetachHome()
        {
            if (_home == null) return;

            _home.ContactClicked -= Home_ContactClicked;
            _home.Dispose();
            _home = null;
        }

        private void Home_ContactClicked(object sender, DirectMessage dm)
        {
            SelectedContact = dm;
            ConversationList.SelectedItem = ConversationList.Items
                .OfType<DirectMessage>()
                .FirstOrDefault(c => c.Identifier == dm.Identifier);
            HandleConversationSelection(dm);
        }

        #endregion

        #region Initialization and closing

        protected virtual void InitializeMenuBar()
        {
            if (_currentFrame == Enumerations.WindowChrome.Native) MenuBarDivider.IsVisible = false;
        }



        protected void InitializeMainWindow(SkymuSession session)
        {
            noCloseEvent = false;

            if (Universal.Theme == "Skype7" || Universal.Theme == "Skype6")
                _currentFrame = Enumerations.WindowChrome.Native;

            AvaloniaHelpers.SetMainWindow(this);

            vmodel = new MainViewModel();
            this.DataContext = vmodel;

            vmodel.UserCountUpdated += text =>
            {
                Dispatcher.UIThread.Invoke(() => OnUserCountUpdated(text));
            };

            vmodel.ApplySession(session);

            Activated += Window_Activated;
            Deactivated += Window_Deactivated;

            vmodel.ConversationList.CollectionChanged += (s, e) => UpdateSidebarTabUnread();
            vmodel.ServerList.CollectionChanged += (s, e) => UpdateSidebarTabUnread();
            UpdateSidebarTabUnread();

            vmodel.SignOutRequested += (s, e) =>
            {
                ShowLogin();
                noCloseEvent = true;
                Close();
            };

            vmodel.ConversationItemChanged += (s, e) =>
            {
                if (!IsLoadingConversation && !_userScrolledUp)
                    _conversationScrollViewer?.ScrollToEnd();
            };

            vmodel.CompactRecentsRefreshRequested += (s, e) =>
            {
                if (ConversationList.IsVisible == true
                && ConversationList.ItemTemplate
                    is CompactRecentsTemplateSelector
            )
                {
                    ConfigureCompactRecentsList();
                }
                UpdateSidebarTabUnread();
            };

            vmodel.ConversationChanged += async (s, e) =>
            {
                UpdateSidebarTabUnread();
                if (!(s is Conversation sc)) return;
                RememberConversation(sc);
                DirectMessage sdm = null;
                if (sc is DirectMessage)
                    sdm = sc as DirectMessage;
                bool found = false;
                foreach (var item in ConversationList.Items)
                    if (item is Conversation c && c.Identifier == sc.Identifier)
                    { ConversationList.SelectedItem = item as Conversation; found = true; break; }
                if (!found && !string.IsNullOrEmpty(_searchQuery))
                {
                    SearchBox.Text = string.Empty;
                    SearchBox.Tag = null;
                    _searchQuery = string.Empty;
                    await ApplySearchFilter();
                    foreach (var item in ConversationList.Items)
                        if (item is Conversation c && c.Identifier == sc.Identifier)
                        { ConversationList.SelectedItem = item as Conversation; found = true; break; }
                }
                if (!found)
                {
                    if (_activeSidebarTab?.Name == "btnContacts")
                        await SelectTab(btnRecents);
                    else
                        await SelectTab(btnContacts);
                    foreach (var item in ConversationList.Items)
                        if (item is Conversation c && c.Identifier == sc.Identifier)
                        { ConversationList.SelectedItem = item as Conversation; break; }
                }
                if (sc is Group group)
                    _ = AvatarHydrator.HydrateGroup(vmodel.Database, group);
                _ = SetConversation();
            };

            ConversationList.ContainerPrepared += (s, e) =>
            {
                if (e.Container is ListBoxItem item)
                {
                    bool isHeader = item.DataContext is DateHeaderItem;
                    item.IsEnabled = !isHeader;
                    item.Focusable = !isHeader;
                    if (item.DataContext is DirectMessage dm)
                        vmodel.EnsureDirectMessageAvatarHydrated(dm);
                    else if (item.DataContext is Group group)
                        vmodel.EnsureAvatarHydrated(group);
                }
            };

            ServersList.ContainerPrepared += (s, e) =>
            {
                if (e.Container is TreeViewItem item)
                {
                    item.IsExpanded = !string.IsNullOrEmpty(_searchQuery);
                    if (item.DataContext is Server server)
                        vmodel.EnsureAvatarHydrated(server);
                    else if (item.DataContext is ServerChannel channel)
                    {
                        Server parent = vmodel.ServerList?.FirstOrDefault(s => s.Identifier == channel.ParentServerID);
                        if (parent != null)
                            vmodel.EnsureAvatarHydrated(parent);
                    }
                }
            };

            vmodel.SpeedTestIconUpdated += uri =>
            {
                Dispatcher.UIThread.Invoke(() => WifiButton.Source = ImageHelper.Load(uri));
            };

            vmodel.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(MainViewModel.TypingText))
                    Dispatcher.UIThread.Invoke(() => TypingIndicatorText.Text = vmodel.TypingText);
                else if (e.PropertyName == nameof(MainViewModel.IsTypingVisible))
                    Dispatcher.UIThread.Invoke(() =>
                        TypingIndicator.IsVisible = vmodel.IsTypingVisible
                            ? true
                            : false
                    );
                else if (e.PropertyName == nameof(MainViewModel.ReplyTarget))
                    Dispatcher.UIThread.Post(() =>
                    {
                        if (vmodel.HasReplyTarget)
                            MessageTextBox.Focus();
                    });
                else if (e.PropertyName == nameof(MainViewModel.EditTarget))
                    Dispatcher.UIThread.Post(() =>
                    {
                        if (vmodel.EditTarget != null)
                        {
                            RemovePlaceholder(MessageTextBox);
                            MessageTextBox.Text = vmodel.EditTarget.Text ?? string.Empty;
                            MessageTextBox.CaretIndex = MessageTextBox.Text.Length;
                            MessageTextBox.Focus();
                            if (SendMsgButton != null) SendMsgButton.IsEnabled = CheckIfMessageSendable(MessageTextBox);
                        }
                    });
            };

            if (IsSkinned)
                InitializeWindowFrame();

            EmojiFlyout.Opened += (s, e) =>
            {
                InitializeEmojiPicker();
                SetEmojiPickerAnimation(true);
            };
            EmojiFlyout.Closed += (s, e) => SetEmojiPickerAnimation(false);

            MessageTextBox.AddHandler(KeyDownEvent, MessageTextBox_PreviewKeyDown, RoutingStrategies.Tunnel);
            AddHandler(KeyDownEvent, Window_PreviewKeyDown, RoutingStrategies.Tunnel);

            InitializeMentionMenu();

            this.PointerReleased += MouseRelease;
            ServersList.AddHandler(
    PointerReleasedEvent,
    (object s, PointerReleasedEventArgs e) =>
    {
        if (e.InitialPressMouseButton != MouseButton.Left) return;
        TreeViewItem item = FindServerTreeViewItem(e.Source);
        if (item == null) return;
        _ = HandleServerItemSelectionPublic(item.DataContext);
    },
    RoutingStrategies.Bubble
);
            this.SizeChanged += Main_SizeChanged;
            buttonToColumn = new Dictionary<SliceControl, ColumnDefinition>
            {
                { btnContacts, ContactsColumn },
                { btnServers, ServersColumn },
                { btnRecents, RecentsColumn },
            };
            StartSpinnerAnimation();
            _ = SelectTab(btnRecents);
            SetPlaceholder(SearchBox, Universal.Lang["sCONTACT_QF_HINT"]);

            if (!Universal.Plugin.SupportsServers)
            {
                btnServers.IsVisible = false;
                ServersColumn.Width = new GridLength(0);
                OnServersUnsupported();
            }

            vmodel.SubscribeTypingIndicator();

            CTR_ORIGINAL_MAXHEIGHT = ChatTopBarRow.MaxHeight;
            TWR_ORIGINAL_MAXHEIGHT = TopbarWindowRow.MaxHeight;
            SetWindow(WindowType.Home);
            UpdateMessageSendButtonState();

            Settings.Default.PropertyChanged += RefreshCreds;
            Universal.Lang.PropertyChanged += RefreshCreds;
            RefreshCreds();

            Opened += (s, e) =>
            {
                InitializeMenuBar();

                if (Settings.SaveWindowPosition && Settings.Width >= 0.0)
                {
                    this.Position = new PixelPoint((int)Settings.X, (int)Settings.Y);
                    this.Width = Settings.Width;
                    this.Height = Settings.Height;
                    this.WindowState = Settings.Maximized ? WindowState.Maximized : this.WindowState;
                    SidebarColumn.Width = new GridLength(Settings.ConvListWidth);
                }
                OnSidebarResized();
            };

            _ = FinalizeSessionUiAsync();
        }

        private async Task FinalizeSessionUiAsync()
        {
            try
            {
                ShowOwnName(Universal.CurrentUser.DisplayName);
                if (StatusIcon != null)
                    StatusIcon.DefaultIndex = MainViewModel.GetIntFromStatus(
                        Universal.CurrentUser.ConnectionStatus
                    );
                if (ProfileGrid != null)
                    ProfileGrid.DataContext = Universal.CurrentUser;
                await RefreshSidebarAfterDataLoad();
                SubscribeSidebarCollectionChanges();
                try
                {
                    await GenerateHome();
                }
                catch (Exception homeEx)
                {
                    Debug.WriteLine("[Skymu] GenerateHome failed: " + homeEx);
                }
                SetWindow(WindowType.Home);
                // this is the TM (trademark) symbol, not the (C) (copyright) symbol
                WindowTitle = Settings.BrandingName + "™ - " + Universal.CurrentUser.Username;
                Title = WindowTitle;
                if (Settings.CheckSpeedOnStartup)
                    vmodel.RunSpeedTestCommand.Execute(null);
                _currentUserHandler = (ss, ee) =>
                {
                    if (ee.PropertyName == nameof(User.ConnectionStatus) && StatusIcon != null)
                        Dispatcher.UIThread.Invoke(() => StatusIcon.DefaultIndex = MainViewModel.GetIntFromStatus(Universal.CurrentUser.ConnectionStatus));
                };
                Universal.CurrentUser.PropertyChanged += _currentUserHandler;
                if (ExtrasMenu != null && Universal.Plugin is IExtras iep)
                {
                    iep.ExtraConfigurations.CollectionChanged += (ss, ee) => RefreshExtras();
                    RefreshExtras();
                }
                Main_SizeChanged(null, null);
            }
            catch (Exception ex)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    Universal.RequestLoginSpinnerOff?.Invoke();
                    Universal.ExceptionHandler(ex);
                });
            }
        }

        private void StartSpinnerAnimation()
        {
            if (Spinner == null) return;
            var transform = new RotateTransform();
            Spinner.RenderTransform = transform;
            Spinner.RenderTransformOrigin = RelativePoint.Center;
            var animation = new Animation
            {
                Duration = TimeSpan.FromSeconds(2.133333),
                IterationCount = IterationCount.Infinite,
                Children =
        {
            new KeyFrame { Cue = new Cue(0.0), Setters = { new Setter(RotateTransform.AngleProperty, 0.0) } },
            new KeyFrame { Cue = new Cue(1.0), Setters = { new Setter(RotateTransform.AngleProperty, 360.0) } },
        },
            };
            _ = animation.RunAsync(Spinner);
        }


        private static TreeViewItem FindServerTreeViewItem(object source)
        {
            if (source is TreeViewItem item)
                return item;

            if (source is Visual visual)
            {
                item = visual.GetVisualAncestors().OfType<TreeViewItem>().FirstOrDefault();
                if (item != null)
                    return item;
            }

            if (source is StyledElement element)
            {
                while (element != null)
                {
                    if (element is TreeViewItem treeItem)
                        return treeItem;
                    element = element.Parent;
                }
            }

            return null;
        }

        private async Task HandleServerItemSelectionPublic(object data)
        {
            try
            {
                await HandleServerItemSelection(data);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[Skymu] Server item selection failed: " + ex);
                Dispatcher.UIThread.Post(() => Universal.ExceptionHandler(ex));
            }
        }

        #endregion

        protected virtual void OnTabSelecting(SliceControl tab_to_select) { }
        protected virtual void OnTabSelected(SliceControl tab_to_select) { }
        protected virtual bool ResizesTabColumns => true;
        protected virtual void OnSidebarResized() { }

        #region Sidebar tab selection and population


        internal void OpenImage_Click(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left) return;
            var context = (sender as Image)?.DataContext;
            var message = context as Message ?? (context as Skymu.Skype7.MessageGroup)?.FirstMessage;
            if (message != null)
                Universal.ActiveViewModel.OpenImageCommand.Execute(message.Attachments);
        }

        private async void HandleConversationSelection(object selected_item)
        {
            if (selected_item == null)
                return;

            ChatArea.DataContext = selected_item;
            vmodel.SelectedConversation = (Conversation)selected_item;
            vmodel.MarkConversationRead(vmodel.SelectedConversation);
            RememberConversation(vmodel.SelectedConversation);
            if (selected_item is Group group)
                _ = AvatarHydrator.HydrateGroup(vmodel.Database, group);
            await SetConversation();
        }

        internal async Task HandleServerItemSelection(object value)
        {
            if (value is CategoryHeaderItem)
                return;

            ChatArea.DataContext = value;

            if (value is ServerChannel channel)
            {
                vmodel.SelectedConversation = channel;
                vmodel.MarkConversationRead(channel);
                RememberConversation(channel);
                await SetConversation();
            }
        }

        public async Task ActivateFromNotification(string conversationId, string messageId)
        {
            if (Dispatcher.UIThread.CheckAccess())
                await NavigateFromNotification(conversationId, messageId);
            else
                await Dispatcher.UIThread.InvokeAsync(() => NavigateFromNotification(conversationId, messageId));
        }

        private async Task NavigateFromNotification(string conversationId, string messageId)
        {
            if (WindowState == WindowState.Minimized)
                WindowState = WindowState.Normal;
            Show();
            Activate();

            if (string.IsNullOrEmpty(conversationId))
                return;

            Conversation conversation = FindConversationForNotification(conversationId);
            if (conversation == null)
                return;

            ChatArea.DataContext = conversation;
            if (conversation is ServerChannel channel)
            {
                if (_activeSidebarTab?.Name != "btnServers")
                    await SelectTab(btnServers);
                vmodel.SelectedConversation = channel;
                vmodel.MarkConversationRead(channel);
                RememberConversation(channel);
                await SetConversation();
                TryScrollToConversationItem(messageId);
            }
            else
            {
                if (ConversationList != null && conversation is not null)
                    ConversationList.SelectedItem = conversation;
                vmodel.SelectedConversation = conversation;
                vmodel.MarkConversationRead(conversation);
                RememberConversation(conversation);
                await SetConversation();
                TryScrollToConversationItem(messageId);
            }

            await vmodel.FlashMessage(messageId);
        }

        private Conversation FindConversationForNotification(string conversationId)
        {
            Conversation conversation = vmodel.ConversationList?.FirstOrDefault(c => c.Identifier == conversationId);
            if (conversation != null)
                return conversation;

            conversation = vmodel.ContactList?.FirstOrDefault(c => c.Identifier == conversationId);
            if (conversation != null)
                return conversation;

            return vmodel.ServerList?
                .SelectMany(s => s.Channels ?? Enumerable.Empty<ServerChannel>())
                .FirstOrDefault(c => c.Identifier == conversationId);
        }

        private void TryScrollToConversationItem(string messageId)
        {
            if (string.IsNullOrEmpty(messageId) || ConversationItemsList == null)
                return;

            object match = (ConversationItemsList.ItemsSource as System.Collections.IEnumerable)
                ?.Cast<object>()
                .FirstOrDefault(item =>
                    item is ConversationItem conversationItem && conversationItem.Identifier == messageId
                    || item is Skymu.Skype7.MessageGroup group
                        && group.Messages.Any(m => m.Identifier == messageId)
                );
            if (match == null)
                return;
            ConversationItemsList.ScrollIntoView(match);
        }

        private async Task RefreshSidebarAfterDataLoad()
        {
            int contacts = vmodel.ContactList?.Count ?? 0;
            int recents = vmodel.ConversationList?.Count ?? 0;
            var line = $"[Skymu.Sidebar] After InitSidebar: contacts={contacts} conversations={recents}";
            Debug.WriteLine(line);
            Trace.WriteLine(line);

            SliceControl pick = btnRecents;
            if (recents > 0 && btnRecents != null)
                pick = btnRecents;
            else if (contacts > 0 && btnContacts != null)
                pick = btnContacts;
            else if (btnRecents != null)
                pick = btnRecents;

            if (pick != null)
                await SelectTab(pick);

            line =
                $"[Skymu.Sidebar] Tab={pick?.Name} ItemsSourceCount={(ConversationList.ItemsSource as System.Collections.ICollection)?.Count ?? ConversationList.ItemCount} Visible={ConversationList.IsVisible} ItemTemplate={ConversationList.ItemTemplate?.GetType().Name ?? "implicit"}";
            Debug.WriteLine(line);
            Trace.WriteLine(line);
        }

        private void SubscribeSidebarCollectionChanges()
        {
            vmodel.ContactList.CollectionChanged += (s, e) => RefreshFilteredSidebar(btnContacts);
            vmodel.ConversationList.CollectionChanged += (s, e) => RefreshFilteredSidebar(btnRecents);
            vmodel.ServerList.CollectionChanged += (s, e) => RefreshFilteredSidebar(btnServers);
        }

        private void RefreshFilteredSidebar(SliceControl tab)
        {
            if (string.IsNullOrEmpty(_searchQuery) || _activeSidebarTab != tab)
                return;
            _ = ApplySearchFilter();
        }

        private static string ConversationSearchName(Conversation conversation)
        {
            if (conversation is DirectMessage dm && !string.IsNullOrEmpty(dm.Partner?.DisplayName))
                return dm.Partner.DisplayName;
            return conversation?.DisplayName;
        }

        private static int SearchRank(string value, string query)
        {
            if (string.IsNullOrEmpty(value) || string.IsNullOrEmpty(query))
                return int.MaxValue;

            int index = value.IndexOf(query, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
                return int.MaxValue;

            return index == 0 ? 0 : 1;
        }

        private static List<T> RankSearchResults<T>(
            IEnumerable<T> items,
            Func<T, string> nameSelector,
            string query
        )
        {
            return items
                .Select(item => new { Item = item, Rank = SearchRank(nameSelector(item), query) })
                .Where(x => x.Rank != int.MaxValue)
                .OrderBy(x => x.Rank)
                .Select(x => x.Item)
                .ToList();
        }

        private IList<Server> FilterServers(IList<Server> servers)
        {
            if (servers == null)
                return new List<Server>();

            if (string.IsNullOrEmpty(_searchQuery))
                return servers;

            var matches = new List<KeyValuePair<Server, int>>();
            foreach (var server in servers)
            {
                int serverRank = SearchRank(server.DisplayName, _searchQuery);
                var channels = server.Channels ?? new List<ServerChannel>();
                var rankedChannels = RankSearchResults(channels, c => c.DisplayName, _searchQuery);
                if (serverRank == int.MaxValue && rankedChannels.Count == 0)
                    continue;

                var visibleChannels = serverRank == int.MaxValue
                    ? rankedChannels
                    : channels.OrderBy(c => SearchRank(c.DisplayName, _searchQuery)).ToList();
                int bestRank = Math.Min(
                    serverRank,
                    visibleChannels.Count == 0
                        ? int.MaxValue
                        : visibleChannels.Min(c => SearchRank(c.DisplayName, _searchQuery))
                );
                server.GroupedChannels = ServerChannelHelper.GroupByCategory(
                    visibleChannels,
                    server.CategoryMap
                );
                matches.Add(new KeyValuePair<Server, int>(server, bestRank));
            }

            return matches.OrderBy(x => x.Value).Select(x => x.Key).ToList();
        }

        private void ConfigureCompactRecentsList()
        {
            var selector = new CompactRecentsTemplateSelector
            {
                DateHeaderTemplate = (IDataTemplate)this.FindResource("DateHeaderTemplate"),
                CompactDirectMessageTemplate = (IDataTemplate)this.FindResource(
                    "CompactDirectMessageTemplate"
                ),
                CompactGroupTemplate = (IDataTemplate)this.FindResource("CompactGroupTemplate"),
            };
            ConversationList.ItemTemplate = selector;

            if (string.IsNullOrEmpty(_searchQuery))
            {
                ConversationList.ItemsSource = CompactRecentsHelper.GroupByDate(vmodel.ConversationList);
                return;
            }

            ConversationList.ItemsSource = CompactRecentsHelper.GroupByDate(
                RankSearchResults(
                    vmodel.ConversationList,
                    ConversationSearchName,
                    _searchQuery
                ),
                true
            );
        }

        private async Task ApplySearchFilter()
        {
            if (vmodel == null || ConversationList == null || ServersList == null)
                return;

            if (_activeSidebarTab?.Name == "btnServers")
            {
                ServersList.ItemsSource = FilterServers(await vmodel.GetServerList());
                return;
            }

            if (_activeSidebarTab?.Name == "btnContacts")
            {
                var contacts = vmodel.ContactList;
                if (contacts == null)
                {
                    ConversationList.ItemsSource = null;
                    return;
                }

                ConversationList.ItemsSource = string.IsNullOrEmpty(_searchQuery)
                    ? (IEnumerable<DirectMessage>)contacts
                    : RankSearchResults(contacts, ConversationSearchName, _searchQuery);
                return;
            }

            ConfigureCompactRecentsList();
        }

        private static string SidebarTabKey(SliceControl tab)
        {
            switch (tab?.Name)
            {
                case "btnContacts":
                case "btnRecents":
                case "btnServers":
                    return tab.Name;
                default:
                    return null;
            }
        }

        private void RememberConversation(Conversation conversation)
        {
            if (conversation == null || string.IsNullOrEmpty(conversation.Identifier))
                return;

            string tabKey = SidebarTabKey(_activeSidebarTab);
            if (conversation is ServerChannel)
                tabKey = "btnServers";
            else if (tabKey == "btnServers")
                tabKey = conversation is DirectMessage ? "btnContacts" : "btnRecents";
            if (tabKey == null)
                return;

            _lastConversationByTab[tabKey] = conversation.Identifier;
        }

        private void RememberCurrentConversation()
        {
            RememberConversation(vmodel?.SelectedConversation);
        }

        private Conversation FindRememberedConversation(SliceControl tab, string identifier)
        {
            if (string.IsNullOrEmpty(identifier))
                return null;

            if (tab?.Name == "btnServers")
            {
                return vmodel.ServerList?
                    .SelectMany(server => server.Channels ?? Enumerable.Empty<ServerChannel>())
                    .FirstOrDefault(channel => channel.Identifier == identifier);
            }

            return ConversationList.Items
                .OfType<Conversation>()
                .FirstOrDefault(conversation => conversation.Identifier == identifier);
        }

        private async Task RestoreConversation(SliceControl tab, Conversation conversation)
        {
            ConversationList.SelectedItem = null;
            ClearTreeSelection(ServersList);
            SelectedContact = conversation as Metadata;
            ChatArea.DataContext = conversation;
            vmodel.SelectedConversation = conversation;

            if (tab?.Name == "btnServers")
                ServersList.SelectedItem = conversation;
            else
                ConversationList.SelectedItem = ConversationList.Items
                    .OfType<Conversation>()
                    .FirstOrDefault(item => item.Identifier == conversation.Identifier);

            if (conversation is Group group)
                _ = AvatarHydrator.HydrateGroup(vmodel.Database, group);

            await SetConversation();
        }

        private async Task SwitchSidebarTab(SliceControl tab)
        {
            string tabKey = SidebarTabKey(tab);
            if (tab == null || tabKey == null || tab == _activeSidebarTab)
                return;

            RememberCurrentConversation();
            await SelectTab(tab);

            if (!_lastConversationByTab.TryGetValue(tabKey, out var identifier))
            {
                vmodel.SelectedConversation = null;
                SetWindow(WindowType.Home, true);
                return;
            }

            Conversation conversation = FindRememberedConversation(tab, identifier);
            if (conversation == null)
            {
                _lastConversationByTab.Remove(tabKey);
                vmodel.SelectedConversation = null;
                SetWindow(WindowType.Home, true);
                return;
            }

            await RestoreConversation(tab, conversation);
        }

        protected async Task SelectTab(SliceControl tab_to_select)
        {
            _activeSidebarTab = tab_to_select;
            OnTabSelecting(tab_to_select);
            if (tab_to_select.Name == "btnServers")
            {
                ConversationList.IsVisible = false;
                ServersList.IsVisible = true;
            }
            else
            {
                ConversationList.IsVisible = true;
                ServersList.IsVisible = false;
                ConversationList.ItemsSource = null;
            }

            GridLength dynamic = new GridLength(1, GridUnitType.Star);
            GridLength small = new GridLength(32);

            tab_to_select.SetState(ButtonVisualState.Pressed);
            if (ResizesTabColumns && Universal.Plugin.SupportsServers)
                buttonToColumn[tab_to_select].Width = dynamic;
            foreach (var tab in new[] { btnContacts, btnRecents, btnServers })
            {
                if (tab == tab_to_select)
                    continue;
                tab.SetState(ButtonVisualState.Default);
                if (ResizesTabColumns && Universal.Plugin.SupportsServers)
                    buttonToColumn[tab].Width =
                    Settings.DynamicSidebarTabs && Universal.Plugin.SupportsServers
                        ? small
                        : dynamic;
            }

            //SetWindow(WindowType.Home); Okay - this was here before, but why? Isn't this inaccurate?

            switch (tab_to_select.Name)
            {
                case "btnServers":
                    ServersList.ItemsSource = FilterServers(await vmodel.GetServerList());
                    break;
                case "btnContacts":
                    ConversationList.ClearValue(ListBox.ItemTemplateProperty);
                    var contacts = vmodel.ContactList;
                    ConversationList.ItemsSource = string.IsNullOrEmpty(_searchQuery) || contacts == null
                        ? (IEnumerable<DirectMessage>)contacts
                        : RankSearchResults(contacts, ConversationSearchName, _searchQuery);
                    {
                        var msg = $"[Skymu.Sidebar] Contacts bound: {vmodel.ContactList?.Count ?? 0}";
                        Debug.WriteLine(msg);
                        Trace.WriteLine(msg);
                    }
                    break;
                case "btnRecents":
                    ConfigureCompactRecentsList();
                    break;
            }
            OnTabSelected(tab_to_select);
            UpdateSidebarTabUnread();
            if (
                tab_to_select.Name != "btnServers"
                && SelectedContact is Metadata SelectedMetadata
            )
            {
                foreach (object item in ConversationList.Items)
                {
                    if (
                        item is Conversation
                        && ((Metadata)item).Identifier == (SelectedMetadata).Identifier
                    )
                    {
                        ConversationList.SelectedItem = item;
                    }
                }
            }
        }

        #endregion

        #region Resizing stuff

        private double CTR_ORIGINAL_MAXHEIGHT;
        private double CBR_ORIGINAL_HEIGHT;

        private double TWR_ORIGINAL_HEIGHT;
        private double TWR_ORIGINAL_MINHEIGHT;
        private double TWR_ORIGINAL_MAXHEIGHT;
        private double TWR_HEIGHT_CALLS_CHAT;
        private double TWR_ORIGINAL_MAXHEIGHT_CALLS;

        private double SIDEBAR_ORIGINAL_WIDTH; // dynamic
        private double SIDEBAR_ORIGINAL_MINWIDTH;
        private GridLength SIDEBAR_SPLITTER_ORIGINAL_WIDTH;
        private bool _chatSplit;
        private Window _splitChatWindow;
        protected bool _shellWindow;
        private Control _splitDetachedContent;
        private GridLength _splitSidebarWidth;
        private GridLength _splitSplitterWidth;
        private GridLength _splitChatWidth;
        private double _splitWindowWidth;
        private double _splitWindowMinWidth;

        private bool SkypeSplitterIsDragging = false;
        private bool ChatTopBarSplitterIsDragging = false;
        private Point dragStart;
        private Control capturedElement = null;

        protected void SkypeSplitter_PointerMoved(object sender, PointerEventArgs e)
        {
            if (SkypeSplitterIsDragging)
            {
                Point current = e.GetPosition(this);
                var delta = current - dragStart;
                ColumnDefinition sidebarCol = ContentArea.ColumnDefinitions[0];
                double max = sidebarCol.MaxWidth;
                double min = sidebarCol.MinWidth;

                double newWidth = sidebarCol.Width.Value + delta.X;

                if (newWidth < min)
                    newWidth = min;
                if (newWidth > max)
                    newWidth = max;

                sidebarCol.Width = new GridLength(newWidth);
                dragStart = current;
                OnSidebarResized();
            }
        }

        protected void SkypeSplitter_Press(object sender, PointerPressedEventArgs e)
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                return;
            MouseRelease(null, null); // Release previous element first. Potentially avoids weird behavior on touch screen, etc.
            SkypeSplitterIsDragging = true;
            dragStart = e.GetPosition(this);
            capturedElement = sender as Control;

            if (capturedElement != null)
            {
                e.Pointer.Capture(capturedElement);
                e.Handled = true;
            }
        }

        internal void ChatTopBarSplitter_PointerMoved(object sender, PointerEventArgs e)
        {
            if (ChatTopBarSplitterIsDragging)
            {
                Point current = e.GetPosition(this);
                var delta = current - dragStart;
                RowDefinition row = ChatArea.RowDefinitions[1];
                double max = row.MaxHeight;
                double min = row.MinHeight;

                double newHeight = row.Height.Value + delta.Y;

                if (newHeight < min)
                    newHeight = min;
                if (newHeight > max)
                    newHeight = max;

                row.Height = new GridLength(newHeight);
                dragStart = current;

                TWR_ORIGINAL_HEIGHT = newHeight;
            }
        }

        internal void ChatTopBarSplitter_Press(object sender, PointerPressedEventArgs e)
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                return;
            MouseRelease(null, null);
            ChatTopBarSplitterIsDragging = true;
            dragStart = e.GetPosition(this);
            capturedElement = sender as Control;

            if (capturedElement != null)
            {
                e.Pointer.Capture(capturedElement);
                e.Handled = true;
            }
        }

        private void MouseRelease(object sender, PointerReleasedEventArgs e)
        {
            if (e != null && e.InitialPressMouseButton != MouseButton.Left)
                return;

            if (SkypeSplitterIsDragging || ChatTopBarSplitterIsDragging)
            {
                SkypeSplitterIsDragging = false;
                ChatTopBarSplitterIsDragging = false;

                if (capturedElement != null && e != null && e.Pointer.Captured == capturedElement)
                {
                    e.Pointer.Capture(null);
                }
                capturedElement = null;
                if (e != null)
                    e.Handled = true;
            }
        }

        #endregion

        #region Event handlers

        private void Main_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            SidebarColumn.MaxWidth = _chatSplit ? double.PositiveInfinity : this.Bounds.Width / 2;
            if (screen != null && location.ChatToggle)
                TopbarWindowRow.MaxHeight = ChatArea.Bounds.Height * 0.7;
            UpdateMessageSendButtonState();
        }

        protected virtual void UpdateMessageSendButtonState()
        {
            // TODO: Don't rely on this. Rely on chat width. Also use Width, not ActualWidth. Maybe this is why the thing is laggy?
            MessageWindow.UpdateLayout();
            if (MessageWindow.Bounds.Width <= 720 && MessageWindow.Bounds.Width != 0)
            {
                SendMsgButton.Text = "";
                SendMsgButton.Source = sendBtnSmall;
            }
            else
            {
                SendMsgButton.Text = Universal.Lang["sZAPBUTTON_SENDMESSAGE"];
                SendMsgButton.Source = sendBtnFull;
            }
        }

        protected async void ServerListItem_Clicked(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;

            TreeViewItem item =
                FindServerTreeViewItem(e.Source)
                ?? sender as TreeViewItem;
            if (item == null)
                return;

            SelectedContact = null;

            await HandleServerItemSelectionPublic(item.DataContext);
        }

        internal void ConversationList_ItemClicked(object sender, PointerReleasedEventArgs e)
        {
            // load conversation
            if (e.InitialPressMouseButton == MouseButton.Left)
            {
                var selected = ((ListBox)sender).SelectedItem;
                if (selected is Metadata selectedMetadata)
                    SelectedContact = selectedMetadata;
                if (selected is DateHeaderItem)
                {
                    ((ListBox)sender).SelectedItem = null;
                    return;
                }
                HandleConversationSelection(selected);
            }
            // show context menu
            else if (e.InitialPressMouseButton == MouseButton.Right)
            {
                if (sender is not Control c) return;
                if (!c.TryFindResource("ConversationMenu", ActualThemeVariant, out var res) || res is not ContextMenu menu) return;

                ListBox list = c as ListBox ?? sender as ListBox;
                object previouslyActive = vmodel.SelectedConversation;

                Conversation conversation = FindConversation(c, e);
                vmodel.ContextMenuConversation = conversation;

                menu.DataContext = vmodel;
                menu.Open(c);

                if (list != null)
                    list.SelectedItem = previouslyActive;
            }
        }

        internal void ChatTopbarAvatar_PointerReleased(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Right)
                return;
            if (e.Source is not Image)
                return;
            if (sender is not Control c)
                return;
            if (!c.TryFindResource("ConversationMenu", ActualThemeVariant, out var res) || res is not ContextMenu menu)
                return;

            Conversation conversation = null;
            for (var el = e.Source as StyledElement; el != null; el = el.Parent)
            {
                if (el.DataContext is Conversation conv)
                {
                    conversation = conv;
                    break;
                }
                if (el.DataContext is User user)
                {
                    conversation = new DirectMessage(user, 0, user.Identifier);
                    break;
                }
            }
            conversation ??= vmodel.SelectedConversation;
            if (conversation == null)
                return;

            vmodel.ContextMenuConversation = conversation;
            menu.DataContext = vmodel;
            menu.Open(c);
            e.Handled = true;
        }

        internal void Chat_Close(object sender, PointerReleasedEventArgs e)
        {
            SetWindow(WindowType.Home);
        }

        private static Conversation FindConversation(Control sender, PointerReleasedEventArgs e)
        {
            if (e.Source is Avalonia.Visual source)
            {
                Avalonia.Visual current = source;
                while (current != null)
                {
                    if (current is Control control && control.DataContext is Conversation conversation)
                        return conversation;
                    current = current.GetVisualParent();
                }
            }

            if (sender is ListBox list && list.SelectedItem is Conversation selected)
                return selected;

            if (sender is ContentControl content && content.Content is Conversation contentConversation)
                return contentConversation;

            return null;
        }

        internal void StatusArea_Click(object sender, PointerReleasedEventArgs e)
        {
            if (sender is not Control c) return;
            if (!c.TryFindResource("StatusMenu", ActualThemeVariant, out var res) || res is not ContextMenu menu) return;

            menu.DataContext = vmodel;
            menu.Placement = PlacementMode.BottomEdgeAlignedLeft;
            menu.Open(c);
        }

        protected void ConversationGrid_PointerReleased(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Right)
                return;
            if (sender is not Control c) return;
            if (!c.TryFindResource("MessageMenu", ActualThemeVariant, out var res) || res is not ContextMenu menu) return;

            // find the message under the pointer 
            Message msg = null;
            for (var el = e.Source as StyledElement; el != null; el = el.Parent)
            {
                if (el.DataContext is Message m) { msg = m; break; }
            }
            if (msg == null)
                return; // date header, empty space, etc.

            menu.DataContext = msg;
            menu.Open(c);
        }

        protected virtual bool KeepConversationOnTabSwitch => false;

        private Task ChangeSidebarTab(SliceControl tab)
        {
            if (KeepConversationOnTabSwitch)
            {
                if (tab == null || tab == _activeSidebarTab)
                    return Task.CompletedTask;
                return SelectTab(tab);
            }
            return SwitchSidebarTab(tab);
        }

        internal async void SidebarTab_BtnDown(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;
            await ChangeSidebarTab(sender as SliceControl);
        }

        protected void TitleButton_Click(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;
            HandleWindowButtonClick(sender as SliceControl);
        }

        protected void TitleButton_PointerExited(object sender, PointerEventArgs e)
        {
            HandleWindowButtonLeave(sender as SliceControl);
        }

        protected void TitleButton_PointerEntered(object sender, PointerEventArgs e)
        {
            HandleWindowButtonEnter(sender as SliceControl);
        }

        protected void Window_StateChanged(object sender, EventArgs e)
        {
            HandleWindowStateChanged();
        }

        protected void Window_Activated(object sender, EventArgs e)
        {
            HandleWindowActivated();
            ResumeMentionPopup();
        }

        protected void Window_Deactivated(object sender, EventArgs e)
        {
            HandleWindowDeactivated();
            SuspendMentionPopup();
        }

        protected async void TitleBarIcon_PointerPressed(object sender, PointerPressedEventArgs e)
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                return;
            await EasterEgg(Egg.SkypeMemeVideo);
        }

        internal void GlobalUserCount_Click(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;
            Userlist.Open();
        }

        protected void StatusMenuItemClick(object sender, RoutedEventArgs e)
        {
            HandleStatusItemClick(sender as MenuItem, StatusIcon);
        }

        protected void Main_Closing(object sender, WindowClosingEventArgs ev)
        {
            if (_shellWindow)
                return;
            if (!noCloseEvent)
                Universal.Hide(ev);
        }

        protected override void OnClosed(EventArgs e)
        {
            if (_shellWindow)
            {
                base.OnClosed(e);
                return;
            }
            if (_splitChatWindow != null)
            {
                Window window = _splitChatWindow;
                _splitChatWindow = null;
                _chatSplit = false;
                window.Content = null;
                window.Close();
            }
            Settings.Default.PropertyChanged -= RefreshCreds;
            Universal.Lang.PropertyChanged -= RefreshCreds;
            if (_currentUserHandler != null && Universal.CurrentUser != null)
                Universal.CurrentUser.PropertyChanged -= _currentUserHandler;
            _currentUserHandler = null;
            vmodel?.Dispose();
            SavePositioning(this, SidebarColumn);
            base.OnClosed(e);
        }

        protected void OnClose(object sender, RoutedEventArgs e)
        {
            Universal.Close();
        }

        protected void OnContacts(object sender, RoutedEventArgs e)
        {
            _ = ChangeSidebarTab(btnContacts);
        }

        protected void OnRecent(object sender, RoutedEventArgs e)
        {
            _ = ChangeSidebarTab(btnRecents);
        }

        protected void OnHome(object sender, RoutedEventArgs e) => SetWindow(WindowType.Home);

        protected async void OnStatus(object sender, RoutedEventArgs e)
        {
            await SetStatusFromMenuItems(sender, MenubarStatusHolder.Items);
        }

        internal void MakeGroup_Click(object sender, PointerReleasedEventArgs e) { }

        internal virtual void AddContact_Click(object sender, PointerReleasedEventArgs e)
        {
            vmodel.ShowAddContactWindow();
        }

        internal async void OnMsgSendClickButton(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;
            await SendMessage();
        }

        protected async void WifiButton_Click(object sender, PointerEventArgs e)
        {
            await vmodel.RunSpeedTest();
        }

        internal void ConversationItemsList_Loaded(object sender, RoutedEventArgs e)
        {
            HandleConversationItems();
        }


        internal void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (SearchBox == null)
                return;

            bool addContactOpen = Part<Control>("AddContactGrid")?.IsVisible == true;
            if (SearchBox.Tag as string == TAG_PLACEHOLDER)
            {
                _searchQuery = string.Empty;
                if (!addContactOpen)
                    _ = ApplySearchFilter();
                return;
            }

            if (addContactOpen)
                return;

            _searchQuery = (SearchBox.Text ?? string.Empty).Trim();
            _ = ApplySearchFilter();
        }

        internal virtual void SearchBox_Focused(object sender, GotFocusEventArgs e)
        {
            PseudoSearchBox.SetState(ButtonVisualState.Pressed);
            RemovePlaceholder(SearchBox);
        }

        internal virtual void SearchBox_Unfocused(object sender, RoutedEventArgs e)
        {
            PseudoSearchBox.SetState(ButtonVisualState.Default);
            SetPlaceholder(SearchBox, Universal.Lang["sCONTACT_QF_HINT"]);
        }

        internal virtual void MessageTextBox_Focused(object sender, GotFocusEventArgs e)
        {
            RemovePlaceholder(MessageTextBox);
            Dispatcher.UIThread.Post(() => RemovePlaceholder(MessageTextBox), DispatcherPriority.Background);
            if (SendMsgButton != null) SendMsgButton.IsEnabled = CheckIfMessageSendable(MessageTextBox);
        }

        internal virtual void MessageTextBox_Unfocused(object sender, RoutedEventArgs e)
        {
            CheckIfMTBUnfocused(true);
        }

        protected virtual void OnComposerTextChanged(bool canSend) { }

        protected virtual void OnConversationItemsBound() { }

        internal async void MessageTextBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (HandleMentionKeys(e))
                return;

            bool pasteModifier = e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta);
            if (e.Key == Key.V && pasteModifier)
            {
                e.Handled = true;
                await PasteClipboardContent();
                return;
            }

            if (e.Key == Key.Escape && (vmodel?.HasReplyTarget == true || vmodel?.HasEditTarget == true))
            {
                e.Handled = true;
                vmodel.CancelReply();
                return;
            }

            if (e.Key != Key.Enter)
                return;
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
                return;

            e.Handled = true;
            await SendMessage();
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape || !(vmodel?.HasReplyTarget == true || vmodel?.HasEditTarget == true))
                return;

            e.Handled = true;
            vmodel.CancelReply();
        }

        internal void CancelReply_Click(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;

            vmodel?.CancelReply();
            e.Handled = true;
        }

        private async Task PasteClipboardContent()
        {
            var clipboard = Clipboard ?? AvaloniaHelpers.GetMainWindow()?.Clipboard;
            if (clipboard == null)
                return;

            try
            {
                IStorageItem clipboardFile = null;
                var files = await clipboard.TryGetFilesAsync();
                if (files != null)
                {
                    var fileList = files.ToList();
                    if (fileList.Count > 0)
                        clipboardFile = fileList[0];
                }
                clipboardFile ??= await clipboard.TryGetFileAsync();

                if (clipboardFile != null)
                {
                    byte[] data = await AvaloniaHelpers.ReadStorageFile(clipboardFile);
                    if (data != null)
                    {
                        await vmodel.SendAttachment(data, clipboardFile.Name ?? "file");
                        return;
                    }
                }

                using (Bitmap bitmap = await clipboard.TryGetBitmapAsync())
                {
                    if (bitmap != null)
                    {
                        using (var stream = new MemoryStream())
                        {
                            bitmap.Save(stream);
                            await vmodel.SendAttachment(stream.ToArray(), "clipboard-image.png");
                        }
                        return;
                    }
                }

                string text = await clipboard.TryGetTextAsync();
                if (!string.IsNullOrEmpty(text))
                    InsertTextAtCaret(text);
            }
            catch { }
        }

        private void InsertTextAtCaret(string text)
        {
            if (MessageTextBox == null)
                return;

            string current = MessageTextBox.Text ?? string.Empty;
            int start = Math.Max(0, Math.Min(MessageTextBox.SelectionStart, current.Length));
            int end = Math.Max(0, Math.Min(MessageTextBox.SelectionEnd, current.Length));
            if (end < start)
                start = end;
            int length = end - start;

            MessageTextBox.Text = current.Remove(start, length).Insert(start, text);
            MessageTextBox.CaretIndex = start + text.Length;
        }

        protected void WindowArea_PointerPressed(object sender, PointerPressedEventArgs e)
        {
            FocusManager?.ClearFocus();
        }

        internal void MessageTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (SendMsgButton != null) SendMsgButton.IsEnabled = CheckIfMessageSendable(MessageTextBox);
            if (HasAnyContent(MessageTextBox))
                vmodel.lastTypingActivity = DateTime.UtcNow;
            OnComposerTextChanged(CheckIfMessageSendable(MessageTextBox));
            UpdateMentionMenu();
        }

        internal virtual void CallPhones_Click(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;
            vmodel.ShowCallPhones();
        }

        internal async void AddButtonClick(object sender, PointerReleasedEventArgs e)
        {
            await vmodel.SendFile();
        }

        internal void CallButtonClick(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;
            InitiateCall(vmodel.SelectedConversation);
        }

        internal void EmojiButton_Click(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;
            EmojiFlyout.IsOpen = true;
        }

        #endregion

        #region Ported from SharedServices.cs

        private const string TAG_PLACEHOLDER = "PLACEHOLDER";

        internal void SetPlaceholder(TextBox tb, string text, bool force = false)
        {
            if (!force && tb.Tag as string == TAG_PLACEHOLDER)
                return;

            if (!force && !string.IsNullOrEmpty(tb.Text))
                return;

            tb.Tag = TAG_PLACEHOLDER;
            tb.Text = text;
            tb.Foreground = GetBrush("Text.LowContrast");
        }

        private void RemovePlaceholder(TextBox tb)
        {
            if (tb.Tag as string == TAG_PLACEHOLDER)
            {
                tb.Text = string.Empty;
                tb.Foreground = Brushes.Black;
                tb.Tag = null;
            }
        }

        private bool HasAnyContent(TextBox tb)
        {
            if (tb == null)
                return false;

            if (tb.Tag as string == TAG_PLACEHOLDER)
                return false;

            return !string.IsNullOrWhiteSpace(tb.Text);
        }

        private bool CheckIfMessageSendable(TextBox mtb)
        {
            if (mtb is null || mtb.Tag as string == TAG_PLACEHOLDER)
            {
                return false;
            }
            return HasAnyContent(mtb);
        }

        private string ExtractText(TextBox mtb)
        {
            if (mtb.Tag as string == TAG_PLACEHOLDER)
                return string.Empty;

            return mtb.Text ?? string.Empty;
        }

        private Bitmap GenerateTitlebarButtonImage(string name, Enumerations.WindowChrome chrome)
        {
            string framedir = "aero";
            if (chrome == Enumerations.WindowChrome.SkypeXP) framedir = "basic";

            return ImageHelper.Load(
                $"Universal/frame_{framedir}_{name}.png"
            );
        }

        private async void HandleStatusItemClick(MenuItem item, SliceControl statusIcon)
        {
            string name = item.Name.Substring(3);
            var currentStatus = MainViewModel.GetStatusFromInt(statusIcon.DefaultIndex);

            if (name == "dnd")
                Universal.ActiveViewModel.InformDND();

            PresenceStatus status = Universal.ActiveViewModel.GetConnectionStatusFromName(name);
            if (status == PresenceStatus.Unknown) return;

            statusIcon.DefaultIndex = MainViewModel.GetIntFromStatus(status);
            Tray.SetStatus(status);

            if (!await Universal.Plugin.SetConnectionStatus(status))
            {
                statusIcon.DefaultIndex = MainViewModel.GetIntFromStatus(currentStatus);
                Tray.SetStatus(currentStatus);
            }
        }

        private void ClearTreeSelection(TreeView tree)
        {
            if (tree.SelectedItem == null)
                return;

            TreeViewItem container = GetContainerFromItem(tree, tree.SelectedItem);
            if (container != null)
                container.IsSelected = false;
        }

        private void SavePositioning(Window window, ColumnDefinition sidebar)
        {
            if (!Settings.SaveWindowPosition) return;
            if (_chatSplit) return;

            Settings.ConvListWidth = sidebar.ActualWidth;
            Settings.X = window.Position.X;
            Settings.Y = window.Position.Y;
            Settings.Height = window.Height;
            Settings.Width = window.Width;
            Settings.Maximized = window.WindowState == WindowState.Maximized;
        }

        private enum Egg
        {
            SkypeMemeVideo
        }

        private async Task EasterEgg(Egg egg)
        {
            switch (egg)
            {
                case Egg.SkypeMemeVideo:
                    // changed this because just clicking AND it being hand cursor... no bro .... so now u hold 2 seconds - TODO: make it show the actual menu, I fuckin knewww it was like that bro
                    await SoundManager.PlayAsync("BUSY");
                    string url;
                    Random _random = new Random(); // what is this bro // for the easter egg to decide what video to show
                    if (_random.Next(0, 100) < 12) // oh hello im le underscore yeah I change everything and it totally makes sense guys
                        url = Universal.EASTER_CHANTE_SKYPE; // one of the uploads called him ksi bruh are we dead ass ... french ksi wtf......
                    else
                        url = Universal.EASTER_SKYPE_SOUNDS_REMIX;
                    Universal.OpenURL(url);
                    break;
            }
        }

        private string GetCreditText()
        {
            string subtext = Universal.Lang["sACCOUNT_PANEL_NR_OF_SUBSCRIPTIONS"];
            switch (Settings.CredsSubCount)
            {
                case 0:
                    subtext = Universal.Lang["sACCOUNT_PANEL_NO_SUBSCRIPTION"];
                    break;
                case 1:
                    subtext = Universal.Lang["sACCOUNT_PANEL_ONE_SUBSCRIPTION"];
                    break;
            }
            return Settings.CredsText + " - " + subtext.Replace("%d", Settings.CredsSubCount.ToString());
        }

        private readonly PresenceStatus[] _indexToStatus = new PresenceStatus[]
{
            PresenceStatus.Online,
            PresenceStatus.Away,
            PresenceStatus.DoNotDisturb,
            PresenceStatus.Invisible
};

        private async Task SetStatusFromMenuItems(object sender, ItemCollection items)
        {
            int i = 0;
            foreach (var item in items)
            {
                if (!(item is MenuItem mitem) || ((MenuItem)sender).Header != mitem.Header)
                {
                    if (item is MenuItem mitemm)
                        Debug.WriteLine(mitemm?.Header);
                    i++;
                    continue;
                }
                await Universal.Plugin.SetConnectionStatus(_indexToStatus[i]);
                return;
            }
            Universal.ShowMessage(
                "Couldn't find the MenuItem that equals to sender from MenuStatusHolder.Items",
                "Failed to set connection status",
                SkinnedWindow.IconType.Error
            );
        }

        private TreeViewItem GetContainerFromItem(ItemsControl parent, object item)
        {
            if (parent == null)
                return null;

            TreeViewItem container =
                parent.ContainerFromItem(item) as TreeViewItem;

            if (container != null)
                return container;

            foreach (object child in parent.Items)
            {
                TreeViewItem parentContainer =
                    parent.ContainerFromItem(child) as TreeViewItem;

                TreeViewItem result = GetContainerFromItem(parentContainer, item);
                if (result != null)
                    return result;
            }

            return null;
        }

        private List<object> GetExtras(MenuItem GetExtrasMenuItem)
        {
            List<object> items = new List<object>();
            var ep = Universal.Plugin as IExtras;
            if (ep.ExtraConfigurations.Count == 0)
            {
                items.Add(GetExtrasMenuItem);
                return items;
            }
            foreach (var extra in ep.ExtraConfigurations)
            {
                var item = new MenuItem()
                {
                    Header = extra.title
                };
                ToolTip.SetTip(item, extra.description);
                item.Click += (_, __) => extra.onRun();
                items.Add(item);
            }
            items.Add(new Separator());
            items.Add(GetExtrasMenuItem);
            return items;

        }

        #endregion

        #region Message sending

        private async Task SendMessage(string message = null)
        {
            if (!SendMsgButton.IsEnabled && message == null)
                return;

            string message_body = message ?? ExtractText(MessageTextBox);
            message_body = ApplyMentionClickables(message_body);

            Message editTarget = vmodel.EditTarget;

            MessageTextBox.Text = string.Empty;
            CheckIfMTBUnfocused();
            CloseMentionMenu();
            _recordedMentions.Clear();

            if (editTarget != null)
            {
                try
                {
                    bool edited = await Universal.Plugin.EditMessage(
                        vmodel.SelectedConversation,
                        editTarget.Identifier,
                        message_body
                    );
                    if (edited)
                        editTarget.Text = message_body;
                }
                catch
                {
                }
                finally
                {
                    vmodel.EditTarget = null;
                }

                _userScrolledUp = false;
                _userScrolledUp = false;
                ScrollConversationToEnd();
                return;
            }

            _userScrolledUp = false;
            await vmodel.SendMessage(message_body);
            _userScrolledUp = false;
            ScrollConversationToEnd();
        }

        private void CheckIfMTBUnfocused(bool force = false)
        {
            if (!MessageTextBox.IsFocused || force)
            {
                if (!HasAnyContent(MessageTextBox))
                {
                    SetPlaceholder(MessageTextBox, PlaceholderTextMTB);
                }
                if (SendMsgButton != null) SendMsgButton.IsEnabled = CheckIfMessageSendable(MessageTextBox);
            }
        }

        #region Mention menu

        private Popup _mentionPopup;
        private MentionMenu _mentionMenu;
        private readonly List<(string token, User user)> _recordedMentions = new List<(string token, User user)>();
        private int _mentionAtIndex = -1;
        private string _mentionQuery = string.Empty;
        private bool _mentionMenuOpen;
        private bool _mentionWindowSuspended;

        private void InitializeMentionMenu()
        {
            _mentionMenu = new MentionMenu();
            _mentionMenu.UserChosen += (s, user) => CompleteMention(user);

            _mentionPopup = new Popup
            {
                Child = _mentionMenu,
                PlacementTarget = MessageTextBox,
                PlacementMode = PlacementMode.TopEdgeAlignedLeft,
                PlacementAnchor = PopupAnchor.TopLeft,
                PlacementGravity = PopupGravity.Top,
                IsLightDismissEnabled = false,
                Focusable = false,
                IsHitTestVisible = true,
            };

            MessageTextBox.KeyUp += (s, e) => UpdateMentionMenu();
            MessageTextBox.PointerReleased += (s, e) => UpdateMentionMenu();
            MessageTextBox.TemplateApplied += (s, e) => HookMentionPresenter();

            Panel rootPanel = MessageTextBox.GetVisualAncestors().OfType<Panel>().LastOrDefault();
            if (rootPanel != null)
                rootPanel.Children.Add(_mentionPopup);
            else if (MessageTextBox.GetVisualParent() is Panel parentPanel)
                parentPanel.Children.Add(_mentionPopup);
        }

        private void UpdateMentionMenu()
        {
            if (MessageTextBox == null || _mentionPopup == null || _mentionMenu == null)
                return;

            Conversation conversation = vmodel?.SelectedConversation;
            string text = MessageTextBox.Text ?? string.Empty;
            int caret = MessageTextBox.CaretIndex;

            bool hasActiveMention = MentionHelper.TryGetActiveMention(text, caret, out int atIndex, out string query);
            bool supported = MentionHelper.ConversationSupportsMentions(conversation);

            if (!hasActiveMention || !supported)
            {
                CloseMentionMenu();
                return;
            }

            var users = MentionHelper.GetConversationUsers(conversation);
            var matches = MentionHelper.FindMatches(query, users);

            if (matches.Count == 0)
            {
                CloseMentionMenu();
                return;
            }

            _mentionAtIndex = atIndex;
            _mentionQuery = query;

            _mentionMenu.SetItems(matches);
            _mentionMenu.SelectTop();

            PositionMentionPopup();
            _mentionPopup.IsOpen = true;
            _mentionMenuOpen = true;
        }

        private void HookMentionPresenter()
        {
            var presenter = MessageTextBox?.GetVisualDescendants().OfType<TextPresenter>().FirstOrDefault();
            if (presenter == null)
                return;
            presenter.CaretBoundsChanged += (s, e) => UpdateMentionMenu();
        }

        private void PositionMentionPopup()
        {
            try
            {
                var presenter = MessageTextBox.GetVisualDescendants().OfType<TextPresenter>().FirstOrDefault();
                Point caretPoint = new Point(0, MessageTextBox.Bounds.Height);
                double caretHeight = 0;

                if (presenter != null)
                {
                    Rect caret = presenter.TextLayout.HitTestTextPosition(presenter.CaretIndex);
                    if (presenter.TranslatePoint(caret.Position, MessageTextBox) is { } p)
                        caretPoint = p;
                    caretHeight = caret.Height;
                }

                _mentionPopup.PlacementRect = new Rect(caretPoint.X, caretPoint.Y, 1, 1);
                _mentionPopup.PlacementMode = PlacementMode.TopEdgeAlignedLeft;
                _mentionPopup.PlacementAnchor = PopupAnchor.TopLeft;
                _mentionPopup.PlacementGravity = PopupGravity.Top;
                _mentionPopup.HorizontalOffset = 0;
                _mentionPopup.VerticalOffset = -4;
            }
            catch
            {
            }
        }

        private void CloseMentionMenu()
        {
            _mentionMenuOpen = false;
            _mentionWindowSuspended = false;
            _mentionAtIndex = -1;
            _mentionQuery = string.Empty;
            if (_mentionPopup != null)
                _mentionPopup.IsOpen = false;
        }

        private void SuspendMentionPopup()
        {
            if (_mentionPopup != null && _mentionPopup.IsOpen)
            {
                _mentionPopup.IsOpen = false;
                _mentionWindowSuspended = true;
            }
        }

        private void ResumeMentionPopup()
        {
            if (_mentionWindowSuspended && _mentionMenuOpen && _mentionPopup != null)
            {
                PositionMentionPopup();
                _mentionPopup.IsOpen = true;
            }
            _mentionWindowSuspended = false;
        }

        private bool CompleteMention(User user)
        {
            if (user == null || MessageTextBox == null)
                return false;

            string text = MessageTextBox.Text ?? string.Empty;
            int caret = MessageTextBox.CaretIndex;

            int atIndex = _mentionAtIndex;
            if (atIndex < 0 || atIndex > text.Length)
            {
                if (!MentionHelper.TryGetActiveMention(text, caret, out atIndex, out _))
                    return false;
            }

            int replaceEnd = caret;
            if (_mentionAtIndex >= 0 && !string.IsNullOrEmpty(_mentionQuery))
            {
                replaceEnd = Math.Min(text.Length, _mentionAtIndex + 1 + _mentionQuery.Length);
            }
            else if (MentionHelper.TryGetActiveMention(text, caret, out _, out string activeQuery))
            {
                replaceEnd = Math.Min(text.Length, atIndex + 1 + activeQuery.Length);
            }

            string token = MentionHelper.MentionToken(user);
            string replacement = token + " ";

            string newText = text.Substring(0, atIndex) + replacement + text.Substring(replaceEnd);
            int newCaret = atIndex + replacement.Length;

            MessageTextBox.Text = newText;
            MessageTextBox.CaretIndex = newCaret;

            _recordedMentions.RemoveAll(m => string.Equals(m.token, token, StringComparison.Ordinal));
            _recordedMentions.Add((token, user));

            CloseMentionMenu();
            return true;
        }

        private bool HandleMentionKeys(KeyEventArgs e)
        {
            if (!_mentionMenuOpen || _mentionMenu == null)
                return false;

            switch (e.Key)
            {
                case Key.Tab:
                    if (_mentionMenu.SelectedUser != null)
                        CompleteMention(_mentionMenu.SelectedUser);
                    e.Handled = true;
                    return true;

                case Key.Enter:
                    if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
                        return false;
                    e.Handled = true;
                    User selected = _mentionMenu.SelectedUser;
                    if (selected == null)
                    {
                        _mentionMenu.SelectTop();
                        selected = _mentionMenu.SelectedUser;
                    }
                    if (selected != null)
                        CompleteMention(selected);
                    _ = SendMessage();
                    return true;

                case Key.Down:
                    _mentionMenu.MoveSelection(1);
                    e.Handled = true;
                    return true;

                case Key.Up:
                    _mentionMenu.MoveSelection(-1);
                    e.Handled = true;
                    return true;

                case Key.Escape:
                    CloseMentionMenu();
                    e.Handled = true;
                    return true;

                default:
                    return false;
            }
        }

        protected void InitializeShellWindow(bool useNativeFrame = false)
        {
            if (Universal.Theme == "Skype7" || Universal.Theme == "Skype6")
                _currentFrame = Enumerations.WindowChrome.Native;
            if (useNativeFrame)
                _currentFrame = Enumerations.WindowChrome.Native;

            if (_currentFrame == WindowChrome.SkypeXP || _currentFrame == WindowChrome.Acrylic)
            {
                SystemDecorations = SystemDecorations.None;
                ExtendClientAreaToDecorationsHint = true;
                ExtendClientAreaChromeHints = ExtendClientAreaChromeHints.NoChrome;
                ExtendClientAreaTitleBarHeightHint = -1;
                if (img_maximize == null) img_maximize = GenerateTitlebarButtonImage("maximize", _currentFrame);
                if (img_restore == null) img_restore = GenerateTitlebarButtonImage("restore", _currentFrame);
                if (img_split == null) img_split = GenerateTitlebarButtonImage("split", _currentFrame);
                if (img_join == null) img_join = GenerateTitlebarButtonImage("join", _currentFrame);
                if (close != null) close.Source = GenerateTitlebarButtonImage("close", _currentFrame);
                if (maximize != null) maximize.Source = img_maximize;
                if (minimize != null) minimize.Source = GenerateTitlebarButtonImage("minimize", _currentFrame);
                if (split != null) split.Source = img_join;
            }
            else
            {
                SystemDecorations = SystemDecorations.Full;
                if (TitleBar != null) TitleBar.IsVisible = false;
                if (WindowArea != null) WindowArea.Margin = new Thickness(0);
                if (_currentFrame == WindowChrome.SkypeAero)
                {
                    new SkypeAeroFrame(this).Apply();
                }
            }
        }

        protected virtual Window CreateSplitShellWindow(Control content, string title, bool joinEnabled)
        {
            var window = new ChatSplitWindow();
            window.Title = title ?? "Skymu";
            if (window is ISplitShellWindow ssw)
            {
                ssw.JoinEnabled = joinEnabled;
            }
            global::Avalonia.Controls.ContentControl shellHost = window.FindControl<global::Avalonia.Controls.ContentControl>("ShellContent");
            if (shellHost != null)
                shellHost.Content = content;
            else
                window.Content = content;
            return window;
        }

        protected virtual Control GetSplitContent()
        {
            return this.FindControl<Control>("RightPane") ?? this.FindControl<Control>("ChatHost") ?? (Control)ChatArea;
        }

        internal void ToggleSplitWindow()
        {
            if (_chatSplit)
                JoinSplitWindow();
            else
                SplitChatWindow();
        }

        private void SplitChatWindow()
        {
            Control splitContent = GetSplitContent();
            if (_chatSplit || splitContent == null || ContentArea == null)
                return;
            _splitSidebarWidth = ContentArea.ColumnDefinitions[0].Width;
            _splitSplitterWidth = ContentArea.ColumnDefinitions[1].Width;
            _splitChatWidth = ContentArea.ColumnDefinitions[2].Width;
            _splitWindowWidth = Width;
            _splitWindowMinWidth = MinWidth;
            _splitDetachedContent = splitContent;

            ContentArea.Children.Remove(splitContent);
            if (this.FindControl<Control>("SkypeSplitter") is Control sp) { sp.IsVisible = false; if (sp.Parent is Control spp) spp.IsVisible = false; }
            ContentArea.ColumnDefinitions[1].Width = new GridLength(0);
            ContentArea.ColumnDefinitions[1].MinWidth = 0;
            ContentArea.ColumnDefinitions[2].Width = new GridLength(0);
            ContentArea.ColumnDefinitions[2].MinWidth = 0;
            ContentArea.ColumnDefinitions[0].MinWidth = 0;
            ContentArea.ColumnDefinitions[0].MaxWidth = double.PositiveInfinity;
            ContentArea.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);

            MinWidth = 200;
            Width = 400;

            Window window = CreateSplitShellWindow(splitContent, vmodel?.SelectedConversation?.DisplayName ?? Title, true);
            if (window is MainWindowBase mwb) mwb.vmodel = this.vmodel;
            window.DataContext = this.DataContext;
            window.Width = Math.Max(500, _splitWindowWidth - Width);
            window.Height = Height;
            try
            {
                string themeName = Universal.Theme ?? "Skype7";
                using (var st = Avalonia.Platform.AssetLoader.Open(new Uri($"avares://Skymu/Themes/{themeName}/Assets/Universal/chat.ico")))
                    window.Icon = new WindowIcon(st);
            }
            catch { }
            if (window is ISplitShellWindow ssw)
            {
                ssw.JoinEnabled = true;
                ssw.JoinAction = () => JoinSplitWindow();
            }
            window.Closed += (_, __) =>
            {
                if (_chatSplit)
                {
                    _splitChatWindow = null;
                    JoinSplitWindow();
                }
            };
            _splitChatWindow = window;
            _chatSplit = true;
            if (split != null)
                split.Source = img_join;
            window.Show();
        }

        private void JoinSplitWindow()
        {
            Control splitContent = _splitDetachedContent ?? GetSplitContent();
            if (!_chatSplit || splitContent == null || ContentArea == null)
                return;
            _chatSplit = false;
            Window window = _splitChatWindow;
            _splitChatWindow = null;
            if (window != null)
            {
                global::Avalonia.Controls.ContentControl shellHost = window.FindControl<global::Avalonia.Controls.ContentControl>("ShellContent");
                if (shellHost != null)
                    shellHost.Content = null;
                else
                    window.Content = null;
                window.Close();
            }
            if (!ContentArea.Children.Contains(splitContent))
            {
                splitContent.SetValue(Grid.ColumnProperty, 2);
                splitContent.SetValue(Grid.RowProperty, 0);
                ContentArea.Children.Add(splitContent);
            }
            ContentArea.ColumnDefinitions[0].MinWidth = 172;
            ContentArea.ColumnDefinitions[0].MaxWidth = double.PositiveInfinity;
            double savedSidebar = Settings.ConvListWidth > 0 ? Settings.ConvListWidth : (_splitSidebarWidth.Value > 0 ? _splitSidebarWidth.Value : 300);
            ContentArea.ColumnDefinitions[0].Width = new GridLength(savedSidebar);
            ContentArea.ColumnDefinitions[1].MinWidth = 0;
            ContentArea.ColumnDefinitions[1].Width = _splitSplitterWidth;
            ContentArea.ColumnDefinitions[2].MinWidth = 0;
            ContentArea.ColumnDefinitions[2].Width = _splitChatWidth;
            if (this.FindControl<Control>("SkypeSplitter") is Control sp2) { sp2.IsVisible = true; if (sp2.Parent is Control spp2) spp2.IsVisible = true; }
            MinWidth = _splitWindowMinWidth > 0 ? _splitWindowMinWidth : 0;
            if (Settings.SaveWindowPosition && Settings.Width > 0)
            {
                Width = Settings.Width;
                Height = Settings.Height;
            }
            else
            {
                Width = _splitWindowWidth > 0 ? _splitWindowWidth : Width;
            }
            _splitDetachedContent = null;
            if (split != null)
                split.Source = img_split;
        }
        private string ApplyMentionClickables(string message_body)
        {
            if (string.IsNullOrEmpty(message_body))
                return message_body;

            try
            {
                var configurations = Universal.Plugin?.ClickableConfigurations;
                if (configurations == null || configurations.Length == 0)
                    return message_body;

                return MentionHelper.ApplyMentionClickables(
                    message_body,
                    vmodel?.SelectedConversation,
                    configurations,
                    _recordedMentions);
            }
            catch
            {
                return message_body;
            }
        }

        #endregion

        #endregion

        #region Calls

        private ContentControl frame;
        private CallScreen screen;
        private CallScreen.LocationChangeEventArgs location;
        protected CallScreen.LocationChangeEventArgs initial_location =
            new CallScreen.LocationChangeEventArgs(Settings.HideLeftHandSide != true, false);

        protected virtual CallScreen.LocationChangeEventArgs GetInitialCallLocation()
        {
            return new CallScreen.LocationChangeEventArgs(Settings.HideLeftHandSide != true, false);
        }

        protected internal async void InitiateCall(Conversation conversation, bool is_answering_call = false)
        {
            if (!vmodel.CheckCallEligibility(conversation))
                return;

            CallScreen.LocationChangeEventArgs initial_location = GetInitialCallLocation();

            if (TWR_ORIGINAL_HEIGHT == default)
                TWR_ORIGINAL_HEIGHT = TopbarWindowRow.Height.Value;
            if (SIDEBAR_SPLITTER_ORIGINAL_WIDTH == default)
                SIDEBAR_SPLITTER_ORIGINAL_WIDTH = SkypeSplitterColumn.Width;
            if (SIDEBAR_ORIGINAL_MINWIDTH == default)
                SIDEBAR_ORIGINAL_MINWIDTH = SidebarColumn.MinWidth;
            if (TWR_ORIGINAL_MINHEIGHT == default)
                TWR_ORIGINAL_MINHEIGHT = TopbarWindowRow.MinHeight;
            if (TWR_ORIGINAL_MAXHEIGHT_CALLS == default)
                TWR_ORIGINAL_MAXHEIGHT_CALLS = TopbarWindowRow.MaxHeight;
            if (CBR_ORIGINAL_HEIGHT == default)
                CBR_ORIGINAL_HEIGHT = ChatButtonRow.Height.Value;
            SIDEBAR_ORIGINAL_WIDTH = SidebarColumn.Width.Value;
            TopbarWindowRow.MinHeight = 250;
            TopbarWindowRow.MaxHeight = ChatArea.Bounds.Height * 0.7;
            TopbarWindowRow.Height = new GridLength(ChatArea.Bounds.Height * 0.7); // TODO: Retain this across reboots and sessions
            ChatButtonRow.Height = new GridLength(0);

            screen = new CallScreen(conversation, initial_location, is_answering_call);
            screen.HangUpRequested += OnHangUp;
            screen.LocationChangeRequested += OnLocationChanged;
            frame = new ContentControl();
            frame.Content = screen;
            SetCallPageLocation(initial_location);

            await screen.StartCall(false);

            if (Settings.ScrollToBottomOnCall)
                ScrollConversationToEnd();
        }

        private void OnLocationChanged(object sender, CallScreen.LocationChangeEventArgs e)
        {
            SetCallPageLocation(e);
        }

        private void OnHangUp(object sender, EventArgs e)
        {
            SetCallPageLocation(null);
        }

        private void SetCallPageLocation(CallScreen.LocationChangeEventArgs location, bool storeChatStatus = true)
        {
            if (frame != null)
            {
                frame.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                frame.VerticalContentAlignment = VerticalAlignment.Stretch;
                frame.HorizontalAlignment = HorizontalAlignment.Stretch;
                frame.VerticalAlignment = VerticalAlignment.Stretch;
            }

            if (location == null)
            {
                Settings.HideLeftHandSide = this.location.SidebarToggle ? false : true;
                Settings.Save();
                SetCallPageLocation(new CallScreen.LocationChangeEventArgs(true, true), false); // quickly reset stuff
                if (FillWindowHost.Content == frame)
                    FillWindowHost.Content = null;
                if (FillMessagePanelHost.Content == frame)
                    FillMessagePanelHost.Content = null;
                ChatProfileArea.IsVisible = true;
                FillMessagePanelHost.IsVisible = false;
                TopbarWindowRow.MinHeight = TWR_ORIGINAL_MINHEIGHT;
                TopbarWindowRow.MaxHeight = TWR_ORIGINAL_MAXHEIGHT_CALLS;
                TopbarWindowRow.Height = new GridLength(TWR_ORIGINAL_HEIGHT);
                ChatButtonRow.Height = new GridLength(CBR_ORIGINAL_HEIGHT);
                if (screen != null)
                {
                    screen.HangUpRequested -= OnHangUp;
                    screen.LocationChangeRequested -= OnLocationChanged;
                    screen.IsVisible = false;
                    frame.IsVisible = false;
                    screen = null;
                    frame.Content = null;
                    frame = null;
                }
                this.location = null;
                SetWindow(WindowType.Chat, true);
            }
            else
            {
                this.location = location;
                // Disable it here (bugfix)
                ChatProfileArea.IsVisible = false;
                // Show ContentArea here, as it is visible in all cases except with both sidebar and chat hidden
                ContentArea.IsVisible = true;
                // Same for this, but with chat hidden only now
                ChatTopBarSplitter.IsVisible = false;
                ChatTopbarSplitterRow.MaxHeight = 0;

                if (storeChatStatus)
                    initial_location.ChatToggle = location.ChatToggle;

                if (FillWindowHost.Content == frame)
                    FillWindowHost.Content = null;
                if (FillMessagePanelHost.Content == frame)
                    FillMessagePanelHost.Content = null;

                // Show sidebar
                if (location.SidebarToggle)
                {
                    SidebarColumn.Width = new GridLength(SIDEBAR_ORIGINAL_WIDTH);
                    SidebarColumn.MinWidth = SIDEBAR_ORIGINAL_MINWIDTH;
                    SkypeSplitterColumn.Width = SIDEBAR_SPLITTER_ORIGINAL_WIDTH;
                }
                // Show chat
                if (location.ChatToggle)
                {
                    if (TWR_HEIGHT_CALLS_CHAT == default)
                        TWR_HEIGHT_CALLS_CHAT = ChatArea.Bounds.Height * 0.7;
                    TopbarWindowRow.Height = new GridLength(TWR_HEIGHT_CALLS_CHAT);
                    MessageWindowRow.Height = new GridLength(1, GridUnitType.Star);
                    TopbarWindowRow.MaxHeight = ChatArea.Bounds.Height * 0.7;
                    ChatTopBarSplitter.IsVisible = true;
                    ChatTopbarSplitterRow.MaxHeight = int.MaxValue;
                }
                // Show everything
                if (location.SidebarToggle && location.ChatToggle)
                {
                    TopbarWindowRow.Height = new GridLength(TWR_ORIGINAL_HEIGHT);
                    MessageWindowRow.Height = new GridLength(1, GridUnitType.Star);
                    FillMessagePanelHost.IsVisible = true;
                    FillMessagePanelHost.Content = frame;
                    return;
                }
                // Show nothing
                if (!location.SidebarToggle && !location.ChatToggle)
                {
                    ContentArea.IsVisible = false;
                    FillWindowHost.Content = frame;
                    return;
                }
                // Hide sidebar
                if (!location.SidebarToggle)
                {
                    SIDEBAR_ORIGINAL_WIDTH = SidebarColumn.Width.Value;
                    SidebarColumn.Width = new GridLength(0);
                    SidebarColumn.MinWidth = 0;
                    SkypeSplitterColumn.Width = new GridLength(0);
                }
                // Hide chat
                else if (!location.ChatToggle)
                {
                    TWR_HEIGHT_CALLS_CHAT = TopbarWindowRow.ActualHeight;
                    TopbarWindowRow.Height = new GridLength(1, GridUnitType.Star);
                    MessageWindowRow.Height = new GridLength(0);
                    TopbarWindowRow.MaxHeight = Double.PositiveInfinity;
                }
                // We fill the message panel in sidebar or chat shown cases
                FillMessagePanelHost.IsVisible = true;
                FillMessagePanelHost.Content = frame;
            }
        }

        #endregion

        #region Conversation

        private void ClearConversation()
        {
            Universal.Plugin.TypingUsersList.Clear();
            ConversationItemsList.ItemsSource = null;
            vmodel.ClearActiveConversation();
        }

        private ListBox _forumList;

        private async Task LoadForumPosts(ServerChannel channel)
        {
            vmodel.ForumPosts.Clear();
            if (Universal.Plugin is IForum forum)
            {
                ForumPost[] posts = await forum.GetForumPosts(channel.Identifier);
                if (posts != null)
                {
                    foreach (ForumPost post in posts.OrderByDescending(x => x.Timestamp))
                        vmodel.ForumPosts.Add(post);
                }
            }
        }

        private void ShowForumPosts()
        {
            if (ConversationItemsList != null)
                ConversationItemsList.IsVisible = false;
            if (_forumList == null)
            {
                _forumList = new ListBox();
                _forumList.Background = Brushes.Transparent;
                _forumList.BorderThickness = new Thickness(0);
                _forumList.ItemsSource = vmodel.ForumPosts;
                _forumList.SelectionChanged += ForumList_SelectionChanged;
                _forumList.ItemTemplate = new FuncDataTemplate<ForumPost>((post, _) =>
                {
                    if (post == null)
                        return new TextBlock();
                    StackPanel sp = new StackPanel { Margin = new Thickness(12, 10, 12, 10), HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Stretch };
                    TextBlock title = new TextBlock { Text = post.DisplayName ?? post.Identifier, FontWeight = FontWeight.Bold, FontSize = 16, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Center };
                    title.Bind(TextBlock.ForegroundProperty, title.GetResourceObservable("Text.HighContrast"));
                    sp.Children.Add(title);
                    string date = post.Timestamp != default ? post.Timestamp.ToLocalTime().ToString("MMM d, yyyy") : string.Empty;
                    string meta = post.MessageCount.ToString() + " messages";
                    meta += " · " + (string.IsNullOrEmpty(date) ? "" : date + " · ") + "Forum post";
                    TextBlock metaTb = new TextBlock { Text = meta, FontSize = 12, TextAlignment = TextAlignment.Center, HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
                    metaTb.Bind(TextBlock.ForegroundProperty, metaTb.GetResourceObservable("Text.MediumContrast"));
                    sp.Children.Add(metaTb);
                    if (!string.IsNullOrEmpty(post.LastMessagePreview))
                    {
                        TextBlock preview = new TextBlock { Text = post.LastMessagePreview, FontSize = 12, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
                        preview.Bind(TextBlock.ForegroundProperty, preview.GetResourceObservable("Text.LowContrast"));
                        sp.Children.Add(preview);
                    }
                    Border border = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(12, 6, 12, 6) };
                    border.Bind(Border.BorderBrushProperty, border.GetResourceObservable("Text.LowContrast"));
                    border.Child = sp;
                    return border;
                });
            }
            Grid parent = ConversationItemsList?.Parent as Grid;
            if (parent != null && !parent.Children.Contains(_forumList))
            {
                Grid.SetRow(_forumList, Grid.GetRow(ConversationItemsList));
                parent.Children.Add(_forumList);
            }
            _forumList.IsVisible = true;
        }

        private void HideForumPosts()
        {
            if (_forumList != null)
                _forumList.IsVisible = false;
            if (ConversationItemsList != null)
                ConversationItemsList.IsVisible = true;
        }

        private async void ForumList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_forumList?.SelectedItem is not ForumPost post)
                return;
            _forumList.SelectedItem = null;
            await OpenThreadInNewWindow(post.ThreadId ?? post.Identifier, post.DisplayName);
        }

        internal async void ThreadWidget_PointerReleased(object sender, PointerReleasedEventArgs e)
        {
            if (sender is Control c && c.DataContext is Message item && item.Thread != null)
            {
                await OpenThreadInNewWindow(item.Thread.Identifier, item.Thread.Name);
                e.Handled = true;
            }
        }

        private async Task OpenThreadInNewWindow(string threadId, string title)
        {
            if (string.IsNullOrEmpty(threadId))
                return;
            Conversation conv = vmodel.ConversationList?.FirstOrDefault(c => c.Identifier == threadId)
                ?? vmodel.ServerList?.SelectMany(s => s.Channels ?? Enumerable.Empty<ServerChannel>()).FirstOrDefault(c => c.Identifier == threadId);
            if (conv == null)
                conv = new ServerChannel(title ?? threadId, threadId, (vmodel.SelectedConversation as ServerChannel)?.ParentServerID ?? string.Empty, 0, ChannelType.Standard);
            var prevActive = Universal.ActiveViewModel;
            MainViewModel tvm = new MainViewModel();
            Universal.ActiveViewModel = prevActive;
            tvm.SelectedConversation = conv;
            try
            {
                List<ConversationItem> items = await Universal.Plugin.FetchMessages(conv, Fetch.Newest, 50, null);
                foreach (ConversationItem item in items?.OrderBy(x => x.Time) ?? Enumerable.Empty<ConversationItem>())
                    tvm.ActiveConversation.Add(item);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[Forum] Failed to load thread: " + ex.Message);
            }
            Control chat = Universal.Theme switch
            {
                "Skype4" => new Skymu.Skype4.Chat(),
                "Skype5" => new Skymu.Skype5.Chat(),
                "Skype6" => new Skymu.Skype6.Chat(),
                "Skype7" => new Skymu.Skype7.Chat(),
                _ => new ListBox { ItemsSource = tvm.DisplayConversation, Background = Brushes.Transparent, BorderThickness = new Thickness(0) }
            };
            Window window = CreateSplitShellWindow(chat, title ?? conv.DisplayName ?? "Thread", false);
            if (window is MainWindowBase mwb) mwb.vmodel = tvm;
            window.DataContext = tvm;
            window.Width = 700;
            window.Height = 600;
            try
            {
                string themeName = Universal.Theme ?? "Skype7";
                using (var s = Avalonia.Platform.AssetLoader.Open(new Uri($"avares://Skymu/Themes/{themeName}/Assets/Universal/chat.ico")))
                    window.Icon = new WindowIcon(s);
            }
            catch { }
            window.Show();
            var itemsControl = window.GetVisualDescendants().OfType<global::Avalonia.Controls.ItemsControl>().FirstOrDefault(x => x.Name == "ConversationItemsList");
            if (itemsControl != null)
                itemsControl.ItemsSource = tvm.DisplayConversation;
        }

        private async Task SetConversation()
        {
            _userScrolledUp = false;
            ClearConversation();
            OnConversationSelecting();
            SetWindow(WindowType.Chat);
            PlaceholderTextMTB = Universal.Lang.Format(
                "sCHAT_TYPE_HERE_DIALOG",
                vmodel.SelectedConversation?.DisplayName
            );
            if (MessageTextBox.IsFocused)
            {
                if (MessageTextBox.Tag as string == TAG_PLACEHOLDER)
                    RemovePlaceholder(MessageTextBox);
            }
            else
            {
                SetPlaceholder(MessageTextBox, PlaceholderTextMTB, true);
            }
            if (SendMsgButton != null) SendMsgButton.IsEnabled = CheckIfMessageSendable(MessageTextBox);
            Spinner.IsVisible = true;

            if (vmodel.SelectedConversation is ServerChannel sc && sc.ChannelType == ChannelType.Forum)
            {
                await LoadForumPosts(sc);
                ShowForumPosts();
                Spinner.IsVisible = false;
                UpdateMessageSendButtonState();
                return;
            }

            HideForumPosts();

            await vmodel.SetConversation();

            if (vmodel.SelectedConversation == null)
                return;

            ConversationItemsList.ItemsSource = ResolveConversationItems();
            Spinner.IsVisible = false;
            ScrollConversationToEnd();
            UpdateMessageSendButtonState();
        }

        protected virtual System.Collections.IEnumerable ResolveConversationItems() => vmodel.DisplayConversation;

        private void ScrollConversationToEnd()
        {
            var conversation = vmodel.SelectedConversation;
            _userScrolledUp = false;
            Dispatcher.UIThread.Post(() =>
            {
                if (vmodel.SelectedConversation != conversation)
                    return;
                _userScrolledUp = false;
                if (_conversationScrollViewer == null)
                    HandleConversationItems();

                object lastItem = GetLastConversationItem();
                if (lastItem != null)
                    ConversationItemsList.ScrollIntoView(lastItem);
                _conversationScrollViewer?.ScrollToEnd();
                Dispatcher.UIThread.Post(() =>
                {
                    if (vmodel.SelectedConversation != conversation)
                        return;
                    _userScrolledUp = false;
                    object newestItem = GetLastConversationItem();
                    if (newestItem != null)
                        ConversationItemsList.ScrollIntoView(newestItem);
                    _conversationScrollViewer?.ScrollToEnd();
                }, DispatcherPriority.Loaded);
            }, DispatcherPriority.Loaded);
        }

        private object GetLastConversationItem()
        {
            return (ConversationItemsList?.ItemsSource as System.Collections.IEnumerable)
                ?.Cast<object>()
                .LastOrDefault();
        }

        private void HandleConversationItems()
        {
            if (ConversationItemsList == null)
                return;

            if (_conversationScrollViewer != null)
                _conversationScrollViewer.ScrollChanged -= ConversationScrollChanged;

            ConversationItemsList.ApplyTemplate();
            _conversationScrollViewer =
                ConversationItemsList.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();

            if (_conversationScrollViewer == null)
            {
                if (_conversationScrollResolveAttempts++ < 8)
                    Dispatcher.UIThread.Post(HandleConversationItems, DispatcherPriority.Loaded);
                return;
            }

            _conversationScrollResolveAttempts = 0;
            _conversationScrollViewer.ScrollChanged += ConversationScrollChanged;
            if (!IsLoadingConversation && !_userScrolledUp)
                _conversationScrollViewer.ScrollToEnd();
            OnConversationItemsBound();
        }

        private void ConversationScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (_conversationScrollViewer == null || e.ExtentDelta.Y != 0)
                return;

            _userScrolledUp =
                _conversationScrollViewer.Offset.Y
                < _conversationScrollViewer.Extent.Height - _conversationScrollViewer.Viewport.Height - 10;
        }

        #endregion

        #region Emoji picker

        private void InitializeEmojiPicker()
        {
            if (_emojiPickerInitialized)
                return;
            _emojiPickerInitialized = true;

            foreach (var (emojiKey, emojiFilename) in vmodel.GetUniqueEmojiList())
            {
                var border = new Border
                {
                    Width = 28,
                    Height = 28,
                    Margin = new Thickness(1),
                    Background = Brushes.Transparent,
                    Cursor = new Cursor(StandardCursorType.Hand),
                };
                ToolTip.SetTip(border, SharedServices.ConvertHexKeyToUnicode(emojiKey));
                try
                {
                    var sliceControl = Formatter.MakeEmoji(emojiFilename);
                    sliceControl.Tag = emojiFilename;
                    border.Child = sliceControl;
                    border.PointerReleased += EmojiBox_Click;
                    border.PointerEntered += (s, ev) =>
                        ((Border)s).Background = new SolidColorBrush(
                            Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF)
                        );
                    border.PointerExited += (s, ev) => ((Border)s).Background = Brushes.Transparent;
                    EmojiWrapPanel.Children.Add(border);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[EMOJI] Failed to load emoji: {emojiFilename} - {ex.Message}");
                }
            }
        }

        private void SetEmojiPickerAnimation(bool animate)
        {
            foreach (var child in EmojiWrapPanel.Children)
            {
                if (child is Border border && border.Child is SliceControl sc)
                {
                    sc.IsAnimation = animate;
                }
            }
        }

        private void EmojiBox_Click(object sender, PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
                return;
            var border = sender as Border;
            if (!(border?.Child is SliceControl sliceControlInside)) return;

            EmojiFlyout.IsOpen = false;
            RemovePlaceholder(MessageTextBox);

            string emojiFilename = sliceControlInside.Tag as string;
            var emojiKey = EmojiDictionary
                .Map.FirstOrDefault(kvp => kvp.Value == emojiFilename)
                .Key;
            if (string.IsNullOrEmpty(emojiKey)) return;

            int start = Math.Min(MessageTextBox.SelectionStart, MessageTextBox.SelectionEnd);
            int length = Math.Abs(MessageTextBox.SelectionEnd - MessageTextBox.SelectionStart);
            string text = MessageTextBox.Text ?? string.Empty;
            string insert = SharedServices.ConvertHexKeyToUnicode(emojiKey) + " ";

            MessageTextBox.Text = text.Remove(start, length).Insert(start, insert);
            MessageTextBox.CaretIndex = start + insert.Length;
            MessageTextBox.Focus();
            if (SendMsgButton != null) SendMsgButton.IsEnabled = CheckIfMessageSendable(MessageTextBox);
        }

        #endregion

        private void RefreshExtras()
        {
            ExtrasMenu.ItemsSource = null;
            ExtrasMenu.Items.Clear();
            ExtrasMenu.ItemsSource = GetExtras(GetExtrasMenuItem);
        }

        private void RefreshCreds(object sender = null, PropertyChangedEventArgs e = null)
        {
            ShowCreditText(GetCreditText());
        }
    }
}
