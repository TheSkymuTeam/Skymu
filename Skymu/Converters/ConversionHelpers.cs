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
using Skymu.Preferences;
using System;
using Avalonia.Media.Imaging;
using Yggdrasil.Models;
using Yggdrasil.Enumerations;
using Avalonia;
using Avalonia.Media;
using System.ComponentModel;

namespace Skymu.Converters
{
    internal class ConversionHelpers
    {
        internal static byte[] RetrieveImageAttachment(object value)
        {
            Attachment[] arr = value as Attachment[];
            if (
                arr == null
                || arr.Length < 1
                || (
                    arr[0].Type != AttachmentType.Image
                    && arr[0].Type != AttachmentType.ThumbnailImage
                )
            )
                return null;

            byte[] bytes = arr[0].File;
            if (bytes == null || bytes.Length == 0)
                return null;

            return bytes;
        }

    }

}
