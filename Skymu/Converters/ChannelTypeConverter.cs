/*==========================================================*/
// Copyright © The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
/*==========================================================*/
// Modification or redistribution of this code is governed
// by the terms set out in the GNU AGPL, version 3.0.
/*==========================================================*/
// License: https://www.gnu.org/licenses/agpl-3.0.html
// SPDX-License-Identifier: AGPL-3.0-or-later
/*==========================================================*/

using Skymu.ViewModels;
using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Yggdrasil.Enumerations;
using Avalonia.Data;

namespace Skymu.Converters
{
    public class ChannelTypeConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is ChannelType chan)
            {
                return MainViewModel.GetIntFromChannelType(chan);
            }
            return 0;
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
