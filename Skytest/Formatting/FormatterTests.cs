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

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Skymu.Controls;
using Skymu.Formatting;
using Xunit;

namespace Skytest
{
    public class FormatterTests
    {

        private static IEnumerable<Span> AllSpans(InlineCollection inlines)
        {
            foreach (var inline in inlines)
            {
                if (inline is Span span)
                {
                    yield return span;
                    foreach (var nested in AllSpans(span.Inlines))
                        yield return nested;
                }
            }
        }

        private static string FlattenInlines(InlineCollection inlines)
            => string.Concat(inlines.OfType<Run>().Select(r => r.Text));

        private static bool HasHyperlinkRun(InlineCollection inlines)
        {
            foreach (var inline in inlines)
            {
                if (inline is HyperlinkRun) return true;
                if (inline is Span span && HasHyperlinkRun(span.Inlines)) return true;
            }
            return false;
        }

        private static IEnumerable<HyperlinkRun> GetHyperlinkRuns(InlineCollection inlines)
        {
            foreach (var inline in inlines)
            {
                if (inline is HyperlinkRun run)
                    yield return run;
                if (inline is Span span)
                {
                    foreach (var child in GetHyperlinkRuns(span.Inlines))
                        yield return child;
                }
            }
        }

        private static bool HasInlineGifControl(InlineCollection inlines)
        {
            foreach (var inline in inlines)
            {
                if (inline is InlineUIContainer container && container.Child is InlineGifControl)
                    return true;
                if (inline is Span span && HasInlineGifControl(span.Inlines))
                    return true;
            }
            return false;
        }


        [Fact]
        public void Parse_NullOrEmpty_DoesNotThrow()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.Parse("");
                Assert.NotNull(tb);
            });
        }

        [Fact]
        public void Parse_ReturnsTextBlock()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.Parse("test");
                Assert.IsType<TextBlock>(tb);
            });
        }

        [Fact]
        public void Parse_DoNotFormat_SetsTextDirectly()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.Parse("hello world", doNotFormat: true);
                Assert.Equal("hello world", tb.Text);
            });
        }

        [Fact]
        public void Parse_DoNotFormat_HasNoInlines()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.Parse("**bold**", doNotFormat: true);
                Assert.Empty(tb.Inlines);
            });
        }

        [Fact]
        public void Parse_PlainText_ProducesRun()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.Parse("hello world");
                Assert.NotNull(tb);
                Assert.IsType<TextBlock>(tb);
            });
        }


        [Fact]
        public void Parse_Bold_ProducesBoldSpan()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.Parse("**bold text**");
                var spans = tb.Inlines.OfType<Span>();
                Assert.True(spans.Any(s => s.FontWeight == FontWeight.Bold),
                    "Expected at least one bold Span.");
            });
        }

        [Fact]
        public void Parse_Italic_ProducesItalicSpan()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.Parse("*italic text*");
                var spans = tb.Inlines.OfType<Span>();
                Assert.True(spans.Any(s => s.FontStyle == FontStyle.Italic),
                    "Expected at least one italic Span.");
            });
        }

        [Fact]
        public void Parse_Strikethrough_ProducesStrikethroughSpan()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.Parse("~~strikethrough~~");
                var spans = tb.Inlines.OfType<Span>();
                Assert.True(spans.Any(s => s.TextDecorations == TextDecorations.Strikethrough),
                    "Expected at least one strikethrough Span.");
            });
        }

        [Fact]
        public void Parse_Underline_ProducesUnderlineSpan()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.Parse("++underline++");
                var spans = tb.Inlines.OfType<Span>();
                Assert.True(spans.Any(s => s.TextDecorations == TextDecorations.Underline),
                    "Expected at least one underline Span.");
            });
        }

        [Fact]
        public void Parse_Highlight_ProducesYellowBackground()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.Parse("==highlight==");
                var spans = tb.Inlines.OfType<Span>();
                Assert.True(spans.Any(s => s.Background == Brushes.Yellow),
                    "Expected at least one yellow-background Span.");
            });
        }

        [Fact]
        public void Parse_BoldItalic_ProducesBothStyles()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.Parse("***bolditalic***");
                var spans = AllSpans(tb.Inlines).ToList();
                Assert.NotEmpty(spans);
                Assert.Contains(spans, s => s.FontWeight == FontWeight.Bold);
                Assert.Contains(spans, s => s.FontStyle == FontStyle.Italic);
            });
        }


        [Fact]
        public void Parse_H1_ProducesLargeSpan()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.Parse("# Heading 1");
                var spans = tb.Inlines.OfType<Span>();
                Assert.True(spans.Any(s => s.FontSize == 24),
                    "Expected H1 Span with FontSize 24.");
            });
        }

        [Fact]
        public void Parse_H2_ProducesMediumSpan()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.Parse("## Heading 2");
                var spans = tb.Inlines.OfType<Span>();
                Assert.True(spans.Any(s => s.FontSize == 20),
                    "Expected H2 Span with FontSize 20.");
            });
        }

        [Fact]
        public void Parse_H3_ProducesSmallerSpan()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.Parse("### Heading 3");
                var spans = tb.Inlines.OfType<Span>();
                Assert.True(spans.Any(s => s.FontSize == 16),
                    "Expected H3 Span with FontSize 16.");
            });
        }


        [Fact]
        public void Parse_Url_ProducesHyperlink()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.Parse("https://skymu.app");
                Assert.True(
                    HasHyperlinkRun(tb.Inlines),
                    "Expected at least one hyperlink Run for a bare URL.");
                Assert.DoesNotContain(
                    tb.Inlines.OfType<InlineUIContainer>(),
                    ui => ui.Child is HyperlinkButton);
            });
        }

        [Fact]
        public void Parse_MarkdownLink_ProducesHyperlinkWithCorrectUri()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.Parse("[Skymu](https://skymu.app)");
                var links = GetHyperlinkRuns(tb.Inlines).ToList();
                Assert.True(
                    links.Any(h => h.Target.Contains("skymu.app", StringComparison.OrdinalIgnoreCase)),
                    "Expected a hyperlink Run referencing skymu.app.");
                Assert.Contains(links, h => h.Text == "Skymu");
                Assert.DoesNotContain(
                    tb.Inlines.OfType<InlineUIContainer>(),
                    ui => ui.Child is HyperlinkButton);
            });
        }

        [Fact]
        public void Parse_MismatchedDisplayUrl_ShowsWarning()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.Parse("[https://evil.com](https://skymu.app)");
                string flat = FlattenInlines(tb.Inlines);
                Assert.True(flat.Contains("skymu.app"),
                    "Expected warning Run to contain the real destination host.");
            });
        }

        [Theory]
        [InlineData("https://media.tenor.com/abc123/cat.gif")]
        [InlineData("https://media.giphy.com/media/abc123/giphy.gif")]
        [InlineData("https://static2.klipy.com/ii/c3a19a0b747a76e98651f2b9a3cca5ff/ae/91/gsxOAoVI.gif")]
        public void Parse_DirectGifUrl_ProducesInlineGifControl(string url)
        {
            Sta.Run(() =>
            {
                var tb = Formatter.Parse(url);
                Assert.True(HasInlineGifControl(tb.Inlines), "Expected an inline GIF control.");
                Assert.False(HasHyperlinkRun(tb.Inlines), "Expected the URL not to remain a plain hyperlink.");
            });
        }

        [Fact]
        public void Parse_MarkdownDirectGifUrl_ProducesInlineGifControl()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.Parse("[cat](https://static2.klipy.com/ii/c3a19a0b747a76e98651f2b9a3cca5ff/ae/91/gsxOAoVI.gif)");
                Assert.True(HasInlineGifControl(tb.Inlines), "Expected an inline GIF control.");
            });
        }

        [Theory]
        [InlineData("https://klipy.com/gifs/rules-cat")]
        [InlineData("https://tenor.com/view/cat-gif-123")]
        [InlineData("https://giphy.com/gifs/cat-abc123")]
        [InlineData("https://example.com/cat.gif")]
        public void Parse_UnsupportedGifUrl_ProducesHyperlink(string url)
        {
            Sta.Run(() =>
            {
                var tb = Formatter.Parse(url);
                Assert.True(HasHyperlinkRun(tb.Inlines), "Expected the URL to remain a hyperlink.");
                Assert.False(HasInlineGifControl(tb.Inlines), "Expected no inline GIF control.");
            });
        }

        [Theory]
        [InlineData("https://media1.tenor.com/abc123/cat.gif", "media1.tenor.com")]
        [InlineData("https://media.giphy.com/media/abc123/giphy.gif", "media.giphy.com")]
        [InlineData("https://static2.klipy.com/ii/c3a19a0b747a76e98651f2b9a3cca5ff/ae/91/gsxOAoVI.gif", "static2.klipy.com")]
        public void InlineGifUrlResolver_ResolvesDirectMedia(string url, string host)
        {
            Assert.True(InlineGifUrlResolver.TryResolve(url, out var mediaUrl));
            Assert.Equal(host, mediaUrl.Host);
        }

        [Theory]
        [InlineData("http://media.tenor.com/abc123/cat.gif")]
        [InlineData("https://media.tenor.com/abc123/cat.mp4")]
        [InlineData("https://klipy.com/gifs/rules-cat")]
        public void InlineGifUrlResolver_RejectsUnsupportedUrls(string url)
        {
            Assert.False(InlineGifUrlResolver.TryResolve(url, out _));
        }


        [Fact]
        public void Parse_InlineCode_ProducesInlineUIContainer()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.Parse("`code`");
                Assert.True(
                    tb.Inlines.OfType<InlineUIContainer>().Any(),
                    "Expected an InlineUIContainer for inline code.");
            });
        }

        [Fact]
        public void Parse_FencedCodeBlock_ProducesInlineUIContainer()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.Parse("```\ncode block\n```");
                Assert.True(
                    tb.Inlines.OfType<InlineUIContainer>().Any(),
                    "Expected an InlineUIContainer for a fenced code block.");
            });
        }


        [Fact]
        public void ProcessLangText_SubstitutesStringArg()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.ProcessLangText("Hello %s", new object[] { "World" });
                string text = FlattenInlines(tb.Inlines);
                Assert.Contains("World", text);
            });
        }

        [Fact]
        public void ProcessLangText_SubstitutesIntArg()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.ProcessLangText("You have %d messages", new object[] { 42 });
                string text = FlattenInlines(tb.Inlines);
                Assert.Contains("42", text);
            });
        }

        [Fact]
        public void ProcessLangText_MultipleArgs()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.ProcessLangText("%s has %d items", new object[] { "Bag", 5 });
                string text = FlattenInlines(tb.Inlines);
                Assert.Contains("Bag", text);
                Assert.Contains("5", text);
            });
        }


        [Fact]
        public void ProcessLangText_BoldTag_ProducesBoldSpan()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.ProcessLangText("<b>bold</b>", Array.Empty<object>());
                var spans = tb.Inlines.OfType<Span>();
                Assert.True(spans.Any(s => s.FontWeight == FontWeight.Bold),
                    "Expected a bold Span from <b> tag.");
            });
        }

        [Fact]
        public void ProcessLangText_AnchorTag_ProducesHyperlink()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.ProcessLangText(
                    "<a href=\"https://skymu.app\">click</a>", Array.Empty<object>());
                Assert.True(HasHyperlinkRun(tb.Inlines),
                    "Expected a hyperlink Run from <a> tag.");
            });
        }

        [Fact]
        public void ProcessLangText_BrTag_ProducesLineBreak()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.ProcessLangText("line1<br/>line2", Array.Empty<object>());
                Assert.True(tb.Inlines.OfType<LineBreak>().Any(),
                    "Expected a LineBreak from <br/> tag.");
            });
        }

        [Fact]
        public void ProcessLangText_FontColorTag_AppliesForeground()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.ProcessLangText(
                    "<font color=\"#FF0000\">red</font>", Array.Empty<object>());
                var spans = tb.Inlines.OfType<Span>();
                Assert.True(spans.Any(s => s.Foreground != null),
                    "Expected a Span with a non-null Foreground from <font color>.");
            });
        }

        [Fact]
        public void ProcessLangText_NoArgs_DoesNotThrow()
        {
            Sta.Run(() =>
            {
                var tb = Formatter.ProcessLangText("plain text no args", Array.Empty<object>());
                Assert.NotNull(tb);
            });
        }

        [Fact]
        public void ProcessLangText_LiteralPercent_IsPreserved()
        {
            Sta.Run(() =>
            {
                TextBlock tb = Formatter.ProcessLangText("100%%", Array.Empty<object>());
                string text = FlattenInlines(tb.Inlines);
                Assert.True(text.Contains("%"),
                    "'%%' should produce a literal '%' character.");
            });
        }
    }
}