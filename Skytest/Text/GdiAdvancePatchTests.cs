using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Skymu.Classes.Formatter;
using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Xunit;

namespace Skytest.Text
{
    public class GdiAdvancePatchTests
    {
        [Fact]
        public void ShapeText_UsesGdiAdvancesWithoutHarfBuzzKerning()
        {
            var typeface = new FakeGlyphTypeface();
            var buffer = new ShapedBuffer("AB\t".AsMemory(), 3, typeface, 12.5, 0);
            buffer[0] = new GlyphInfo(1, 0, 5.8, new Vector(0.2, 0.3));
            buffer[1] = new GlyphInfo(2, 1, 8.4, new Vector(-0.4, 0.6));
            buffer[2] = new GlyphInfo(3, 2, 12.5, default);

            var options = new TextShaperOptions(
                typeface,
                fontRenderingEmSize: 12.5,
                culture: CultureInfo.InvariantCulture,
                letterSpacing: 0.5
            );

            ShapedBuffer result = Shape(buffer, options);

            Assert.Equal(7.5, result[0].GlyphAdvance);
            Assert.Equal(9.5, result[1].GlyphAdvance);
            Assert.Equal(13, result[2].GlyphAdvance);
            Assert.Equal(default, result[0].GlyphOffset);
            Assert.Equal(new Vector(0, 1), result[1].GlyphOffset);
        }

        static ShapedBuffer Shape(ShapedBuffer buffer, TextShaperOptions options)
        {
            FieldInfo implField = typeof(TextShaper).GetField(
                "_platformImpl",
                BindingFlags.Instance | BindingFlags.NonPublic
            )!;
            Type implType = implField.FieldType;
            ConstructorInfo constructor = typeof(TextShaper).GetConstructor(
                BindingFlags.Instance | BindingFlags.Public,
                null,
                new[] { implType },
                null
            )!;
            Type patchType = typeof(InlineGifUrlResolver).Assembly.GetType(
                "Skymu.AvaloniaTools.GdiAdvancePatch",
                true
            )!;
            Type proxyType = patchType.GetNestedType(
                "GdiTextShaperProxy",
                BindingFlags.Public | BindingFlags.NonPublic
            )!;
            FieldInfo innerField = proxyType.GetField(
                "Inner",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
            )!;

            var inner = (StubShaperProxy)CreateProxy(implType, typeof(StubShaperProxy));
            inner.Result = buffer;
            object wrapper = CreateProxy(implType, proxyType);
            innerField.SetValue(wrapper, inner);

            var shaper = (TextShaper)constructor.Invoke(new[] { wrapper });
            return shaper.ShapeText("AB\t".AsMemory(), options);
        }

        public class StubShaperProxy : DispatchProxy
        {
            public ShapedBuffer Result { get; set; } = null!;

            protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Result;
        }

        static object CreateProxy(Type interfaceType, Type proxyType)
        {
            MethodInfo create = typeof(DispatchProxy)
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .First(m => m.Name == nameof(DispatchProxy.Create)
                         && m.IsGenericMethodDefinition
                         && m.GetGenericArguments().Length == 2)
                .MakeGenericMethod(interfaceType, proxyType);

            return create.Invoke(null, null)!;
        }

        sealed class FakeGlyphTypeface : IGlyphTypeface
        {
            public string FamilyName => "Fake";
            public FontWeight Weight => FontWeight.Normal;
            public FontStyle Style => FontStyle.Normal;
            public FontStretch Stretch => FontStretch.Normal;
            public int GlyphCount => 4;
            public FontMetrics Metrics => new() { DesignEmHeight = 1000 };
            public FontSimulations FontSimulations => FontSimulations.None;

            public void Dispose()
            {
            }

            public bool TryGetGlyphMetrics(ushort glyph, out GlyphMetrics metrics)
            {
                metrics = default;
                return false;
            }

            public ushort GetGlyph(uint codepoint) => codepoint switch
            {
                (uint)' ' => 3,
                (uint)'A' => 1,
                (uint)'B' => 2,
                _ => 0
            };

            public bool TryGetGlyph(uint codepoint, out ushort glyph)
            {
                glyph = GetGlyph(codepoint);
                return glyph != 0;
            }

            public ushort[] GetGlyphs(ReadOnlySpan<uint> codepoints)
            {
                var result = new ushort[codepoints.Length];
                for (int i = 0; i < codepoints.Length; i++)
                    result[i] = GetGlyph(codepoints[i]);
                return result;
            }

            public int GetGlyphAdvance(ushort glyph) => glyph switch
            {
                1 => 500,
                2 => 700,
                3 => 250,
                _ => 0
            };

            public int[] GetGlyphAdvances(ReadOnlySpan<ushort> glyphs)
            {
                var result = new int[glyphs.Length];
                for (int i = 0; i < glyphs.Length; i++)
                    result[i] = GetGlyphAdvance(glyphs[i]);
                return result;
            }

            public bool TryGetTable(uint tag, out byte[] table)
            {
                table = Array.Empty<byte>();
                return false;
            }
        }
    }
}
