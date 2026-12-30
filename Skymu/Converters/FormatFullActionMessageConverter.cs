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

using Skymu.UI;
using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Styling;
using Skymu.Formatting;
using Yggdrasil.Models;

namespace Skymu.Converters
{
    public sealed class FormatFullActionMessageConverter : IValueConverter
    {
        public ControlTheme ViewerStyle { get; set; }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var msg = value as Message;
            if (msg == null)
                return AvaloniaProperty.UnsetValue;

            var tb = Formatter.Parse(msg.Text, false, ViewerStyle);

            tb.Inlines.Insert(0, new InlineUIContainer()
            {
                Child = new Border()
                {
                    Width = 4
                }
            });
            tb.Inlines.Insert(0, new Run()
            {
                Text = msg.Author.DisplayName,
                Foreground = (SolidColorBrush)new SenderToColorConverter().Convert(
                    new object[] { msg.Author.Identifier, msg.IsForwarded, msg.RoleColor }, null, null, null)
            });

            return tb;
        }

        public object ConvertBack(
            object value,
            Type targetType,
            object parameter,
            CultureInfo culture
        ) => throw new NotSupportedException();
    }
}
