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
using System.Globalization;
using Avalonia.Data.Converters;



namespace Skymu.Converters
{
    // parse string as int
    public class StringToIntegerConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is int intValue)
            {
                return intValue.ToString(CultureInfo.InvariantCulture);
            }
            return "0";
        }

        public object ConvertBack(
            object value,
            Type targetType,
            object parameter,
            CultureInfo culture
        )
        {
            if (
                value is string stringValue
                && int.TryParse(
                    stringValue,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out int result
                )
            )
            {
                return result;
            }
            return 0;
        }
    }
}