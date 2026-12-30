/*==========================================================*/
// Copyright � The Skymu Team and other contributors.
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
using Avalonia.Data;
using Avalonia.Data.Converters;
using Skymu.UI;

namespace Skymu.Converters
{
	public class ByteArrayToImageSourceConverter : IMultiValueConverter
	{
		public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
		{
			var bytes = values[0] as byte[];
			var type = values[1] as string;

			if (bytes != null && bytes.Length > 0)
			{
				return ImageHelper.GenerateAvatarImageFromArray(bytes);
			}

			if (type == "group")
				return Universal.GroupAvatar;
			else if (type == "unknown")
				return Universal.UnknownAvatar;
			else
				return Universal.AnonymousAvatar;
		}

		public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
		{
			return new object[] { BindingOperations.DoNothing, BindingOperations.DoNothing };
		}
	}
}
