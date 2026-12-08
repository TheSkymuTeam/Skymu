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

using System;
using Avalonia.Data.Converters;
using Avalonia.Data;

namespace Skymu.Converters
{
    public class EnumToBooleanConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            if (value == null || parameter == null) return false;
            return value.ToString().Equals(parameter.ToString(), StringComparison.InvariantCultureIgnoreCase);
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            if (value == null || parameter == null) return BindingOperations.DoNothing;
            if ((bool)value)
            {
                var param = parameter.ToString();
                foreach (var enumType in new[] { targetType })
                {
                    if (enumType.IsEnum)
                        return Enum.Parse(enumType, param);
                }
                throw new ArgumentException($"targetType {targetType} is not an enum. Use x:Static or ensure binding targets an enum property.");
            }
            return BindingOperations.DoNothing;
        }
    }
}
