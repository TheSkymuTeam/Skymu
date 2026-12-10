/*==========================================================*/
// Copyright c The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
/*==========================================================*/
// Modification or redistribution of this code is governed
// by the terms set out in the GNU GPL 2.0 or later.
/*==========================================================*/
// License: https://www.skymu.app/licenses/gpl-2.0
// SPDX-License-Identifier: GPL-2.0-or-later
/*==========================================================*/

using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;
using System;
using System.Collections.Generic;
using System.Globalization;
using Yggdrasil.Models;

namespace Skymu.Converters
{
    public class IsEditingMessageConverter : IMultiValueConverter
    {
        public object Convert(IList<object> values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values == null || values.Count < 1)
                return null;

            if (values[0] is not Message message)
                return null;

            Message editTarget = null;
            if (values.Count >= 2 && values[1] is Message m)
                editTarget = m;
            else
                editTarget = Universal.ActiveViewModel?.EditTarget;

            Message replyTarget = null;
            if (values.Count >= 3 && values[2] is Message r)
                replyTarget = r;
            else
                replyTarget = Universal.ActiveViewModel?.ReplyTarget;

            bool editing =
                Matches(editTarget, message)
                || Matches(replyTarget, message)
                || Matches(Universal.ActiveViewModel?.FlashTarget, message);

            if (!editing)
                return null;

            return GetHighlighter();
        }

        private static bool Matches(Message target, Message message)
        {
            if (target == null || message == null)
                return false;

            return ReferenceEquals(target, message)
                || (target.Identifier != null && target.Identifier == message.Identifier);
        }

        private static IBrush GetHighlighter()
        {
            try
            {
                if (Application.Current != null
                    && Application.Current.TryGetResource("Highlighter", Application.Current.ActualThemeVariant, out var res)
                    && res is IBrush brush)
                    return brush;

                if (Application.Current != null
                    && Application.Current.TryGetResource("Highlighter", null, out var res2))
                {
                    if (res2 is IBrush b2) return b2;
                    if (res2 is Color c) return new SolidColorBrush(c);
                }
            }
            catch
            {
            }

            return new SolidColorBrush(Color.Parse("#FEFF9C"));
        }
    }
}
