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

using Avalonia.Data.Converters;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Yggdrasil.Models;

namespace Skymu.Converters
{
    public class AuthorDisplayNameConverter : IMultiValueConverter
    {
        public object Convert(
            IList<object> values,
            Type targetType,
            object parameter,
            CultureInfo culture
        )
        {
            User author = values != null && values.Count > 0 ? values[0] as User : null;
            string displayName = author?.DisplayName;

            if (values == null || values.Count < 2 || !(values[1] is bool showNicknames) || !showNicknames)
                return displayName;

            var viewModel = Universal.ActiveViewModel;
            if (viewModel?.SelectedConversation is not ServerChannel channel || viewModel.ServerList == null)
                return displayName;

            var server = viewModel.ServerList.FirstOrDefault(s => s.Identifier == channel.ParentServerID);
            string nickname = server?.Members?.FirstOrDefault(
                m => m.User?.Identifier == author?.Identifier
            )?.Nickname;

            return string.IsNullOrEmpty(nickname) ? displayName : nickname;
        }

        public object[] ConvertBack(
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
