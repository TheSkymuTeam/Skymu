/*==========================================================*/
// Copyright c The Skymu Team and other contributors.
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
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Skymu.UI;
using System;
using System.Collections.Generic;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Skymu.Controls
{
    public class MessageImages : WrapPanel
    {
        public static readonly StyledProperty<Attachment[]> AttachmentsProperty =
            AvaloniaProperty.Register<MessageImages, Attachment[]>(nameof(Attachments));

        public static readonly StyledProperty<double> MaxImageWidthProperty =
            AvaloniaProperty.Register<MessageImages, double>(nameof(MaxImageWidth), 300d);

        public static readonly StyledProperty<double> MaxImageHeightProperty =
            AvaloniaProperty.Register<MessageImages, double>(nameof(MaxImageHeight), 300d);

        public Attachment[] Attachments
        {
            get => GetValue(AttachmentsProperty);
            set => SetValue(AttachmentsProperty, value);
        }

        public double MaxImageWidth
        {
            get => GetValue(MaxImageWidthProperty);
            set => SetValue(MaxImageWidthProperty, value);
        }

        public double MaxImageHeight
        {
            get => GetValue(MaxImageHeightProperty);
            set => SetValue(MaxImageHeightProperty, value);
        }

        public event EventHandler<PointerReleasedEventArgs> OpenImage;

        static MessageImages()
        {
            AttachmentsProperty.Changed.AddClassHandler<MessageImages>((s, e) => s.Rebuild());
            MaxImageWidthProperty.Changed.AddClassHandler<MessageImages>((s, e) => s.Rebuild());
            MaxImageHeightProperty.Changed.AddClassHandler<MessageImages>((s, e) => s.Rebuild());
        }

        public MessageImages()
        {
            Orientation = global::Avalonia.Layout.Orientation.Horizontal;
            Rebuild();
        }

        protected override void OnAttachedToVisualTree(global::Avalonia.VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            if (Children.Count == 0 && Attachments != null)
                Rebuild();
        }

        protected override void OnDetachedFromVisualTree(global::Avalonia.VisualTreeAttachmentEventArgs e)
        {
            ClearImages();
            base.OnDetachedFromVisualTree(e);
        }

        private void ClearImages()
        {
            foreach (var child in Children)
            {
                if (child is Image img)
                {
                    if (img.Source is Bitmap bmp)
                        bmp.Dispose();
                    img.Source = null;
                }
            }
            Children.Clear();
        }

        private void Rebuild()
        {
            ClearImages();

            foreach (Attachment attachment in EnumerateImageAttachments(Attachments))
            {
                Image image = BuildImage(attachment);
                if (image != null)
                    Children.Add(image);
            }

            IsVisible = Children.Count > 0;
        }

        private static IEnumerable<Attachment> EnumerateImageAttachments(Attachment[] attachments)
        {
            if (attachments == null)
                yield break;

            foreach (Attachment attachment in attachments)
            {
                if (attachment == null)
                    continue;
                if (attachment.Type != AttachmentType.Image && attachment.Type != AttachmentType.ThumbnailImage)
                    continue;
                if (attachment.File == null || attachment.File.Length == 0)
                    continue;

                yield return attachment;
            }
        }

        private Image BuildImage(Attachment attachment)
        {
            Bitmap source;
            try
            {
                int decodeWidth = (int)Math.Max(1, Math.Min(MaxImageWidth, 512));
                source = ImageHelper.GenerateFromArray(attachment.File, decodeWidth);
            }
            catch
            {
                return null;
            }

            if (source == null)
                return null;

            var image = new Image
            {
                MaxWidth = MaxImageWidth,
                MaxHeight = MaxImageHeight,
                HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Left,
                VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Top,
                Cursor = new Cursor(StandardCursorType.Hand),
                Stretch = Stretch.Uniform,
                Source = source,
                Margin = new Thickness(0, 4, 4, 0),
                Tag = attachment,
            };

            image.PointerReleased += (s, e) => OpenImage?.Invoke(image, e);

            return image;
        }
    }
}
