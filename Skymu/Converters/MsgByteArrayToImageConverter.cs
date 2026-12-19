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

using Skymu.Helpers;
using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;

namespace Skymu.Converters
{
    public class MsgByteArrayToImageConverter : IValueConverter
    {
        private static readonly ConditionalWeakTable<byte[], Bitmap> _cache = new ConditionalWeakTable<byte[], Bitmap>();
        private static readonly object _gate = new object();
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            byte[] raw = ConversionHelpers.RetrieveImageAttachment(value);
            if (raw == null)
                return null;

            try
            {
                int decodeWidth = 512;
                if (parameter != null && int.TryParse(parameter.ToString(), out int p) && p > 0)
                    decodeWidth = p;

                lock (_gate)
                {
                    if (_cache.TryGetValue(raw, out Bitmap cached) && cached != null)
                    {
                        try { _ = cached.PixelSize; return cached; } catch { _cache.Remove(raw); }
                    }
                }

                Bitmap bmp = ImageHelper.GenerateFromArray(raw, decodeWidth);
                if (bmp != null)
                {
                    lock (_gate)
                    {
                        _cache.Remove(raw);
                        _cache.Add(raw, bmp);
                    }
                }
                return bmp;
            }
            catch
            {
                return null;
            }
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
