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

using Skymu.Helpers;
using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace Skymu.Converters
{
    // loads assets, given an asset path
    // this is used only in shared XAML files (such as the ones in /Forms)
    // for theme-specific assets, directly reference the path instead
    public class AssetLoader : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var image_path = value as string;
            if (image_path == null)
                return null;

            if (image_path.StartsWith("/")) image_path = image_path.Substring(1); // just in case
            return ImageHelper.LoadFromPackUri($"avares://Skymu/Themes/{Universal.Theme}/{image_path}");
        }

        public object ConvertBack(
            object value,
            Type targetType,
            object parameter,
            CultureInfo culture
        )
        {
            throw new NotImplementedException();
        }
    }
}
