/*==========================================================*/
// Copyright c The Skymu Team and other contributors.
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
                || Matches(replyTarget, message);

            if (!editing)
                return null;

            return GetPostItNoteYellow();
        }

        private static bool Matches(Message target, Message message)
        {
            if (target == null || message == null)
                return false;

            return ReferenceEquals(target, message)
                || (target.Identifier != null && target.Identifier == message.Identifier);
        }

        private static IBrush GetPostItNoteYellow()
        {
            try
            {
                if (Application.Current != null
                    && Application.Current.TryGetResource("post-it-note-yellow", Application.Current.ActualThemeVariant, out var res)
                    && res is IBrush brush)
                    return brush;

                if (Application.Current != null
                    && Application.Current.TryGetResource("post-it-note-yellow", null, out var res2))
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
