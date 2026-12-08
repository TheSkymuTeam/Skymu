/*==========================================================*/
// Copyright © The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
/*==========================================================*/
// Modification or redistribution of this code is governed
// by the terms set out in the GNU General Public License 3.0.
/*==========================================================*/
// License: https://www.skymu.app/licenses/gpl-3.0
// SPDX-License-Identifier: GPL-3.0-or-later
/*==========================================================*/

using Skymu.ViewModels;
using System;
using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Yggdrasil.Models;

namespace Skymu.Converters
{
    public class CompactConversationTypeConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is DirectMessage dm)
            {
                return MainViewModel.GetIntFromStatus(dm.Partner.ConnectionStatus);
            }
            else if (value is Group)
            {
                return 21; // group icon index
            }
            return 0; // unknown status icon index
        }

        public object ConvertBack(
            object value,
            Type targetType,
            object parameter,
            CultureInfo culture
        )
        {
            return BindingOperations.DoNothing;
        }
    }
}
