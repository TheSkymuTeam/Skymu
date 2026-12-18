/*==========================================================*/
// Copyright c The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
// ============================================================
// Modification or redistribution of this code is governed
// by the terms set out in the GNU GPL 2.0 or later.
// ============================================================
// License: https://www.skymu.app/licenses/gpl-2.0
// SPDX-License-Identifier: GPL-2.0-or-later
// ============================================================ */

using System;
using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Yggdrasil.Enumerations;

namespace Skymu.Converters
{
    public class ChannelTypeLabelConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is ChannelType chan)
            {
                switch (chan)
                {
                    case ChannelType.Voice:
                        return "Voice channel";
                    case ChannelType.Forum:
                        return "Forum";
                    case ChannelType.Announcement:
                        return "Announcement channel";
                    case ChannelType.ReadOnly:
                        return "Read-only channel";
                    case ChannelType.NoAccess:
                        return "You do not have access to this channel.";
                    default:
                        return "Text channel";
                }
            }
            return "Text channel";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return BindingOperations.DoNothing;
        }
    }
}
