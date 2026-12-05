/*==========================================================*/
// Copyright c The Skymu Team and other contributors.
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

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Skymu.Helpers;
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
            Orientation = Avalonia.Layout.Orientation.Horizontal;
            Rebuild();
        }

        private void Rebuild()
        {
            Children.Clear();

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
                source = ImageHelper.GenerateFromArray(attachment.File);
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
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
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
