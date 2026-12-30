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

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Labs.Gif;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Skymu.Caching;
using Skymu.UI;

namespace Skymu.Controls
{
    public sealed class InlineGifControl : UserControl
    {
        private const double MaxDisplayWidth = 260;
        private const double MaxDisplayHeight = 220;

        private static Cursor _handCursor;

        private readonly string _url;
        private readonly string _label;
        private readonly bool _useSafetyPrompt;
        private readonly SliceControl _spinner;
        private readonly GifImage _gif;
        private readonly TextBlock _fallback;
        private MemoryStream _gifStream;
        private byte[] _loadedBytes;
        private CancellationTokenSource _loadCts;
        private bool _isAttached;

        public InlineGifControl(string url, string label, bool useSafetyPrompt = false)
        {
            _url = url;
            _label = string.IsNullOrEmpty(label) ? url : label;
            _useSafetyPrompt = useSafetyPrompt;

            var root = new Grid
            {
                Background = Brushes.Transparent,
                ClipToBounds = true,
                Width = 240,
                Height = 180,
            };

            _spinner = new SliceControl
            {
                Width = 18,
                Height = 18,
                HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Center,
                VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center,
                DefaultIndex = 0,
                ElementCount = 72,
                AnimationFps = 60,
                IsAnimation = true,
                SliceMode = 0,
                StackDirection = global::Avalonia.Layout.Orientation.Vertical,
                HoverIndex = -1,
                PressedIndex = -1,
            };

            _gif = new GifImage
            {
                Stretch = Stretch.Uniform,
                IsVisible = false,
            };

            _fallback = new TextBlock
            {
                Text = _label,
                Foreground = Application.Current?.FindResource("Text.Hyperlink") as IBrush ?? Brushes.Blue,
                TextDecorations = TextDecorations.Underline,
                TextWrapping = TextWrapping.Wrap,
                HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Center,
                VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center,
                Margin = new Thickness(4),
                IsVisible = false,
            };

            root.Children.Add(_spinner);
            root.Children.Add(_gif);
            root.Children.Add(_fallback);
            Content = root;

            PointerPressed += OnPointerPressed;
            PointerEntered += (sender, e) => Cursor = HandCursor;
            PointerExited += (sender, e) => Cursor = null;
        }

        private static Cursor HandCursor
        {
            get
            {
                try
                {
                    return _handCursor ??= new Cursor(StandardCursorType.Hand);
                }
                catch
                {
                    return null;
                }
            }
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            _isAttached = true;

            if (_spinner.Source == null)
                _spinner.Source = ImageHelper.Load("Universal/anim_spinner.png");

            if (_loadedBytes != null)
            {
                ShowGif(_loadedBytes);
                return;
            }

            _spinner.IsVisible = true;
            _gif.IsVisible = false;
            _fallback.IsVisible = false;

            _loadCts?.Dispose();
            _loadCts = new CancellationTokenSource();
            _ = LoadAsync(_loadCts.Token);
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            _isAttached = false;
            _loadCts?.Cancel();
            _loadCts?.Dispose();
            _loadCts = null;
            _gif.Source = null;
            _gifStream?.Dispose();
            _gifStream = null;
            _loadedBytes = null;
            _gif.IsVisible = false;
            _fallback.IsVisible = false;
            _spinner.IsVisible = false;
            base.OnDetachedFromVisualTree(e);
        }

        private async Task LoadAsync(CancellationToken cancellationToken)
        {
            try
            {
                byte[] bytes = await AnimatedGifCache.Default.GetAsync(
                    _url,
                    cancellationToken
                ).ConfigureAwait(false);
                if (cancellationToken.IsCancellationRequested)
                    return;

                await Dispatcher.UIThread.InvokeAsync(() => ShowGif(bytes));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch
            {
                if (!cancellationToken.IsCancellationRequested)
                    await Dispatcher.UIThread.InvokeAsync(ShowFallback);
            }
        }

        private void ShowGif(byte[] bytes)
        {
            if (!_isAttached)
                return;

            _loadedBytes = bytes;

            if (TryGetDisplaySize(bytes, out var size))
            {
                Width = size.Width;
                Height = size.Height;
                if (Content is Grid root)
                {
                    root.Width = size.Width;
                    root.Height = size.Height;
                }
            }

            try
            {
                MemoryStream previous = _gifStream;
                _gifStream = new MemoryStream(bytes, writable: false);
                _gif.Source = _gifStream;
                previous?.Dispose();

                _spinner.IsVisible = false;
                _fallback.IsVisible = false;
                _gif.IsVisible = true;
            }
            catch
            {
                ShowFallback();
            }
        }

        private void ShowFallback()
        {
            _spinner.IsVisible = false;
            _gif.IsVisible = false;
            _fallback.IsVisible = true;
            Width = Math.Max(Width, 120);
            Height = Math.Max(Height, 24);
            if (Content is Grid root)
            {
                root.Width = double.NaN;
                root.Height = double.NaN;
            }
        }

        private static bool TryGetDisplaySize(byte[] bytes, out Size size)
        {
            size = default;
            if (bytes == null || bytes.Length < 10)
                return false;

            int width = bytes[6] | (bytes[7] << 8);
            int height = bytes[8] | (bytes[9] << 8);
            if (width <= 0 || height <= 0)
                return false;

            double scale = Math.Min(1, Math.Min(MaxDisplayWidth / width, MaxDisplayHeight / height));
            size = new Size(Math.Max(1, width * scale), Math.Max(1, height * scale));
            return true;
        }

        private void OnPointerPressed(object sender, PointerPressedEventArgs e)
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                return;

            e.Handled = true;
            Universal.OpenURL(_url, _useSafetyPrompt);
        }
    }
}
