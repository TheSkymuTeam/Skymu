using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Data.Converters;
using Avalonia.Layout;
using Avalonia.Media;
using Skymu.Formatting;
using Skymu.Formatting;
using System;
using System.Globalization;
using System.Linq;
using Yggdrasil.Models;

namespace Skymu.Converters
{
    public class ReactionEmojiConverter : IValueConverter
    {
        public static readonly ReactionEmojiConverter Instance = new ReactionEmojiConverter();

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string emoji = value as string;
            MessageReaction reaction = value as MessageReaction;
            if (reaction != null)
                emoji = reaction.Emoji;
            if (string.IsNullOrEmpty(emoji))
            {
                if (reaction != null && !string.IsNullOrEmpty(reaction.EmojiName))
                    return new TextBlock { Text = ":" + reaction.EmojiName + ":", VerticalAlignment = VerticalAlignment.Center };
                return new TextBlock { Text = "?", VerticalAlignment = VerticalAlignment.Center };
            }

            string emojiKey = string.Join("-", emoji.EnumerateRunes().Select(r => r.Value.ToString("X")));
            if (EmojiDictionary.Map.TryGetValue(emojiKey, out var emojiFilename))
            {
                return Formatter.MakeEmoji(emojiFilename);
            }

            return new TextBlock
            {
                Text = emoji,
                VerticalAlignment = VerticalAlignment.Center,
                FontFamily = new FontFamily("Segoe UI Emoji, Apple Color Emoji, Noto Color Emoji")
            };
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
