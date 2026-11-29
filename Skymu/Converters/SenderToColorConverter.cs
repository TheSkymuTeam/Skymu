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


using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Yggdrasil.Models;

namespace Skymu.Converters
{
    // decides username color based on who message is from
    public class SenderToColorConverter : IMultiValueConverter
    {
        public object Convert(
            IList<object?> values,
            Type targetType,
            object? parameter,
            CultureInfo culture
        )
        {
            string identifier = values != null && values.Count > 0 ? values[0] as string : null;
            bool isForwarded = values != null && values.Count > 1 && values[1] is bool forwarded && forwarded;

            // messages from servers carry the author's resolved role color
            // fall back to the active server's member list for messages restored from the local database
            uint roleColor = values != null && values.Count > 2 ? ToUInt(values[2]) : 0;
            if (roleColor == 0)
                roleColor = ResolveRoleColorFromActiveServer(identifier);

            if (roleColor != 0)
            {
                return new SolidColorBrush(Color.FromRgb(
                    (byte)((roleColor >> 16) & 0xFF),
                    (byte)((roleColor >> 8) & 0xFF),
                    (byte)(roleColor & 0xFF)));
            }

            if (identifier != null && identifier == Universal.CurrentUser?.Identifier)
                return (SolidColorBrush)Application.Current.FindResource("Message.Author.Me");
            else if (isForwarded)
                return (SolidColorBrush)Application.Current.FindResource("Message.Author.Forward");
            else if (Universal.ActiveViewModel?.SelectedConversation is ServerChannel)
                return (SolidColorBrush)Application.Current.FindResource("Message.Author.Me");
            else
                return (SolidColorBrush)Application.Current.FindResource("Message.Author.Other");
        }

        private static uint ToUInt(object value)
        {
            if (value is uint uintValue)
                return uintValue;
            if (value is int intValue && intValue > 0)
                return (uint)intValue;
            if (value is long longValue && longValue > 0)
                return (uint)longValue;
            if (value is string stringValue && uint.TryParse(stringValue, out uint parsed))
                return parsed;
            return 0;
        }

        private static uint ResolveRoleColorFromActiveServer(string authorIdentifier)
        {
            if (string.IsNullOrEmpty(authorIdentifier))
                return 0;

            var viewModel = Universal.ActiveViewModel;
            if (viewModel?.SelectedConversation is not ServerChannel channel || viewModel.ServerList == null)
                return 0;

            var server = viewModel.ServerList.FirstOrDefault(s => s.Identifier == channel.ParentServerID);
            var member = server?.Members?.FirstOrDefault(
                m => m.User != null && m.User.Identifier == authorIdentifier);

            return member == null ? 0 : member.GetRoleColor();
        }

        public object ConvertBack(
            object value,
            Type[] targetTypes,
            object parameter,
            CultureInfo culture
        )
        {
            throw new NotSupportedException();
        }
    }
}