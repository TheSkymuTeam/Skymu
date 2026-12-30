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
using Skymu.Audio.Sounds;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Skymu.Avalonia
{
    // basically just le epic aeros but xp mode and fully drawn by avalonia (no pinvoke/dwm)
    // afaik it's pixel perfect accurate now
    internal class SkypeXPFrame
    {
        private const double TitleBarHeight = 24;

        // keeps the icon/title/buttons from getting eaten by the rounded corners and the top edge .
        private const double ContentTopInset = -1;
        private const double ContentSideInset = 5;

        private readonly Window _window;
        private readonly Grid _frameArea;
        private readonly Grid _windowArea;
        private readonly Random _random = new Random(); // rolls the dice on which easter egg video you get

        private Border _frame;
        private Grid _titleBar;
        private SliceControl _split, _minimize, _maximize, _close;
        private Image _icon;
        private StackPanel _buttons;
        private Border _leftCorner, _rightCorner;
        private Panel _grips;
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
            _windowArea.Margin = new Thickness(2, 0, 2, 2);
            _window.Classes.Add("BasicFrame"); // some special behaviors for the windows (this will NYATT do anything in non mainwindow's)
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
                ClipToBounds = true,
                BorderThickness = new Thickness(1),
                BorderBrush = GetBrush("Active.Border"),
                Child = new Panel { Children = { content, (_grips = MakeResizeGrips()) } },
            };
            _frame.Bind(Border.BackgroundProperty, _frame.GetResourceObservable("Active.Background"));
            _frame.SizeChanged += (s, e) => UpdateCornerClip();
            _window.Content = _frame;
        }

        private Panel MakeResizeGrips()
        {
            var grips = new Panel
            {
                Margin = new Thickness(-1),
                IsVisible = _window.CanResize && _window.WindowState == WindowState.Normal,
            };

            void Add(WindowEdge edge, StandardCursorType cursor, HorizontalAlignment horizontal,
                VerticalAlignment vertical, double width, double height, Thickness margin)
            {
                var grip = new Border
                {
                    Width = width,
                    Height = height,
                    Margin = margin,
                    HorizontalAlignment = horizontal,
                    VerticalAlignment = vertical,
                    Background = Brushes.Transparent,
                    Cursor = new Cursor(cursor),
                };
                grip.PointerPressed += (s, e) =>
                {
                    if (!e.GetCurrentPoint(_window).Properties.IsLeftButtonPressed)
                        return;
                    _window.BeginResizeDrag(edge, e);
                    e.Handled = true;
                };
                grips.Children.Add(grip);
            }

            Add(WindowEdge.West, StandardCursorType.LeftSide, HorizontalAlignment.Left,
                VerticalAlignment.Stretch, 5, double.NaN, new Thickness(0));
            Add(WindowEdge.East, StandardCursorType.RightSide, HorizontalAlignment.Right,
                VerticalAlignment.Stretch, 5, double.NaN, new Thickness(0));
            Add(WindowEdge.North, StandardCursorType.TopSide, HorizontalAlignment.Stretch,
                VerticalAlignment.Top, double.NaN, 4, new Thickness(0, 0, 119, 0));
            Add(WindowEdge.South, StandardCursorType.BottomSide, HorizontalAlignment.Stretch,
                VerticalAlignment.Bottom, double.NaN, 5, new Thickness(0));
            Add(WindowEdge.NorthWest, StandardCursorType.TopLeftCorner, HorizontalAlignment.Left,
                VerticalAlignment.Top, 6, 6, new Thickness(0));
            Add(WindowEdge.NorthEast, StandardCursorType.TopRightCorner, HorizontalAlignment.Right,
                VerticalAlignment.Top, 6, 6, new Thickness(0));
            Add(WindowEdge.SouthWest, StandardCursorType.BottomLeftCorner, HorizontalAlignment.Left,
                VerticalAlignment.Bottom, 8, 8, new Thickness(0));
            Add(WindowEdge.SouthEast, StandardCursorType.BottomRightCorner, HorizontalAlignment.Right,
                VerticalAlignment.Bottom, 8, 8, new Thickness(0));

            return grips;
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
                Margin = new Thickness(4, 0, 0, 0),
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
                Margin = new Thickness(0, 0, 0, 2),
                Text = _window.Title,
            };
            _title.Bind(TextBlock.ForegroundProperty, _title.GetResourceObservable("Text.HighContrast"));

            var left = new StackPanel
            {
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

            _buttons = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, ContentTopInset, ContentSideInset, 0),
                Orientation = Orientation.Horizontal,
            };
            _buttons.Children.Add(_split);
            _buttons.Children.Add(_minimize);
            _buttons.Children.Add(_maximize);
            _buttons.Children.Add(_close);
            Grid.SetColumn(_buttons, 1);

            _titleBar.Children.Add(left);
            _titleBar.Children.Add(_buttons);

            _leftCorner = MakeCornerPixel(HorizontalAlignment.Left);
            _rightCorner = MakeCornerPixel(HorizontalAlignment.Right);
            _titleBar.Children.Add(_leftCorner);
            _titleBar.Children.Add(_rightCorner);

            _clickable.AddRange(new Control[] { _icon, _split, _minimize, _maximize, _close });

            // first child so it sits behind WindowArea, same as it did in the AXAML .
            _frameArea.Children.Insert(0, _titleBar);
        }

        private Border MakeCornerPixel(HorizontalAlignment alignment)
        {
            var pixel = new Border
            {
                Width = 1,
                Height = 1,
                HorizontalAlignment = alignment,
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = false,
                Background = GetBrush("Active.Border"),
            };
            Grid.SetColumnSpan(pixel, 2);
            return pixel;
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
            await Sounds.PlayAsync("BUSY");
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
            UpdateCornerClip();
            _grips.IsVisible = _window.CanResize && _window.WindowState == WindowState.Normal;
            _leftCorner.IsVisible = _rightCorner.IsVisible = !maximized;
            _frame.BorderThickness = new Thickness(maximized ? 0 : 1);
            _buttons.Margin = maximized
                ? new Thickness(0, 0, 9, 0)
                : new Thickness(0, ContentTopInset, ContentSideInset, 0);
            _icon.Margin = new Thickness(maximized ? 5 : 4, 0, 0, 0);

            if (_originalWindowAreaMargin.Top == 0)
                return;

            if (maximized)
            {
                _maximize.Source = _imgRestore;
                _frameArea.Margin = new Thickness(0, 5, 0, 0);
                _windowArea.Margin = new Thickness(4, 21, 4, 4);
            }
            else
            {
                _maximize.Source = _imgMaximize;
                _frameArea.Margin = new Thickness(0);
                _windowArea.Margin = _originalWindowAreaMargin;
            }
        }

        private void UpdateCornerClip()
        {
            if (_window.WindowState == WindowState.Maximized)
            {
                _frame.Clip = null;
                return;
            }

            double w = _frame.Bounds.Width;
            double h = _frame.Bounds.Height;
            _frame.Clip = new PolylineGeometry(new[]
            {
                new Point(2, 0), new Point(w - 2, 0), new Point(w - 2, 1), new Point(w - 1, 1),
                new Point(w - 1, 2), new Point(w, 2), new Point(w, h), new Point(0, h),
                new Point(0, 2), new Point(1, 2), new Point(1, 1), new Point(2, 1),
            }, true);
        }

        private void ApplyActiveState(bool active)
        {
            _frame.BorderBrush = _leftCorner.Background = _rightCorner.Background =
                active ? GetBrush("Active.Border") : GetBrush("Inactive.Border");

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