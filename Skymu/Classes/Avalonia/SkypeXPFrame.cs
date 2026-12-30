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

// Todo pixel perfect accuracy, we own the whole frame so its eazy

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Skymu.Controls;
using Skymu.UI;
using Skymu.Managers.Settings;
using Skymu.Managers.Sounds;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Skymu.Avalonia
{
    // basically just le epic aeros but xp mode and fully drawn by avalonia (no pinvoke/dwm)
    internal class SkypeXPFrame
    {
        // slightly rounded, a bit more on top like Luna . tweak it if it looks weird .
        private static readonly CornerRadius RoundedCorners = new CornerRadius(8, 8, 4, 4);
        private const double TitleBarHeight = 25;

        // keeps the icon/title/buttons from getting eaten by the rounded corners and the top edge .
        private const double ContentTopInset = 0;
        private const double ContentSideInset = 6;

        private readonly Window _window;
        private readonly Grid _frameArea;
        private readonly Grid _windowArea;
        private readonly Random _random = new Random(); // rolls the dice on which easter egg video you get

        private Border _frame;
        private Grid _titleBar;
        private SliceControl _split, _minimize, _maximize, _close;
        private Image _icon;
        private TextBlock _title;
        private Bitmap _imgMaximize, _imgRestore;
        private Thickness _originalWindowAreaMargin;
        private readonly List<Control> _clickable = new List<Control>();

        public SkypeXPFrame(Window window, Grid frameArea, Grid windowArea)
        {
            _window = window;
            _frameArea = frameArea;
            _windowArea = windowArea;
        }

        #region Setup

        public void Apply()
        {
            _window.SystemDecorations = SystemDecorations.None; // hide ALL system chromes
            // the frame owns the top margin . WindowArea has to start under the title bar or it gets drawn on top of it, and then where did the buttons go ?
            // left/right/bottom still come from the AXAML .
            _windowArea.Margin = new Thickness(4,4,4,4);
            Thickness m = _windowArea.Margin;
            _originalWindowAreaMargin = new Thickness(m.Left, TitleBarHeight, m.Right, m.Bottom);
            _windowArea.Margin = _originalWindowAreaMargin;
            _window.ExtendClientAreaToDecorationsHint = true;

            // the window itself goes see-through, the rounded border below paints the actual frame .
            _window.TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
            _window.Background = Brushes.Transparent;

            _imgMaximize = LoadSheet("maximize");
            _imgRestore = LoadSheet("restore");

            BuildTitleBar();
            WrapInRoundedFrame();

            _titleBar.PointerPressed += TitleBar_PointerPressed;
            _window.Activated += (s, e) => ApplyActiveState(true);
            _window.Deactivated += (s, e) => ApplyActiveState(false);
            _window.PropertyChanged += OnWindowPropertyChanged;
        }

        private void WrapInRoundedFrame()
        {
            Control content = _window.Content as Control ?? _frameArea;
            _window.Content = null;

            _frame = new Border
            {
                CornerRadius = RoundedCorners,
                ClipToBounds = true,
                Child = content,
            };
            _frame.Bind(Border.BackgroundProperty, _frame.GetResourceObservable("Active.Background"));
            _window.Content = _frame;
        }

        private void BuildTitleBar()
        {
            _titleBar = new Grid
            {
                Height = TitleBarHeight,
                VerticalAlignment = VerticalAlignment.Top,
            };
            _titleBar.Bind(Panel.BackgroundProperty, _titleBar.GetResourceObservable("Active.Titlebar"));
            _titleBar.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
            _titleBar.ColumnDefinitions.Add(new ColumnDefinition(121, GridUnitType.Pixel));

            // left side, icon + title
            _icon = new Image
            {
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Source = ImageHelper.Load("Universal/brand_logo-window-frame.png"),
            };
            if (_window.TryFindResource("LongIconStyle", _window.ActualThemeVariant, out var iconTheme)
                && iconTheme is ControlTheme ct)
                _icon.Theme = ct;
            _icon.PointerPressed += async (s, e) =>
            {
                if (e.GetCurrentPoint(_window).Properties.IsLeftButtonPressed)
                    await PlayEasterEgg();
            };

            _title = new TextBlock
            {
                VerticalAlignment = VerticalAlignment.Center,
                FontFamily = new FontFamily("Arial"),
                FontSize = 13,
                FontWeight = FontWeight.Bold,
                ZIndex = 2,
                Text = _window.Title,
            };
            _title.Bind(TextBlock.ForegroundProperty, _title.GetResourceObservable("Text.HighContrast"));

            var left = new StackPanel
            {
                Margin = new Thickness(ContentSideInset - 6, ContentTopInset - 1, 0, 0),
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            left.Children.Add(_icon);
            left.Children.Add(new Grid { Margin = new Thickness(6, 0), Children = { _title } });
            Grid.SetColumn(left, 0);

            // right side, the caption buttons
            _split = MakeButton("split", 26, () => Universal.NotImplemented("Split Window"));
            _minimize = MakeButton("minimize", 24, () => _window.WindowState = WindowState.Minimized);
            _maximize = MakeButton("maximize", 24, ToggleMaximize);
            _close = MakeButton("close", 42, () => _window.Close());
            _maximize.Source = _imgMaximize;

            var buttons = new StackPanel
            {
                Margin = new Thickness(0, ContentTopInset, ContentSideInset, 0),
                Orientation = Orientation.Horizontal,
            };
            buttons.Children.Add(_split);
            buttons.Children.Add(_minimize);
            buttons.Children.Add(_maximize);
            buttons.Children.Add(_close);
            Grid.SetColumn(buttons, 1);

            _titleBar.Children.Add(left);
            _titleBar.Children.Add(buttons);

            _clickable.AddRange(new Control[] { _icon, _split, _minimize, _maximize, _close });

            // first child so it sits behind WindowArea, same as it did in the AXAML .
            _frameArea.Children.Insert(0, _titleBar);
        }

        private SliceControl MakeButton(string name, double width, Action onClick)
        {
            var b = new SliceControl
            {
                Name = name,
                Width = width,
                Height = 18,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(-1, 0, 0, 0),
                HoverTransition = true,
                SliceMode = 0,
                ElementCount = 4,
                StackDirection = Orientation.Vertical,
                DefaultIndex = 0,
                HoverIndex = 1,
                PressedIndex = 2,
                Source = LoadSheet(name),
            };
            b.PointerReleased += (s, e) =>
            {
                if (e.InitialPressMouseButton == MouseButton.Left)
                    onClick();
            };
            return b;
        }

        private static Bitmap LoadSheet(string name) =>
            ImageHelper.Load($"Universal/frame_basic_{name}.png");

        #endregion

        #region Behaviour

        private async Task PlayEasterEgg()
        {
            await SoundManager.PlayAsync("BUSY");
            // 12% chance to get the other upload, yes it's rigged .
            string url = _random.Next(0, 100) < 12
                ? Universal.EASTER_CHANTE_SKYPE
                : Universal.EASTER_SKYPE_SOUNDS_REMIX;
            Universal.OpenURL(url);
        }

        private void ToggleMaximize()
        {
            _window.WindowState = _window.WindowState == WindowState.Normal
                ? WindowState.Maximized
                : WindowState.Normal;
        }

        private void TitleBar_PointerPressed(object sender, PointerPressedEventArgs e)
        {
            if (!e.GetCurrentPoint(_window).Properties.IsLeftButtonPressed)
                return;

            if (e.Source is Visual source)
                foreach (var c in _clickable)
                    if (ReferenceEquals(c, source) || c.IsVisualAncestorOf(source))
                        return;

            if (e.ClickCount == 2)
                ToggleMaximize();
            else
                _window.BeginMoveDrag(e);
        }

        private void OnWindowPropertyChanged(object sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property == Window.WindowStateProperty)
                OnWindowStateChanged();
            else if (e.Property == Window.TitleProperty)
                _title.Text = _window.Title;
        }

        private void OnWindowStateChanged()
        {
            bool maximized = _window.WindowState == WindowState.Maximized;

            // square corners when maximized, round ones against the screen edge look weird .
            _frame.CornerRadius = maximized ? new CornerRadius(0) : RoundedCorners;

            if (_originalWindowAreaMargin.Top == 0)
                return;

            if (maximized)
            {
                _maximize.Source = _imgRestore;
                _frameArea.Margin = new Thickness(0, 5, 0, 0);
                _windowArea.Margin = new Thickness(
                    _originalWindowAreaMargin.Left,
                    _originalWindowAreaMargin.Top - 4,
                    _originalWindowAreaMargin.Right,
                    _originalWindowAreaMargin.Bottom);
            }
            else
            {
                _maximize.Source = _imgMaximize;
                _frameArea.Margin = new Thickness(0);
                _windowArea.Margin = _originalWindowAreaMargin;
            }
        }

        private void ApplyActiveState(bool active)
        {
            foreach (var b in new[] { _close, _minimize, _maximize, _split })
                b.DefaultIndex = active ? 0 : 3;

            if (SettingsManager.FallbackFillColors)
            {
                _titleBar.Background = GetBrush("Background");
                _frame.Background = GetBrush("Background");
                return;
            }

            string prefix = active ? "Active" : "Inactive";
            _titleBar.Background = GetBrush(prefix + ".Titlebar");
            _frame.Background = GetBrush(prefix + ".Background");
        }

        private IBrush GetBrush(string key)
        {
            Application.Current.TryGetResource(key, _window.ActualThemeVariant, out var resource);
            return resource as IBrush;
        }

        #endregion
    }
}