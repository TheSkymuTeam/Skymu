/*==========================================================*/
// Copyright © The Skymu Team and other contributors.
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
// using Emoji.Wpf; // Color Emoji Textblock. CAUSES PERFORMANCE DELAYS, DO NOT USE
using Avalonia.Controls; // Standard Textblock with unicode emoji in tahoma
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Markdig;
using Markdig.Extensions.Mathematics;
using Markdig.Helpers;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Skymu.Controls;
using Skymu.Emoji;
using Skymu.Helpers;
using Skymu.Preferences;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Yggdrasil.Models;
using static QRCoder.PayloadGenerator;
using AvaloniaInline = Avalonia.Controls.Documents.Inline;
using MarkdigBlock = Markdig.Syntax.Block;
using MarkdigInline = Markdig.Syntax.Inlines.Inline;
using MdTable = Markdig.Extensions.Tables.Table;
using MdTableCell = Markdig.Extensions.Tables.TableCell;
using MdTableRow = Markdig.Extensions.Tables.TableRow;

namespace Skymu.Formatting
{
    public sealed class HyperlinkRun : Run
    {
        public string Target { get; }
        public bool UseSafetyPrompt { get; }
        public bool IsInternal { get; }

        public HyperlinkRun(string text, string target, bool useSafetyPrompt = false, bool isInternal = false)
            : base(text)
        {
            Target = target;
            UseSafetyPrompt = useSafetyPrompt;
            IsInternal = isInternal;
            Foreground = Application.Current?.FindResource("Text.Hyperlink") as IBrush ?? Brushes.Blue;
            TextDecorations = Avalonia.Media.TextDecorations.Underline;
        }

        public void Invoke()
        {
            if (string.IsNullOrEmpty(Target))
                return;
            if (IsInternal)
                Universal.URIHandler(Target);
            else
                Universal.OpenURL(Target, UseSafetyPrompt);
        }
    }

    public class Formatter
    {
        private sealed class LinkRange
        {
            public int Start { get; }
            public int End { get; }
            public HyperlinkRun Run { get; }

            public LinkRange(int start, int end, HyperlinkRun run)
            {
                Start = start;
                End = end;
                Run = run;
            }
        }

        public static class BrushesStatic
        {
            // Gradient background
            public static readonly Brush CodeBackgroundBottom = new SolidColorBrush(
                Color.FromRgb(0xF2, 0xF2, 0xF2)
            );
            public static readonly Brush CodeBackgroundTop = new SolidColorBrush(
                Color.FromRgb(0xF9, 0xF9, 0xF9)
            );

            // Code text foreground
            public static readonly Brush CodeForeground = new SolidColorBrush(
                Color.FromRgb(0x55, 0x55, 0x55)
            ); // #757575

            // Drop shadow color
            public static readonly Effect ShadowGray = new DropShadowEffect
            {
                Color = Colors.Gray,
                BlurRadius = 3.5,
                OffsetX = 0,
                OffsetY = 0.5,
                Opacity = 0.5,
            };
        }

        private static bool IsEmojiTextElement(string element) // Checks if the selected text element is an emoji or not.
        {
            bool hasEmojiRune = false;

            foreach (var rune in element.EnumerateRunes())
            {
                int v = rune.Value;

                if (v == 0x200D || v == 0xFE0F)
                    return true;

                if (
                    (v >= 0x1F300 && v <= 0x1FAFF)
                    || // all types of emoji unicode stuff
                    (v >= 0x2600 && v <= 0x26FF)
                    || (v >= 0x2700 && v <= 0x27BF)
                    || (v >= 0x1F1E6 && v <= 0x1F1FF)
                )
                {
                    hasEmojiRune = true;
                }
            }

            return hasEmojiRune;
        }

        private static readonly MarkdownPipeline _pipeline = new MarkdownPipelineBuilder()
            //.UseAdvancedExtensions()   // All standard + extended features (tables, footnotes, task lists, etc.)
            .UseAlertBlocks() // GitHub-style [!NOTE], [!TIP], etc.
            .UseAbbreviations() // *[HTML]: Hyper Text Markup Language
            .UseAutoIdentifiers() // Automatically generate id attributes for headings
            .UseCitations() // ""citation"" style references
            .UseCustomContainers() // ::: fenced container blocks
            .UseDefinitionLists() // Definition lists (<dl>, <dt>, <dd>)
            .UseEmphasisExtras() // Strikethrough, subscript, superscript, insert, mark
            .UseFigures() // ^^^ figure blocks
            .UseFooters() // ^^ footer blocks
            .UseFootnotes() // [^ref] footnotes
            .UseGridTables() // Pandoc-style grid tables
            .UseMathematics() // $inline$ and $$block$$ math
            .UseMediaLinks() // Embed YouTube, Vimeo, etc.
            .UsePipeTables() // GitHub-style pipe tables
                             //.UseListExtras()        // (intentionally excluded)
            .UseTaskLists() // - [x] / - [ ] task checkboxes
            .UseDiagrams() // Mermaid / nomnoml diagram blocks
            .UseAutoLinks() // Auto-detect http:// and www. links
            .UseGenericAttributes() // {#id .class key=value}
            .Build();

        public static TextBlock Parse(string input, bool doNotFormat = false, ControlTheme theme = null) // The main function. You put text in, completely formatted textblock comes out. Ta da!!!!
        {
            var textBlock = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap, // otherwise text wouldn't go to a newline unless explicitly told to
            };

            if (theme != null)
            {
                textBlock.Theme = theme;
            }

            if (doNotFormat) // Just return a plain unformatted TextBlock
            {
                textBlock.Text = input;
                return textBlock;
            }

            // parse the input into a Markdig AST and walk it to produce Avalonia inlines
            // then add all the emoji-fied, linked, and markdown'ed inlines to the textblock
            var document = Markdown.Parse(input, _pipeline);
            ProcessMarkdigBlocks(textBlock.Inlines, document, input);
            AttachHyperlinkClickHandler(textBlock);

            // Return
            return textBlock;
        }

        private static Cursor _handCursor;
        private static Cursor HandCursor
        {
            get
            {
                try
                {
                    return _handCursor ??= new Cursor(StandardCursorType.Hand);
                }
                catch
                {
                    return null;
                }
            }
        }

        private static void AttachHyperlinkClickHandler(TextBlock textBlock)
        {
            var ranges = new List<LinkRange>();
            int offset = 0;
            CollectLinkRanges(textBlock.Inlines, ranges, ref offset);
            if (ranges.Count == 0)
                return;

            textBlock.PointerPressed += (sender, e) =>
            {
                if (!e.GetCurrentPoint(textBlock).Properties.IsLeftButtonPressed)
                    return;
                var link = FindHyperlink(textBlock, e.GetPosition(textBlock), ranges);
                if (link == null)
                    return;
                e.Handled = true;
                link.Invoke();
            };
            textBlock.PointerMoved += (sender, e) =>
                textBlock.Cursor = FindHyperlink(textBlock, e.GetPosition(textBlock), ranges) != null
                    ? HandCursor
                    : null;
            textBlock.PointerExited += (sender, e) => textBlock.Cursor = null;
        }

        private static void CollectLinkRanges(
            IEnumerable<AvaloniaInline> inlines,
            List<LinkRange> ranges,
            ref int offset
        )
        {
            foreach (var inline in inlines)
            {
                switch (inline)
                {
                    case HyperlinkRun link:
                        int linkLength = link.Text?.Length ?? 0;
                        ranges.Add(new LinkRange(offset, offset + linkLength, link));
                        offset += linkLength;
                        break;
                    case Run run:
                        offset += run.Text?.Length ?? 0;
                        break;
                    case Span span:
                        CollectLinkRanges(span.Inlines, ranges, ref offset);
                        break;
                    case LineBreak:
                        offset += Environment.NewLine.Length;
                        break;
                    case InlineUIContainer:
                        offset += 1;
                        break;
                }
            }
        }

        private static HyperlinkRun FindHyperlink(
            TextBlock textBlock,
            Point point,
            IReadOnlyList<LinkRange> ranges
        )
        {
            var padding = textBlock.Padding;
            var hit = textBlock.TextLayout.HitTestPoint(
                new Point(point.X - padding.Left, point.Y - padding.Top)
            );
            if (!hit.IsInside)
                return null;

            foreach (var range in ranges)
                if (hit.TextPosition >= range.Start && hit.TextPosition < range.End)
                    return range.Run;
            return null;
        }

        // loop for ProcessMarkdigBlock for all blocks
        private static void ProcessMarkdigBlocks(
            InlineCollection inlines,
            MarkdownDocument document,
            string input
        )
        {
            var blocks = document.ToList();
            for (int i = 0; i < blocks.Count; i++)
            {
                if (i > 0)
                {
                    int prevBlockEndLine =
                        blocks[i - 1].Span.End > 0
                            ? GetLineNumber(input, blocks[i - 1].Span.End)
                            : blocks[i - 1].Line;

                    int blankLines = blocks[i].Line - prevBlockEndLine - 1;
                    int lineBreaks = Math.Max(1, blankLines); // always at least 1
                    for (int b = 0; b < lineBreaks; b++)
                        inlines.Add(new LineBreak());
                }

                ProcessBlock(inlines, blocks[i]);
            }
        }

        private static int GetLineNumber(string source, int charOffset)
        {
            int line = 0;
            for (int i = 0; i < charOffset && i < source.Length; i++)
                if (source[i] == '\n')
                    line++;
            return line;
        }

        private static Border CreateCodeBlock(string codeText, bool inline = false)
        {
            return new Border
            {
                Padding = inline ? new Thickness(2, 0, 2, 0) : new Thickness(8),
                Margin = inline ? new Thickness(0) : new Thickness(2, 4, 2, 6),
                CornerRadius = new CornerRadius(0),
                VerticalAlignment = VerticalAlignment.Center,

                Background = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                    GradientStops = new GradientStops {
                                        new GradientStop(((SolidColorBrush)BrushesStatic.CodeBackgroundTop).Color, 0),
                                        new GradientStop(((SolidColorBrush)BrushesStatic.CodeBackgroundBottom).Color, 1)
                                    }
                }, // TODO : Relative points ? WTF Idk what it mean, please see if it's correct . -SK                
                Effect = (IEffect)BrushesStatic.ShadowGray,
                Child = new TextBlock
                {
                    Text = codeText,
                    FontFamily = new FontFamily("Consolas"),
                    Foreground = BrushesStatic.CodeForeground,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center,

                    Effect = new DropShadowEffect
                    {
                        Color = Colors.Black,
                        BlurRadius = 2,
                        OffsetX = 0,
                        OffsetY = 0.5,
                        Opacity = 0.15,
                    },
                },
            };
        }

        // converts a Markdig block node to Avalonia inlines for insertion
        private static void ProcessBlock(InlineCollection inlines, MarkdigBlock block)
        {
            switch (block)
            {
                case HeadingBlock heading:
                    {
                        var span = new Span { FontWeight = FontWeight.Bold };

                        switch (heading.Level)
                        {
                            case 1:
                                span.FontSize = 24;
                                break;
                            case 2:
                                span.FontSize = 20;
                                break;
                            case 3:
                                span.FontSize = 16;
                                break;
                            default:
                                span.FontSize = 16;
                                break;
                        }

                        if (heading.Inline != null)
                            ProcessInlines(span.Inlines, heading.Inline);

                        inlines.Add(span);
                        break;
                    }

                case ParagraphBlock para:
                {
                    if (para.Inline != null)
                    {
                        if (para.Inline.FirstOrDefault() is LiteralInline smallLit && smallLit.Content.ToString().StartsWith("-# "))
                        {
                            string original = smallLit.Content.ToString();
                            smallLit.Content = new StringSlice(original.Substring(3));
                            var smallSpan = new Span { FontSize = 10 };
                            ProcessInlines(smallSpan.Inlines, para.Inline);
                            inlines.Add(smallSpan);
                        }
                        else
                        {
                            ProcessInlines(inlines, para.Inline);
                        }
                    }

                        break;
                    }

                case QuoteBlock quote:
                    {
                        var stack = new StackPanel { Orientation = Orientation.Vertical };

                        var border = new Border
                        {
                            BorderBrush = Brushes.DarkGray,
                            BorderThickness = new Thickness(2, 0, 0, 0),
                            Padding = new Thickness(8, 0, 0, 0),
                            Child = stack,
                        };

                        foreach (var child in quote)
                        {
                            var tb = new TextBlock
                            {
                                Foreground = Brushes.Gray,
                                TextWrapping = TextWrapping.Wrap,
                            };

                            ProcessBlock(tb.Inlines, child);

                            stack.Children.Add(tb);
                        }

                        inlines.Add(new InlineUIContainer(border));
                        break;
                    }

                case ListBlock list:
                    {
                        int index = 1;

                        foreach (ListItemBlock item in list)
                        {
                            if (list.IsOrdered)
                                inlines.Add(new Run($"{index}. "));
                            else
                                inlines.Add(new Run("• "));

                            foreach (var child in item)
                                ProcessBlock(inlines, child);

                            inlines.Add(new LineBreak());
                            index++;
                        }

                        break;
                    }

                case MathBlock math:
                    {
                        inlines.Add(
                            new Run(math.Lines.ToString())
                            {
                                FontFamily = new FontFamily("Consolas"),
                                FontSize = 12,
                            }
                        );
                        break;
                    }

                case FencedCodeBlock fencedBlock:
                    {
                        var border = CreateCodeBlock(fencedBlock.Lines.ToString());
                        inlines.Add(new InlineUIContainer(border));
                        break;
                    }

                case CodeBlock codeBlock:
                    {
                        var border = CreateCodeBlock(codeBlock.Lines.ToString());
                        inlines.Add(new InlineUIContainer(border));
                        break;
                    }

                case ThematicBreakBlock _:
                    {
                        var line = new Avalonia.Controls.Shapes.Rectangle
                        {
                            Height = 1,
                            Fill = Brushes.Gray,
                            HorizontalAlignment = HorizontalAlignment.Stretch,
                        };

                        inlines.Add(
                            new InlineUIContainer(line) { BaselineAlignment = BaselineAlignment.Center }
                        );

                        break;
                    }

                case MdTable table:
                    {
                        var grid = new Grid { Margin = new Thickness(0, 4, 0, 4) };

                        int columnCount = table.FirstOrDefault() is MdTableRow firstRow
                            ? firstRow.Count
                            : 0;

                        for (int i = 0; i < columnCount; i++)
                            grid.ColumnDefinitions.Add(
                                new ColumnDefinition { Width = GridLength.Auto }
                            );

                        int rowIndex = 0;
                        bool isHeaderRow = true;

                        foreach (MdTableRow mdRow in table)
                        {
                            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                            int colIndex = 0;

                            foreach (MdTableCell mdCell in mdRow)
                            {
                                var tb = new TextBlock
                                {
                                    Margin = new Thickness(0, 0, 30, 0),
                                    TextWrapping = TextWrapping.Wrap,
                                };

                            foreach (var cellBlock in mdCell)
                            {
                                if (cellBlock is ParagraphBlock para && para.Inline != null)
                                    ProcessInlines(tb.Inlines, para.Inline);
                            }

                                if (isHeaderRow)
                                    tb.FontWeight = FontWeight.Bold;

                                Grid.SetRow(tb, rowIndex);
                                Grid.SetColumn(tb, colIndex);

                                grid.Children.Add(tb);
                                colIndex++;
                            }

                            isHeaderRow = false;
                            rowIndex++;
                        }

                        inlines.Add(new InlineUIContainer(grid));
                        break;
                    }

                default:
                    break;
            }
        }

        private static void ProcessInlines(InlineCollection inlines, ContainerInline container)
        {
            foreach (var node in container)
                ProcessInline(inlines, node);
        }

        // converts a Markdig inline node to Avalonia inlines
        private static void ProcessInline(InlineCollection inlines, MarkdigInline node)
        {
            switch (node)
            {
                case LiteralInline literal:
                    AddTextOrLinkOrClickable(inlines, literal.Content.ToString());
                    break;

                case EmphasisInline emphasis:
                {
                    var span = new Span();
                    ProcessInlines(span.Inlines, emphasis);

                        char delimiter = emphasis.DelimiterChar;
                        int count = emphasis.DelimiterCount;

                        if (delimiter == '*')
                        {
                            if (count >= 3)
                            {
                                span.FontWeight = FontWeight.Bold;
                                span.FontStyle = FontStyle.Italic;
                            }
                            else if (count == 2)
                                span.FontWeight = FontWeight.Bold;
                            else
                                span.FontStyle = FontStyle.Italic;
                        }
                        else if (delimiter == '~')
                        {
                            if (count == 2) //
                                span.TextDecorations = TextDecorations.Strikethrough;
                            else if (count == 1) //
                                span.BaselineAlignment = BaselineAlignment.Subscript;
                        }
                        else if (delimiter == '^')
                        {
                            span.BaselineAlignment = BaselineAlignment.Superscript;
                        }
                        else if (delimiter == '+') // ++insert++
                        {
                            span.TextDecorations = TextDecorations.Underline;
                        }
                        else if (delimiter == '=') // ==mark==
                        {
                            span.Background = Brushes.Yellow;
                        }

                        inlines.Add(span);
                        break;
                    }

                case CodeInline code:
                    {
                        inlines.Add(
                            new InlineUIContainer(CreateCodeBlock(code.Content, inline: true))
                            {
                                BaselineAlignment = BaselineAlignment.TextBottom,
                            }
                        );
                        break;
                    }

                case LinkInline link:
                    {
                        string display = string.Concat(
                            link.OfType<LiteralInline>().Select(l => l.Content.ToString())
                        );
                        string url = link.Url ?? string.Empty;
                        if (Uri.TryCreate(url, UriKind.Absolute, out Uri uri))
                        {
                            bool displayLooksLikeUrl =
                                Uri.TryCreate(display, UriKind.Absolute, out Uri displayUri) // thanks epicness
                                && displayUri.Host != uri.Host;
                            string label = string.IsNullOrEmpty(display) ? url : display;
                            if (InlineGifUrlResolver.TryResolve(uri, out var gifUri))
                                inlines.Add(MakeInlineGif(gifUri.AbsoluteUri, label, true));
                            else
                                inlines.Add(new HyperlinkRun(label, uri.AbsoluteUri, true));
                            if (displayLooksLikeUrl)
                                inlines.Add(
                                    new Run($" (warning, actual destination → {url})")
                                    {
                                        Foreground = Brushes.Red,
                                    }
                                );
                        }
                        else
                        {
                            inlines.Add(new Run(url));
                        }
                        break;
                    }

                case LineBreakInline lineBreak:
                    inlines.Add(new LineBreak());
                    break;

                case HtmlInline html:
                    inlines.Add(new Run(html.Tag));
                    break;

                case ContainerInline container:
                {
                    // generic container fallback
                    var span = new Span();
                    ProcessInlines(span.Inlines, container);
                    inlines.Add(span);
                    break;
                }

                default:
                    // skip
                    break;
            }
        }

        private static readonly Regex LinkRegex = new Regex(
    @"((?<![a-zA-Z0-9+.\-])(?:[a-zA-Z][a-zA-Z0-9+.\-]*://|(?i:mailto|skype):)[^\s]+)",
    RegexOptions.Compiled);

        // This function takes the source text and the inlines of the newly-created Span, and adds links,  ClickableItems, and animated emoticons to them. (After that, the text formatting is applied in
        // the main method, and the span, containg formatted text, is added to the global inline list. This, and the emoji-processing function only update the inline collection, and as such, return void.
        private static void AddTextOrLinkOrClickable(IList<AvaloniaInline> inlines, string text)
        {
            if (string.IsNullOrEmpty(text))
                return;

            int position = 0;

            char[] punctuation = new char[] { '.', ',', ';', ')', ']', '"', '\'' };

            while (position < text.Length)
            {
                int nextIndex = text.Length;
                Match nextLink = null;
                ClickableConfiguration nextClickableConfig = null;
                int clickableStartIndex = -1;

                Match m = LinkRegex.Match(text, position);
                if (m.Success)
                {
                    nextIndex = m.Index;
                    nextLink = m;
                }

                // find and set the next clickable to be parsed in the text (clickables defined in plugin)
                // this loop only checks for clickables in delimiters, not standalone clickables
                foreach (var config in Universal.Plugin.ClickableConfigurations)
                {
                    if (string.IsNullOrEmpty(config.DelimiterLeft))
                        continue;

                    int idx = text.IndexOf(
                        config.DelimiterLeft,
                        position,
                        StringComparison.Ordinal
                    );
                    if (idx >= 0 && idx < nextIndex)
                    {
                        nextIndex = idx;
                        nextClickableConfig = config;
                        clickableStartIndex = idx;
                        break;
                    }
                }

                // action

                // process all text until and the next match (the emojis can't be in any of the matches, hence why it's running here)
                if (nextIndex > position)
                {
                    string plain = text.Substring(position, nextIndex - position);
                    ProcessTextWithEmoji(inlines, plain); // start the emoticon adding, takes the same parameters as this function did
                    position = nextIndex;
                }

                // if the next match is a link, process it like so
                if (nextLink != null && nextLink.Index == nextIndex)
                {
                    if (nextLink.Groups[1].Success)
                    {
                        string url = nextLink.Groups[1].Value.TrimEnd(punctuation); // Standard links
                        if (Uri.TryCreate(url, UriKind.Absolute, out Uri uri))
                        {
                            if (InlineGifUrlResolver.TryResolve(uri, out var gifUri))
                                inlines.Add(MakeInlineGif(gifUri.AbsoluteUri, url));
                            else
                                inlines.Add(new HyperlinkRun(url, uri.AbsoluteUri));
                        }
                        else
                        {
                            inlines.Add(new Run(url));
                        }
                    }

                    position += nextLink.Length;
                    continue;
                }

                // if the next match is a Clickable, process it like so
                if (nextClickableConfig != null)
                {
                    int start = clickableStartIndex;
                    int end = start + nextClickableConfig.DelimiterLeft.Length;

                    string clickableText;

                    if (!string.IsNullOrEmpty(nextClickableConfig.DelimiterRight))
                    {
                        int closeIdx = text.IndexOf(
                            nextClickableConfig.DelimiterRight,
                            end,
                            StringComparison.Ordinal
                        );
                        if (closeIdx >= end)
                        {
                            // remove delimiters from displayed text
                            clickableText = text.Substring(end, closeIdx - end);
                            end = closeIdx + nextClickableConfig.DelimiterRight.Length;
                        }
                        else
                        {
                            // if there is no closing delimiter, fallback to text after left delimiter
                            clickableText = text.Substring(end, Math.Min(20, text.Length - end)); // or any fallback length
                            end = text.Length;
                        }
                    }
                    else
                    {
                        // left-only delimiter, take text immediately after delimiter
                        clickableText = text.Substring(end, Math.Min(20, text.Length - end)); // fallback length
                        end = text.Length;
                    }

                    inlines.Add(new HyperlinkRun(clickableText, string.Empty));

                    position = end;
                    continue;
                }

                // if nothing matched, break and add no inlines using this method
                if (nextIndex == text.Length)
                    break;
            }
        }

        private static void AddTextOrLinkOrClickable(InlineCollection inlines, string text)
        {
            var temp = new List<AvaloniaInline>();
            AddTextOrLinkOrClickable(temp, text);
            foreach (var il in temp)
                inlines.Add(il);
        }

        internal static InlineUIContainer MakeInlineGif(string url, string label, bool useSafetyPrompt = false)
        {
            return new InlineUIContainer(new InlineGifControl(url, label, useSafetyPrompt))
            {
                BaselineAlignment = BaselineAlignment.TextBottom,
            };
        }

        internal static SliceControl MakeEmoji(string emojiName)
        {
            Bitmap sourceImg = ImageHelper.LoadFromPackUri(
                $"avares://Skymu/Emoji/{emojiName}/views/default_20_anim/index.png"
            );
            var sliceControl = new SliceControl
            {
                Source = sourceImg,
                IsHitTestVisible = false,
                Width = 22, // 2px padding to fix image render clip bug
                Height = 20,
                Tag = emojiName,
                ElementCount = sourceImg.PixelSize.Height / 20,
                StackDirection = SpriteStackDirection.Vertical,
                DefaultIndex = 0,
                SliceMode = 0,
                Interactive = false,
                IsAnimation = true,
                AnimationFps = Settings.EmojiFps,
            };

            RenderOptions.SetBitmapInterpolationMode(sliceControl, BitmapInterpolationMode.None);
            RenderOptions.SetEdgeMode(sliceControl, EdgeMode.Aliased);
            return sliceControl;
        }

        private static readonly FontFamily EmojiFallbackFont =
            new FontFamily("Segoe UI Emoji, Apple Color Emoji, Noto Color Emoji");

        private static void ProcessTextWithEmoji(IList<AvaloniaInline> inlines, string text) // This function replaces Unicode emojis in the text with sexy inline animated emoticons.
        {
            var sb = new StringBuilder();

            void FlushText()
            {
                if (sb.Length == 0) return;
                inlines.Add(new Run(sb.ToString()));
                sb.Clear();
            }

            var enumerator = StringInfo.GetTextElementEnumerator(text);
            while (enumerator.MoveNext())
            {
                string element = (string)enumerator.Current;

                if (!IsEmojiTextElement(element))
                {
                    sb.Append(element);
                    continue;
                }

                FlushText();

                string emojiKey = string.Join(
                    "-",
                    element.EnumerateRunes().Select(r => r.Value.ToString("X"))
                );

                if (EmojiDictionary.Map.TryGetValue(emojiKey, out var emojiFilename))
                {
                    inlines.Add(new InlineUIContainer(MakeEmoji(emojiFilename))
                    {
                        BaselineAlignment = BaselineAlignment.TextBottom,
                    });
                }
                else
                {
                    inlines.Add(new Run(element) { FontFamily = EmojiFallbackFont });
                }
            }

            FlushText();
        }

        // Note from omega - can we get a unit test for this and the emoji code? I have the feeling that some of this stuff 
        // might be a real bottleneck for processing speed. Maybe rapid timed tests of all formatting paths?
        private static void ProcessLangNode(string rtext, InlineCollection inlines, object[] args, ref int argi)
        {
            var doc = XDocument.Parse("<root>" + rtext + "</root>");

            foreach (XNode node in doc.Root.Nodes())
            {
                switch (node)
                {
                    /*
                     * # how skaip works
                     * 1. simple formatting exists. %s, %d, %% (= literal %), %i (i is number?)
                     * * %s can appear multiple times (%s (%s: %s)) (Answer incoming call from %s and put %s on hold?)
                     * 2. html tags.
                     * * <b>, <center>shit</center>, <br />, <ks>C</ks>
                     * * <a href="skymu:?smth">, <a name="smth">, <a href="https?://smth">, <a href="%s">, <a href="{SHIT}">, <a href="#">
                     * * <font type="ShittyFont3000">, <font color="#fabfab">, <font size="11px" color="#6e6e73" name="Tahoma">
                     * * <img id="4146"/> (the id will be handled with a separate mapping. we do sane asset paths, not an id.)
                     * * <span class="RegularDisabled">%s</span>
                    */
                    case XText xtext:
                        var text = xtext.Value;
                        for (int i = 0; i < text.Length; i++)
                        {
                            if (text[i] != '%')
                                continue;

                            if (i + 1 >= text.Length)
                                break;

                            switch (text[i + 1])
                            {
                                case '%':
                                    break;
                                case 's':
                                case 'd':
                                    text = text.Remove(i, 2);
                                    string argValue = "null";
                                    if (args.Length >= argi + 1)
                                        argValue = args[argi]?.ToString() ?? "null";
                                    text = text.Insert(i, argValue);
                                    argi++;
                                    i += argValue.Length - 1;
                                    break;
                                default:
                                    if (int.TryParse(text[i + 1].ToString(), out int argIndex))
                                    {
                                        text = text.Remove(i, 2);
                                        string argV = "null";
                                        if (args.Length >= argi + 1)
                                            argV = args[argi]?.ToString() ?? "null";
                                        text = text.Insert(i, argV);
                                        i += argV.Length - 1;
                                    }
                                    continue;
                            }

                            i++;
                        }
                        inlines.Add(new Run(text));
                        break;
                    case XElement elem:
                        Span span;
                        switch (elem.Name.LocalName)
                        {
                            case "b":
                            case "center": // This is bad - but since a center is only used with `<center>text</center>`, nothing surrounding it, it works. Devs, please remember to center it.
                                span = new Span { FontWeight = FontWeight.Bold };
                                ProcessLangNode(elem.Value, span.Inlines, args, ref argi);
                                inlines.Add(span);
                                break;
                            case "br":
                                inlines.Add(new LineBreak());
                                break;
                            case "ks": // Is this even right? I have no idea what this tag is used for, but it appears in the langtexts, so here we are. It's barely used anyways.
                                span = new Span { FontFamily = new FontFamily("Segoe UI Symbol") };
                                ProcessLangNode(elem.Value, span.Inlines, args, ref argi);
                                inlines.Add(span);
                                break;
                            case "a":
                                string target = string.Empty;
                                bool internalLink = false;
                                var href = elem.Attribute("href")?.Value;
                                if (href != null)
                                {
                                    if (href.StartsWith("%"))
                                    {
                                        string argStr = href.Substring(1);
                                        if (int.TryParse(argStr, out int argIndex))
                                        {
                                            string argV = "null";
                                            if (args.Length >= argi + 1)
                                                argV = args[argi]?.ToString() ?? "null";
                                            href = argV;
                                        }
                                    }
                                    else if (href == "#")
                                    {
                                    }
                                    else if (href.StartsWith("{%") && href.EndsWith("%}"))
                                    {
                                        string key = href.Substring(2, href.Length - 4);
                                        if (args.Length >= 1 && args[0] is Dictionary<string, object> dic)
                                            href = dic[key]?.ToString() ?? "null";
                                    }
                                    if (href.StartsWith($"{Universal.NAME.ToLowerInvariant()}:"))
                                    {
                                        target = href;
                                        internalLink = true;
                                    }
                                    else if (Uri.TryCreate(href, UriKind.Absolute, out Uri uri))
                                        target = uri.AbsoluteUri;
                                }
                                else
                                {
                                    var name = elem.Attribute("name")?.Value;
                                    if (name != null)
                                    {
                                        target = $"{Universal.NAME.ToLowerInvariant()}:#{name}";
                                        internalLink = true;
                                    }
                                }
                                inlines.Add(new HyperlinkRun(elem.Value, target, true, internalLink));
                                break;
                            case "img":
                                var id = elem.Attribute("id")?.Value;
                                if (id != null)
                                {
                                    // handle image mapping here if needed
                                    // for now, we just add the id as text since the langtexts that use this tag seem to point to a bitmap, which sounds ancient
                                    inlines.Add(new Run("IMAGE: " + id));
                                }
                                break;
                            case "font":
                                span = new Span();
                                var color = elem.Attribute("color")?.Value;
                                if (color != null)
                                {
                                    try
                                    {
                                        span.Foreground = new SolidColorBrush(
                                            Color.Parse(color)
                                        );
                                    }
                                    catch { }
                                }
                                var size = elem.Attribute("size")?.Value;
                                if (size != null)
                                {
                                    if (size.EndsWith("px") && double.TryParse(size.Substring(0, size.Length - 2), out double px))
                                        span.FontSize = px;
                                    else if (double.TryParse(size, out double sz))
                                        span.FontSize = sz;
                                }
                                var fontName = elem.Attribute("name")?.Value;
                                if (fontName != null)
                                    span.FontFamily = new FontFamily(fontName);
                                ProcessLangNode(elem.Value, span.Inlines, args, ref argi);
                                inlines.Add(span);
                                break;
                        }
                        break;
                }
            }
        }

        public static TextBlock ProcessLangText(string langtext, object[] args, bool wrap = true)
        {
            var tb = new TextBlock { TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap };

            int argi = 0;
            ProcessLangNode(langtext, tb.Inlines, args, ref argi);
            AttachHyperlinkClickHandler(tb);

            return tb;
        }

    }
}
