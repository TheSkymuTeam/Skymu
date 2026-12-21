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
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data.Converters;

namespace Skymu.Skype7
{
    public enum RecentRowMode
    {
        Skype,
        AlwaysShowLatestMessage,
    }

    public static class RecentRowSettings
    {
        public static RecentRowMode Mode { get; set; } = RecentRowMode.Skype;
    }

    public sealed class RecentRowSubtitleConverter : IMultiValueConverter
    {
        public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            string text = Pick(values);
            if (parameter as string == "visibility")
                return !string.IsNullOrEmpty(text);
            return text ?? string.Empty;
        }

        private static string Pick(IList<object?> values)
        {
            if (values == null)
                return null;

            string preview = Clean(values.Count > 0 ? values[0] as string : null);
            int unread = values.Count > 1 && values[1] is int count ? count : 0;
            object third = values.Count > 2 ? values[2] : null;

            if (RecentRowSettings.Mode == RecentRowMode.AlwaysShowLatestMessage)
                return preview;

            if (unread > 0 && preview != null)
                return preview;

            if (third is string status)
                return Clean(status);

            return null;
        }

        private static string Clean(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;
            return text.Trim();
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}
