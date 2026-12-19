/*==========================================================*/
// Copyright © The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
/*==========================================================*/
// Modification or redistribution of this code is governed
// by the terms set out in the GNU GPL 2.0 or later.
/*==========================================================*/
// License: https://www.skymu.app/licenses/gpl-2.0
// SPDX-License-Identifier: GPL-2.0-or-later
/*==========================================================*/

using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace Skymu.AvaloniaTools
{
    public static class DWriteGdiClassicHook // Hook into Direct Write la, tell it to render using GDI metrics la, and also adjust the kerning .
    {
        const int RM_GDI_CLASSIC = 2, RM_NATURAL = 4, RM_NATURAL_SYMMETRIC = 5;
        const int MM_NATURAL = 0, MM_GDI_CLASSIC = 1;
        const int GRID_FIT_ENABLED = 2; // DWRITE_GRID_FIT_MODE_ENABLED, basically hinting on .

        // vtable slots, basically the position of the function in the COM object's function table, so IDWriteFactory::CreateGlyphRunAnalysis = 23,
        // IDWriteFactory2::CreateGlyphRunAnalysis = 30 and IDWriteGlyphRunAnalysis::CreateAlphaTexture = 4 .
        // If microsoft ever reorder those everything explode but they won't so it's fine .
        const int SLOT_F1 = 23, SLOT_F2 = 30, SLOT_CAT = 4;

        // Stroke weight / crispness . Alpha goes through x^gamma, then a contrast S-curve around 0.5 .
        //  - WEIGHT_GAMMA: lower mean heavier text, 1.0 mean untouched .
        //  - EDGE_CONTRAST: higher mean crisper, so the faint edge pixels fade out and the stem cores saturate .
        // Pure gamma 0.55 was too bold and blurry because it lifted the soft edge pixels as much as the stems, not great .
        // Tuned against real GDI side by side, a lot of squinting at the screen later :
        //   0.55 / none = too bold+blurry, 0.75 / 1.35 = too black, 0.92 / 1.08 = too light on black menu text .
        //
        // For quick tuning without rebuilding, set env vars before launching the app, like .
        //   set SKYMU_TEXT_GAMMA=0.70
        //   set SKYMU_TEXT_CONTRAST=1.25
        // The defaults were FITTED from pixel measurements, basically i took the alpha distribution of the same text lines in real GDI and in this hook
        // and histogram-matched them (two passes), which gave gamma ~0.75 / contrast ~1.12, so no it's not random numbers .
        static readonly double WEIGHT_GAMMA = EnvDouble("SKYMU_TEXT_GAMMA", 0.75);
        static readonly double EDGE_CONTRAST = EnvDouble("SKYMU_TEXT_CONTRAST", 1.12);

        static double EnvDouble(string name, double fallback)
        {
            var s = Environment.GetEnvironmentVariable(name);
            return double.TryParse(s, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : fallback;
        }

        [DllImport("dwrite.dll")]
        static extern int DWriteCreateFactory(int type, ref Guid iid, out IntPtr factory);
        [DllImport("kernel32.dll")]
        static extern bool VirtualProtect(IntPtr addr, UIntPtr size, uint prot, out uint old);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int CreateGRA1(IntPtr self, IntPtr run, float ppd, IntPtr xform,
                                int rm, int mm, float bx, float by, IntPtr outp);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int CreateGRA2(IntPtr self, IntPtr run, IntPtr xform,
                                int rm, int mm, int gridFit, int aa,
                                float bx, float by, IntPtr outp);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int CreateAlphaTex(IntPtr self, int type, IntPtr rect, IntPtr buf, uint size);

        static CreateGRA1? _orig1, _hook1;
        static CreateGRA2? _orig2, _hook2;
        static CreateAlphaTex? _origCat, _hookCat;
        static bool _installed, _catPatched;
        static readonly object _catLock = new();
        static readonly byte[] _lut = BuildLut(WEIGHT_GAMMA, EDGE_CONTRAST);

        public static void Install()
        {
            if (_installed || !OperatingSystem.IsWindows()) return;
            _installed = true;

            var iidF1 = new Guid("b859ee5a-d838-4b5b-a2e8-1adc7d93db48");
            var iidF2 = new Guid("0439fc60-ca44-4994-8dee-3a9af7b732ec");

            if (DWriteCreateFactory(0 /*SHARED*/, ref iidF1, out var f1) != 0) return;

            _hook1 = (self, run, ppd, xform, rm, mm, bx, by, outp) =>
            {
                Fix(run, ref rm, ref mm);
                ZeroSubpixel(xform);
                bx = MathF.Round(bx); by = MathF.Round(by); // GDI only place glyphs on whole pixels, no subpixel stuff, so we round it too .
                int hr = _orig1!(self, run, ppd, xform, rm, mm, bx, by, outp);
                if (hr == 0) PatchAlphaTexture(Marshal.ReadIntPtr(outp));
                return hr;
            };
            _orig1 = Patch<CreateGRA1>(f1, SLOT_F1, _hook1);

            if (Marshal.QueryInterface(f1, ref iidF2, out var f2) == 0)
            {
                _hook2 = (self, run, xform, rm, mm, gf, aa, bx, by, outp) =>
                {
                    gf = GRID_FIT_ENABLED; // Force strong hinting even if Skia asked for none, skia is a bit too nice for what we want here .
                    Fix(run, ref rm, ref mm);
                    ZeroSubpixel(xform);
                    bx = MathF.Round(bx); by = MathF.Round(by);
                    int hr = _orig2!(self, run, xform, rm, mm, gf, aa, bx, by, outp);
                    if (hr == 0) PatchAlphaTexture(Marshal.ReadIntPtr(outp));
                    return hr;
                };
                _orig2 = Patch<CreateGRA2>(f2, SLOT_F2, _hook2);
            }
        }

        static void Fix(IntPtr run, ref int rm, ref int mm)
        {
            if (rm != RM_NATURAL && rm != RM_NATURAL_SYMMETRIC) return; // Leave ALIASED and the others alone, don't touch them !!!
            rm = RM_GDI_CLASSIC;
            if (mm == MM_NATURAL) mm = MM_GDI_CLASSIC;

            int off = IntPtr.Size;
            float size = BitConverter.Int32BitsToSingle(Marshal.ReadInt32(run, off));
            Marshal.WriteInt32(run, off, BitConverter.SingleToInt32Bits((float)GdiAdvancePatch.GdiEm(size)));
        }

        static void ZeroSubpixel(IntPtr xform)
        {
            if (xform == IntPtr.Zero) return;
            Marshal.WriteInt32(xform, 16, 0); // DWRITE_MATRIX.dx, just zero it .
            Marshal.WriteInt32(xform, 20, 0); // DWRITE_MATRIX.dy, same thing .
        }

        static byte[] BuildLut(double g, double contrast)
        {
            var t = new byte[256];
            for (int i = 0; i < 256; i++)
            {
                double a = Math.Pow(i / 255.0, g);
                a = (a - 0.5) * contrast + 0.5;
                t[i] = (byte)Math.Round(255 * Math.Clamp(a, 0.0, 1.0));
            }
            return t;
        }
        static void PatchAlphaTexture(IntPtr analysisPtr)
        {
            if (_catPatched || analysisPtr == IntPtr.Zero) return;
            lock (_catLock)
            {
                if (_catPatched) return;
                _hookCat = (self, type, rect, buf, size) =>
                {
                    int hr = _origCat!(self, type, rect, buf, size);
                    if (hr == 0 && buf != IntPtr.Zero && size > 0)
                    {
                        var tmp = new byte[size];
                        Marshal.Copy(buf, tmp, 0, (int)size);
                        for (int i = 0; i < tmp.Length; i++) tmp[i] = _lut[tmp[i]];
                        Marshal.Copy(tmp, 0, buf, (int)size);
                    }
                    return hr;
                };
                _origCat = Patch<CreateAlphaTex>(analysisPtr, SLOT_CAT, _hookCat);
                _catPatched = true;
            }
        }

        static T Patch<T>(IntPtr comObj, int slot, T hook) where T : Delegate
        {
            IntPtr vtbl = Marshal.ReadIntPtr(comObj);
            IntPtr slotAddr = vtbl + slot * IntPtr.Size;
            IntPtr origPtr = Marshal.ReadIntPtr(slotAddr);
            var orig = Marshal.GetDelegateForFunctionPointer<T>(origPtr);

            VirtualProtect(slotAddr, (UIntPtr)IntPtr.Size, 0x04 /*RW*/, out uint old);
            Marshal.WriteIntPtr(slotAddr, Marshal.GetFunctionPointerForDelegate(hook));
            VirtualProtect(slotAddr, (UIntPtr)IntPtr.Size, old, out _);
            return orig;
        }
    }

    /// <summary>
    /// Asks real GDI for the hinted per-glyph advance widths .<br/>GDI does NOT use round(designAdvance * size / upem), it use the font's hinted widths (hdmx / TrueType instructions),
    /// which are different by a pixel for a bunch of glyphs (x, i, m, y, v, e ...) .
    /// <br/>That mismatch against the hinted glyph bitmaps is what made pairs like "xi", "my", "ve" look badly spaced, so yeah, we just ask GDI directly instead of guessing .
    /// </summary>
    internal static class GdiMetrics
    {
        const uint DEFAULT_CHARSET = 1, CLEARTYPE_QUALITY = 5;

        [DllImport("gdi32.dll")]
        static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr CreateFontW(int h, int w, int esc, int orient, int weight,
            uint italic, uint underline, uint strikeOut, uint charSet, uint outPrec,
            uint clipPrec, uint quality, uint pitchFamily, string face);
        [DllImport("gdi32.dll")]
        static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
        [DllImport("gdi32.dll")]
        static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        static extern int GetTextFaceW(IntPtr hdc, int count, StringBuilder name);
        [DllImport("gdi32.dll")]
        static extern bool GetCharWidthI(IntPtr hdc, uint first, uint count, ushort[] glyphs, int[] widths);

        sealed class Face
        {
            public IntPtr HFont;
            public bool Valid;
            public readonly Dictionary<ushort, int> Widths = new();
        }

        static readonly object _lock = new();
        static readonly Dictionary<(string, int, bool, int), Face> _faces = new();
        static IntPtr _dc;

        /// <returns>The GDI advance in whole pixels, or -1 if GDI can't give us a trustworthy answer, in that case you basically do your own thing .</returns>
        public static int GetAdvance(string? family, int weight, bool italic, int px, ushort glyph)
        {
            if (!OperatingSystem.IsWindows() || string.IsNullOrEmpty(family) || px <= 0)
                return -1;

            try
            {
                lock (_lock)
                {
                    if (_dc == IntPtr.Zero)
                    {
                        _dc = CreateCompatibleDC(IntPtr.Zero);
                        if (_dc == IntPtr.Zero) return -1;
                    }

                    var key = (family, weight, italic, px);
                    if (!_faces.TryGetValue(key, out var face))
                    {
                        face = CreateFace(family, weight, italic, px);
                        _faces[key] = face;
                    }
                    if (!face.Valid) return -1;

                    if (face.Widths.TryGetValue(glyph, out int cached)) return cached;

                    int w = -1;
                    IntPtr old = SelectObject(_dc, face.HFont);
                    try
                    {
                        var gi = new[] { glyph };
                        var widths = new int[1];
                        if (GetCharWidthI(_dc, 0, 1, gi, widths) && widths[0] >= 0)
                            w = widths[0];
                    }
                    finally { SelectObject(_dc, old); }

                    face.Widths[glyph] = w;
                    return w;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("GdiMetrics.GetAdvance failed: " + ex.Message);
                return -1;
            }
        }

        static Face CreateFace(string family, int weight, bool italic, int px)
        {
            var face = new Face();
            IntPtr hfont = CreateFontW(-px, 0, 0, 0, weight, italic ? 1u : 0u, 0, 0,
                DEFAULT_CHARSET, 0, 0, CLEARTYPE_QUALITY, 0, family);
            if (hfont == IntPtr.Zero) return face;

            // Make sure GDI really picked this family and didn't silently fallback to some other font, because that happen a lot
            // for fonts that are embedded in the app and not installed in Windows, right ?
            IntPtr old = SelectObject(_dc, hfont);
            var sb = new StringBuilder(64);
            GetTextFaceW(_dc, sb.Capacity, sb);
            SelectObject(_dc, old);

            if (string.Equals(sb.ToString(), family, StringComparison.OrdinalIgnoreCase))
            {
                face.HFont = hfont;
                face.Valid = true;
            }
            else
            {
                DeleteObject(hfont);
            }
            return face;
        }
    }

    public static class GdiAdvancePatch
    {
        static bool _installed;

        public static void Install()
        {
            if (_installed || !OperatingSystem.IsWindows())
                return;

            FieldInfo? field = typeof(TextShaper).GetField("_platformImpl", BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null)
                return;

            var shaper = TextShaper.Current;
            object? inner = field.GetValue(shaper);
            if (inner == null)
                return;

            var createMethod = typeof(DispatchProxy)
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .First(m => m.Name == nameof(DispatchProxy.Create)
                         && m.IsGenericMethodDefinition
                         && m.GetGenericArguments().Length == 2)
                .MakeGenericMethod(field.FieldType, typeof(GdiTextShaperProxy));

            var proxy = (GdiTextShaperProxy)createMethod.Invoke(null, null)!;
            proxy.Inner = inner;
            field.SetValue(shaper, proxy);
            _installed = true;
        }

        public class GdiTextShaperProxy : DispatchProxy
        {
            internal object Inner = null!;

            protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            {
                object? result = targetMethod?.Invoke(Inner, args);
                if (result is ShapedBuffer buffer
                    && args != null
                    && args.Length > 1
                    && args[1] is TextShaperOptions options)
                {
                    Apply(buffer, options);
                }
                return result;
            }
        }

        internal static double GdiEm(double em) => Math.Max(1, Math.Round(em, MidpointRounding.AwayFromZero));

        static double R(double value)
        {
            double rounded = Math.Round(value, MidpointRounding.AwayFromZero);
            return rounded == 0 ? 0 : rounded;
        }

        static void Apply(ShapedBuffer result, TextShaperOptions options)
        {
            try
            {
                var typeface = result.GlyphTypeface;
                int upem = typeface.Metrics.DesignEmHeight;
                double em = result.FontRenderingEmSize;
                double letterSpacing = options.LetterSpacing;
                double gdiScale = upem > 0 && em > 0 ? GdiEm(em) / upem : 0;
                double naturalScale = upem > 0 && em > 0 ? em / upem : 0;
                typeface.TryGetGlyph((uint)' ', out ushort space);

                int px = (int)GdiEm(em);
                string? family = typeface.FamilyName;
                int weight = (int)typeface.Weight;
                bool italic = typeface.Style != FontStyle.Normal;

                var replacements = new GlyphInfo[result.Length];
                for (int i = 0; i < result.Length; i++)
                {
                    var glyph = result[i];
                    int design = typeface.GetGlyphAdvance(glyph.GlyphIndex);
                    double shaped = glyph.GlyphAdvance - letterSpacing;
                    bool isTab = gdiScale > 0
                        && glyph.GlyphIndex == space
                        && Math.Abs(shaped - design * naturalScale) > em * 0.5;

                    double advance;
                    if (isTab)
                        advance = R(glyph.GlyphAdvance);
                    else if (gdiScale > 0 && Math.Abs(shaped) > 1e-6)
                    {
                        // Real GDI hinted advance first, plain linear rounding only as a fallback if GDI don't answer .
                        // Kerning (GPOS) is dropped on purpose, GDI TextOut doesn't kern so why would we, right ?
                        int gdi = GdiMetrics.GetAdvance(family, weight, italic, px, glyph.GlyphIndex);
                        advance = (gdi >= 0 ? gdi : R(design * gdiScale)) + letterSpacing;
                    }
                    else if (gdiScale > 0)
                        advance = letterSpacing;
                    else
                        advance = R(glyph.GlyphAdvance);

                    var offset = new Vector(R(glyph.GlyphOffset.X), R(glyph.GlyphOffset.Y));
                    replacements[i] = new GlyphInfo(glyph.GlyphIndex, glyph.GlyphCluster, advance, offset);
                }

                for (int i = 0; i < replacements.Length; i++)
                    result[i] = replacements[i];
            }
            catch (Exception ex)
            {
                Debug.WriteLine("GdiAdvancePatch.Apply failed: " + ex.Message);
            }
        }
    }
}