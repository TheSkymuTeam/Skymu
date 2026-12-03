using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Skymu;

namespace Skymu.Converters
{
    public sealed class IdentifierToSelfAvatarWidthConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            var id = value as string;
            var isSelf = !string.IsNullOrEmpty(id) && id == Universal.CurrentUser?.Identifier;
            return isSelf ? 108.0 : 72.0;
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public sealed class IsSelfConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var id = value as string;
            return !string.IsNullOrEmpty(id) && id == Universal.CurrentUser?.Identifier;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return AvaloniaProperty.UnsetValue;
        }
    }

    public sealed class NotSelfFromIdentifierConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            var id = value as string;
            var isSelf = !string.IsNullOrEmpty(id) && id == Universal.CurrentUser?.Identifier;
            return !isSelf;
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public sealed class IdentifierToSelfBubbleBrushConverter : IValueConverter
    {
        private static readonly IBrush Incoming = new SolidColorBrush(Color.Parse("#C7EDFC"));
        private static readonly IBrush Outgoing = new SolidColorBrush(Color.Parse("#E5F7FD"));

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            var id = value as string;
            var isSelf = !string.IsNullOrEmpty(id) && id == Universal.CurrentUser?.Identifier;
            return isSelf ? Outgoing : Incoming;
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public sealed class IdentifierToSelfBubbleMarginConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            var id = value as string;
            var isSelf = !string.IsNullOrEmpty(id) && id == Universal.CurrentUser?.Identifier;
            return isSelf ? new Thickness(0) : new Thickness(0, 0, 32, 0);
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public sealed class IsSelfFromIdentifierConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            var id = value as string;
            return !string.IsNullOrEmpty(id) && id == Universal.CurrentUser?.Identifier;
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public sealed class CountGreaterThanZeroConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            var count = value switch
            {
                int i => i,
                long l => (int)l,
                uint u => (int)u,
                _ => 0
            };
            return count > 0;
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public sealed class CompactRecentsNameForegroundConverter : IMultiValueConverter
    {
        private static readonly IBrush Selected = new SolidColorBrush(Color.Parse("#1A1A1A"));
        private static readonly IBrush Unread = new SolidColorBrush(Color.Parse("#FF8C00"));
        private static readonly IBrush Read = new SolidColorBrush(Color.Parse("#2B2B30"));

        public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            var unread = values.Count > 0 && values[0] is int c && c > 0;
            var selected = values.Count > 1 && values[1] is true;
            if (selected)
                return Selected;
            return unread ? Unread : Read;
        }
    }

    public sealed class CompactGroupNameForegroundConverter : IMultiValueConverter
    {
        private static readonly IBrush Selected = new SolidColorBrush(Color.Parse("#1A1A1A"));
        private static readonly IBrush Unread = new SolidColorBrush(Color.Parse("#F07A1A"));
        private static readonly IBrush Read = new SolidColorBrush(Color.Parse("#2B2B30"));

        public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            var unread = values.Count > 0 && values[0] is int c && c > 0;
            var selected = values.Count > 1 && values[1] is true;
            if (selected)
                return Selected;
            return unread ? Unread : Read;
        }
    }

    public sealed class CompactRecentsFontWeightConverter : IMultiValueConverter
    {
        public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            var unread = values.Count > 0 && values[0] is int c && c > 0;
            var selected = values.Count > 1 && values[1] is true;
            // opening the chat clears the bold , only an unread row that isn't open stays bold
            return unread && !selected ? FontWeight.Bold : FontWeight.Normal;
        }
    }

    public sealed class ShowSenderAndNotSelfConverter : IMultiValueConverter
    {
        public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            var showSender = values.Count > 0 && values[0] is true;
            var isSelf = values.Count > 1 && values[1] is true;
            return showSender && !isSelf;
        }
    }

    public sealed class SelfAvatarColumnConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => new GridLength(value is true ? 108 : 72);

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public sealed class PresenceCutoutBrushConverter : IValueConverter
    {
        private static readonly IBrush Idle = new SolidColorBrush(Color.Parse("#F5FCFE"));
        private static readonly IBrush Selected = new SolidColorBrush(Color.Parse("#C7EDFC"));

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => value is true ? Selected : Idle;

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public sealed class NotBoolConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => value is not true;

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public sealed class SelfMessageBubbleBrushConverter : IValueConverter
    {
        private static readonly IBrush Incoming = new SolidColorBrush(Color.Parse("#C7EDFC"));
        private static readonly IBrush Outgoing = new SolidColorBrush(Color.Parse("#E5F7FD"));

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => value is true ? Outgoing : Incoming;

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public sealed class BoolToThicknessConverter : IValueConverter
    {
        public Thickness TrueThickness { get; set; }
        public Thickness FalseThickness { get; set; }

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => value is true ? TrueThickness : FalseThickness;

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public sealed class SidebarSubtitleConverter : IMultiValueConverter
    {
        public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            var text = Pick(values);
            if (targetType == typeof(bool))
                return !string.IsNullOrWhiteSpace(text);
            return text;
        }

        private static string Pick(IList<object?> values)
        {
            if (values == null)
                return "";
            foreach (var value in values)
            {
                if (value is string s && !string.IsNullOrWhiteSpace(s)
                    && s.IndexOf("participant", StringComparison.OrdinalIgnoreCase) < 0)
                    return s;
                if (value is Array arr)
                    return arr.Length == 1 ? "1 member" : $"{arr.Length} members";
                if (value is int n)
                    return n == 1 ? "1 member" : $"{n} members";
            }
            return "";
        }
    }

    public sealed class TextBoxHintVisibilityConverter : IMultiValueConverter
    {
        public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            var length = values.Count > 0 ? values[0] : null;
            var textLen = length switch
            {
                int i => i,
                string s => s?.Length ?? 0,
                _ => 1
            };
            var focused = values.Count > 1 && values[1] is true;
            return textLen == 0 && !focused;
        }
    }
}