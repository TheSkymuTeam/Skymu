/*==========================================================*/
// NativeTheme.Avalonia copyright (C) OmegaAOL, 2026.
/*==========================================================*/
// License: https://opensource.org/license/mit
// SPDX-License-Identifier: MIT
/*==========================================================*/

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace NativeTheme.Avalonia
{
    internal sealed class MacOSThemeBackend : INativeThemeBackend
    {
        const int SDis = 1, SPressed = 2, SHot = 4, SFocus = 8, SChecked = 16, SMixed = 32, SSelected = 64;

        bool? _supported;

        public bool IsSupported => _supported ??= Probe();

        static bool Probe()
        {
            if (!OperatingSystem.IsMacOS()) return false;
            try
            {
                NativeLibrary.TryLoad("/System/Library/Frameworks/AppKit.framework/AppKit", out _);
                return MacObjC.Cls("NSButtonCell") != IntPtr.Zero && MacObjC.Cls("NSColor") != IntPtr.Zero;
            }
            catch (DllNotFoundException) { return false; }
            catch (EntryPointNotFoundException) { return false; }
        }

        static bool HasPart(NativePartKind kind) => kind switch
        {
            NativePartKind.ScrollArrowUp or NativePartKind.ScrollArrowDown or
            NativePartKind.ScrollArrowLeft or NativePartKind.ScrollArrowRight or
            NativePartKind.ComboBorder or NativePartKind.ComboDropButton or
            NativePartKind.MenuBarBackground or NativePartKind.MenuPopupGutter => false,
            _ => true,
        };

        static IntPtr NSStr(string s)
        {
            IntPtr p = Marshal.StringToCoTaskMemUTF8(s);
            try { return MacObjC.SendP(MacObjC.Cls("NSString"), "stringWithUTF8String:", p); }
            finally { Marshal.FreeCoTaskMem(p); }
        }

        static IntPtr Color(string selector) => MacObjC.Send(MacObjC.Cls("NSColor"), selector);

        static IntPtr WithAlpha(IntPtr nsColor, double alpha) => MacObjC.SendD(nsColor, "colorWithAlphaComponent:", alpha);

        static string B(double v) =>
            ((int)Math.Round(Math.Clamp(v, 0, 1) * 255)).ToString("X2", CultureInfo.InvariantCulture);

        static string HexOf(IntPtr nsColor)
        {
            if (nsColor == IntPtr.Zero) return "#FF000000";
            IntPtr space = MacObjC.Send(MacObjC.Cls("NSColorSpace"), "sRGBColorSpace");
            IntPtr c = MacObjC.SendP(nsColor, "colorUsingColorSpace:", space);
            if (c == IntPtr.Zero) return "#FF000000";

            IntPtr buf = Marshal.AllocHGlobal(32);
            try
            {
                MacObjC.SendPPPP(c, "getRed:green:blue:alpha:", buf, buf + 8, buf + 16, buf + 24);
                double r = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(buf, 0));
                double g = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(buf, 8));
                double b = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(buf, 16));
                double a = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(buf, 24));
                return "#" + B(a) + B(r) + B(g) + B(b);
            }
            finally { Marshal.FreeHGlobal(buf); }
        }

        static void ApplyAppearance()
        {
            IntPtr app = MacObjC.Send(MacObjC.Cls("NSApplication"), "sharedApplication");
            if (app == IntPtr.Zero) return;
            IntPtr appearance = MacObjC.Send(app, "effectiveAppearance");
            if (appearance != IntPtr.Zero)
                MacObjC.SendP(MacObjC.Cls("NSAppearance"), "setCurrentAppearance:", appearance);
        }

        public NativeThemeMetrics GetMetrics()
        {
            var m = new NativeThemeMetrics();
            IntPtr pool = MacObjC.PoolPush();
            try
            {
                ApplyAppearance();

                m.ButtonText = HexOf(Color("controlTextColor"));
                m.WindowText = HexOf(Color("textColor"));
                m.Window = HexOf(Color("textBackgroundColor"));
                m.GrayText = HexOf(Color("disabledControlTextColor"));
                m.Highlight = HexOf(Color("selectedContentBackgroundColor"));
                m.HighlightText = HexOf(Color("selectedMenuItemTextColor"));
                m.Frame = HexOf(Color("separatorColor"));
                m.Highlight3D = "#00000000";
                m.MenuText = HexOf(Color("controlTextColor"));

                double sw = MacObjC.DoubleNN(MacObjC.Cls("NSScroller"), "scrollerWidthForControlSize:scrollerStyle:", 0, 0);
                if (sw <= 0) sw = 15;
                m.VScrollWidth = (int)Math.Ceiling(sw);
                m.HScrollHeight = (int)Math.Ceiling(sw);
                m.VScrollArrowHeight = 0;
                m.HScrollArrowWidth = 0;
                m.VThumbMin = (int)Math.Ceiling(sw * 1.6);
                m.HThumbMin = (int)Math.Ceiling(sw * 1.6);

                m.SliderThumbH = new Size(21, 21);
                m.SliderThumbV = new Size(21, 21);

                IntPtr font = MacObjC.SendD(MacObjC.Cls("NSFont"), "menuFontOfSize:", 0.0);
                double pt = font != IntPtr.Zero ? MacObjC.Double(font, "pointSize") : 0;
                string? family = null;
                if (font != IntPtr.Zero)
                {
                    IntPtr name = MacObjC.Send(font, "familyName");
                    if (name != IntPtr.Zero)
                        family = Marshal.PtrToStringUTF8(MacObjC.Send(name, "UTF8String"));
                }
                if (string.IsNullOrWhiteSpace(family) || family.StartsWith(".")) family = "Helvetica Neue";
                if (pt <= 0) pt = 14;
                m.MenuFontFamily = family;
                m.MenuFontSize = pt;
                m.MenuFontBold = false;

                m.Menu = BuildMenuMetrics(pt);
            }
            finally { MacObjC.PoolPop(pool); }
            return m;
        }

        static MenuMetrics BuildMenuMetrics(double fontPt)
        {
            var m = new MenuMetrics();
            m.BarHeight = Math.Ceiling(fontPt * 1.7);
            m.ItemMinHeight = Math.Ceiling(fontPt * 1.55);
            m.IconSize = 16;
            m.CheckBoxW = 14;
            m.CheckBoxH = 14;
            m.GutterWidth = 22;
            m.GutterLineWidth = 0;
            m.TextBorder = 4;
            m.ArrowW = 8;
            m.ArrowH = 12;
            m.ArrowColumn = 16;
            m.SeparatorHeight = 9;
            m.PopupPadding = new Thickness(0, 5, 0, 5);
            m.BarItemPadding = new Thickness(8, 0, 8, 0);
            m.DropRight = false;
            m.Report = $"NativeMenuMetrics (macOS): barH={m.BarHeight} gutter={m.GutterWidth} rowMin={m.ItemMinHeight} sepH={m.SeparatorHeight}";
            return m;
        }

        public int ResolveState(NativePartKind kind, NativePartFlags f)
        {
            bool Has(NativePartFlags x) => (f & x) == x;

            bool dis = Has(NativePartFlags.Disabled), pressed = Has(NativePartFlags.Pressed), hot = Has(NativePartFlags.Hot);
            bool sel = Has(NativePartFlags.Selected);

            switch (kind)
            {
                case NativePartKind.PushButton:
                    return dis ? SDis : pressed ? SPressed : 0;

                case NativePartKind.CheckBox:
                    return (dis ? SDis : pressed ? SPressed : 0)
                         | (Has(NativePartFlags.Checked) ? SChecked : 0)
                         | (Has(NativePartFlags.Indeterminate) ? SMixed : 0);

                case NativePartKind.RadioButton:
                    return (dis ? SDis : pressed ? SPressed : 0) | (Has(NativePartFlags.Checked) ? SChecked : 0);

                case NativePartKind.EditBorder:
                    return dis ? SDis : Has(NativePartFlags.Focus) ? SFocus : 0;

                case NativePartKind.ScrollThumbV:
                case NativePartKind.ScrollThumbH:
                case NativePartKind.SliderThumbH:
                case NativePartKind.SliderThumbV:
                    return dis ? SDis : pressed ? SPressed : hot ? SHot : 0;

                case NativePartKind.ComboReadOnly:
                    return dis ? SDis : (Has(NativePartFlags.DropDownOpen) || pressed) ? SPressed : 0;

                case NativePartKind.TabItem:
                    return (dis ? SDis : hot ? SHot : 0) | (sel ? SSelected : 0);

                case NativePartKind.MenuBarItem:
                    return dis ? SDis : (Has(NativePartFlags.Open) || sel) ? SSelected : 0;

                case NativePartKind.MenuPopupItem:
                case NativePartKind.MenuSubmenuArrow:
                case NativePartKind.MenuCheck:
                    return dis ? SDis : sel ? SSelected : 0;

                default:
                    return 0;
            }
        }

        static IntPtr MakeCell(NativePartKind kind, int state)
        {
            bool dis = (state & SDis) != 0, pressed = (state & SPressed) != 0;
            IntPtr cell;
            switch (kind)
            {
                case NativePartKind.CheckBox:
                case NativePartKind.RadioButton:
                    cell = MacObjC.SendP(MacObjC.Send(MacObjC.Cls("NSButtonCell"), "alloc"), "initTextCell:", NSStr(""));
                    MacObjC.SendN(cell, "setButtonType:", kind == NativePartKind.CheckBox ? 3 : 4);
                    MacObjC.SendB(cell, "setAllowsMixedState:", true);
                    MacObjC.SendN(cell, "setState:", (state & SChecked) != 0 ? 1 : (state & SMixed) != 0 ? -1 : 0);
                    break;

                case NativePartKind.EditBorder:
                    cell = MacObjC.SendP(MacObjC.Send(MacObjC.Cls("NSTextFieldCell"), "alloc"), "initTextCell:", NSStr(""));
                    MacObjC.SendB(cell, "setBezeled:", true);
                    MacObjC.SendN(cell, "setBezelStyle:", 0);
                    MacObjC.SendB(cell, "setEditable:", true);
                    break;

                case NativePartKind.ComboReadOnly:
                    cell = MacObjC.SendPB(MacObjC.Send(MacObjC.Cls("NSPopUpButtonCell"), "alloc"), "initTextCell:pullsDown:", NSStr(""), false);
                    break;

                default:
                    cell = MacObjC.SendP(MacObjC.Send(MacObjC.Cls("NSButtonCell"), "alloc"), "initTextCell:", NSStr(""));
                    MacObjC.SendN(cell, "setBezelStyle:", 1);
                    MacObjC.SendN(cell, "setButtonType:", 7);
                    break;
            }
            MacObjC.SendB(cell, "setEnabled:", !dis);
            MacObjC.SendB(cell, "setHighlighted:", pressed && !dis);
            return cell;
        }

        static void DrawCell(IntPtr cg, IntPtr cell, MacCG.CGRect frame)
        {
            IntPtr gc = MacObjC.Cls("NSGraphicsContext");
            IntPtr ns = MacObjC.SendPB(gc, "graphicsContextWithCGContext:flipped:", cg, false);
            MacObjC.Send(gc, "saveGraphicsState");
            MacObjC.SendP(gc, "setCurrentContext:", ns);
            MacObjC.SendDraw(cell, "drawWithFrame:inView:", frame, IntPtr.Zero);
            MacObjC.Send(gc, "restoreGraphicsState");
        }

        static void FillShape(IntPtr cg, MacCG.CGRect r, double radius, IntPtr nsColor)
        {
            if (r.W <= 0 || r.H <= 0) return;
            MacCG.CGContextSetFillColorWithColor(cg, MacObjC.Send(nsColor, "CGColor"));
            radius = Math.Min(radius, Math.Min(r.W, r.H) / 2);
            if (radius <= 0)
            {
                MacCG.CGContextFillRect(cg, r);
                return;
            }
            IntPtr path = MacCG.CGPathCreateWithRoundedRect(r, radius, radius, IntPtr.Zero);
            MacCG.CGContextAddPath(cg, path);
            MacCG.CGContextFillPath(cg);
            MacCG.CGPathRelease(path);
        }

        static void StrokeShape(IntPtr cg, MacCG.CGRect r, double radius, IntPtr nsColor, double width)
        {
            if (r.W <= 0 || r.H <= 0) return;
            MacCG.CGContextSetStrokeColorWithColor(cg, MacObjC.Send(nsColor, "CGColor"));
            MacCG.CGContextSetLineWidth(cg, width);
            radius = Math.Min(radius, Math.Min(r.W, r.H) / 2);
            IntPtr path = MacCG.CGPathCreateWithRoundedRect(r, radius, radius, IntPtr.Zero);
            MacCG.CGContextAddPath(cg, path);
            MacCG.CGContextStrokePath(cg);
            MacCG.CGPathRelease(path);
        }

        static void Polyline(IntPtr cg, IntPtr nsColor, double width, params (double X, double Y)[] pts)
        {
            if (pts.Length < 2) return;
            MacCG.CGContextSetStrokeColorWithColor(cg, MacObjC.Send(nsColor, "CGColor"));
            MacCG.CGContextSetLineWidth(cg, width);
            MacCG.CGContextSetLineCap(cg, 1);
            MacCG.CGContextSetLineJoin(cg, 1);
            MacCG.CGContextBeginPath(cg);
            MacCG.CGContextMoveToPoint(cg, pts[0].X, pts[0].Y);
            for (int i = 1; i < pts.Length; i++)
                MacCG.CGContextAddLineToPoint(cg, pts[i].X, pts[i].Y);
            MacCG.CGContextStrokePath(cg);
        }

        static bool Draw(NativePartKind kind, bool vertical, int state, IntPtr cg, double lw, double lh)
        {
            bool dis = (state & SDis) != 0, pressed = (state & SPressed) != 0, hot = (state & SHot) != 0;
            bool selected = (state & SSelected) != 0;
            var full = new MacCG.CGRect(0, 0, lw, lh);

            switch (kind)
            {
                case NativePartKind.PushButton:
                case NativePartKind.CheckBox:
                case NativePartKind.RadioButton:
                case NativePartKind.EditBorder:
                case NativePartKind.ComboReadOnly:
                    {
                        IntPtr cell = MakeCell(kind, state);
                        try { DrawCell(cg, cell, full); }
                        finally { MacObjC.Send(cell, "release"); }
                        return true;
                    }

                case NativePartKind.ProgressTrack:
                case NativePartKind.ProgressFill:
                    {
                        double t = 6;
                        var r = vertical ? new MacCG.CGRect((lw - t) / 2, 0, t, lh) : new MacCG.CGRect(0, (lh - t) / 2, lw, t);
                        FillShape(cg, r, t / 2, kind == NativePartKind.ProgressTrack ? Color("tertiaryLabelColor") : Color("controlAccentColor"));
                        return true;
                    }

                case NativePartKind.ScrollTrackLowerV:
                case NativePartKind.ScrollTrackUpperV:
                    FillShape(cg, full, 0, Color("controlBackgroundColor"));
                    Polyline(cg, Color("separatorColor"), 1, (0.5, 0), (0.5, lh));
                    return true;

                case NativePartKind.ScrollTrackLowerH:
                case NativePartKind.ScrollTrackUpperH:
                    FillShape(cg, full, 0, Color("controlBackgroundColor"));
                    Polyline(cg, Color("separatorColor"), 1, (0, lh - 0.5), (lw, lh - 0.5));
                    return true;

                case NativePartKind.ScrollThumbV:
                case NativePartKind.ScrollThumbH:
                    {
                        var r = kind == NativePartKind.ScrollThumbV
                            ? new MacCG.CGRect(3, 2, lw - 6, lh - 4)
                            : new MacCG.CGRect(2, 3, lw - 4, lh - 6);
                        IntPtr color = dis ? Color("tertiaryLabelColor")
                                     : pressed ? WithAlpha(Color("labelColor"), 0.65)
                                     : hot ? WithAlpha(Color("labelColor"), 0.5)
                                     : Color("secondaryLabelColor");
                        FillShape(cg, r, Math.Min(r.W, r.H) / 2, color);
                        return true;
                    }

                case NativePartKind.TabPane:
                    {
                        var r = new MacCG.CGRect(0.5, 0.5, lw - 1, lh - 1);
                        FillShape(cg, r, 6, Color("controlBackgroundColor"));
                        StrokeShape(cg, r, 6, Color("separatorColor"), 1);
                        return true;
                    }

                case NativePartKind.TabItem:
                    {
                        var r = new MacCG.CGRect(0.5, 0.5, lw - 1, lh - 0.5);
                        FillShape(cg, r, 5, selected ? Color("controlBackgroundColor") : Color("windowBackgroundColor"));
                        if (hot && !selected) FillShape(cg, r, 5, Color("quaternaryLabelColor"));
                        StrokeShape(cg, r, 5, Color("separatorColor"), 1);
                        return true;
                    }

                case NativePartKind.SliderTrackH:
                case NativePartKind.SliderTrackV:
                    FillShape(cg, full, Math.Min(lw, lh) / 2, dis ? Color("quaternaryLabelColor") : Color("tertiaryLabelColor"));
                    return true;

                case NativePartKind.SliderThumbH:
                case NativePartKind.SliderThumbV:
                    {
                        double d = Math.Max(1, Math.Min(lw, lh) - 3);
                        var r = new MacCG.CGRect((lw - d) / 2, (lh - d) / 2, d, d);
                        MacCG.CGContextSaveGState(cg);
                        MacCG.CGContextSetShadowWithColor(cg, new MacCG.CGSize(0, -0.5), 2,
                            MacObjC.Send(WithAlpha(Color("blackColor"), 0.3), "CGColor"));
                        MacCG.CGContextSetFillColorWithColor(cg, MacObjC.Send(dis ? WithAlpha(Color("controlColor"), 0.6) : Color("controlColor"), "CGColor"));
                        MacCG.CGContextFillEllipseInRect(cg, r);
                        MacCG.CGContextRestoreGState(cg);
                        MacCG.CGContextSetStrokeColorWithColor(cg, MacObjC.Send(Color("separatorColor"), "CGColor"));
                        MacCG.CGContextSetLineWidth(cg, 0.5);
                        MacCG.CGContextStrokeEllipseInRect(cg, r);
                        return true;
                    }

                case NativePartKind.MenuBarItem:
                    if (selected)
                        FillShape(cg, new MacCG.CGRect(1, 1, lw - 2, lh - 2), 4, Color("selectedContentBackgroundColor"));
                    return true;

                case NativePartKind.MenuPopupBackground:
                    FillShape(cg, full, 0, Color("controlBackgroundColor"));
                    return true;

                case NativePartKind.MenuPopupBorders:
                    StrokeShape(cg, new MacCG.CGRect(0.5, 0.5, lw - 1, lh - 1), 0, Color("separatorColor"), 1);
                    return true;

                case NativePartKind.MenuPopupItem:
                    if (selected)
                        FillShape(cg, new MacCG.CGRect(5, 0, lw - 10, lh), 4, Color("selectedContentBackgroundColor"));
                    return true;

                case NativePartKind.MenuPopupSeparator:
                    Polyline(cg, Color("separatorColor"), 1, (0, lh / 2), (lw, lh / 2));
                    return true;

                case NativePartKind.MenuSubmenuArrow:
                    {
                        IntPtr color = dis ? Color("tertiaryLabelColor") : selected ? Color("selectedMenuItemTextColor") : Color("secondaryLabelColor");
                        double cx = lw / 2, cy = lh / 2;
                        Polyline(cg, color, 1.5, (cx - 2, cy + 4), (cx + 2, cy), (cx - 2, cy - 4));
                        return true;
                    }

                case NativePartKind.MenuCheck:
                    {
                        IntPtr color = dis ? Color("tertiaryLabelColor") : selected ? Color("selectedMenuItemTextColor") : Color("labelColor");
                        double cx = lw / 2, cy = lh / 2;
                        Polyline(cg, color, 1.5, (cx - 4, cy), (cx - 1.5, cy - 3.5), (cx + 4, cy + 4));
                        return true;
                    }

                default:
                    return false;
            }
        }

        public WriteableBitmap? Render(NativePartKind kind, bool vertical, int state, int w, int h, uint dpi)
        {
            if (!IsSupported || !HasPart(kind) || w <= 0 || h <= 0) return null;

            double scale = dpi / 96.0;
            int len = w * h * 4;
            IntPtr pool = MacObjC.PoolPush();
            IntPtr buf = Marshal.AllocHGlobal(len);
            IntPtr space = MacCG.CGColorSpaceCreateDeviceRGB();
            IntPtr cg = IntPtr.Zero;
            try
            {
                Marshal.Copy(new byte[len], 0, buf, len);
                cg = MacCG.CGBitmapContextCreate(buf, (nuint)w, (nuint)h, 8, (nuint)(w * 4), space, 8194u);
                if (cg == IntPtr.Zero) return null;

                ApplyAppearance();
                MacCG.CGContextScaleCTM(cg, scale, scale);
                if (!Draw(kind, vertical, state, cg, w / scale, h / scale)) return null;

                var bmp = new WriteableBitmap(new PixelSize(w, h), new Vector(dpi, dpi),
                                              PixelFormat.Bgra8888, AlphaFormat.Premul);
                using (var fb = bmp.Lock())
                {
                    var row = new byte[w * 4];
                    for (int y = 0; y < h; y++)
                    {
                        Marshal.Copy(buf + y * w * 4, row, 0, w * 4);
                        Marshal.Copy(row, 0, fb.Address + y * fb.RowBytes, w * 4);
                    }
                }
                return bmp;
            }
            finally
            {
                if (cg != IntPtr.Zero) MacCG.CGContextRelease(cg);
                MacCG.CGColorSpaceRelease(space);
                Marshal.FreeHGlobal(buf);
                MacObjC.PoolPop(pool);
            }
        }

        public Size PartSize(NativePartKind kind, bool vertical, int state, uint dpi)
        {
            double scale = dpi / 96.0;
            if (!IsSupported || kind is not (NativePartKind.CheckBox or NativePartKind.RadioButton))
                return new Size(16 * scale, 16 * scale);

            IntPtr pool = MacObjC.PoolPush();
            try
            {
                ApplyAppearance();
                IntPtr cell = MakeCell(kind, state);
                try
                {
                    var s = MacObjC.Size(cell, "cellSize");
                    double w = s.W > 0 ? s.W : 16, h = s.H > 0 ? s.H : 16;
                    return new Size(w * scale, h * scale);
                }
                finally { MacObjC.Send(cell, "release"); }
            }
            finally { MacObjC.PoolPop(pool); }
        }

        public double TransitionMs(NativePartKind kind, bool vertical, int from, int to, uint dpi) => 0;

        public void Clear()
        {
        }
    }

    #region P/Invoke

    static class MacObjC
    {
        const string Lib = "/usr/lib/libobjc.A.dylib";

        static readonly Dictionary<string, IntPtr> _classes = new();
        static readonly Dictionary<string, IntPtr> _selectors = new();

        [DllImport(Lib, EntryPoint = "objc_getClass")]
        static extern IntPtr objc_getClass([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

        [DllImport(Lib, EntryPoint = "sel_registerName")]
        static extern IntPtr sel_registerName([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

        [DllImport(Lib)]
        static extern IntPtr objc_autoreleasePoolPush();

        [DllImport(Lib)]
        static extern void objc_autoreleasePoolPop(IntPtr pool);

        [DllImport(Lib, EntryPoint = "objc_msgSend")]
        static extern IntPtr msg(IntPtr r, IntPtr s);

        [DllImport(Lib, EntryPoint = "objc_msgSend")]
        static extern IntPtr msgP(IntPtr r, IntPtr s, IntPtr a);

        [DllImport(Lib, EntryPoint = "objc_msgSend")]
        static extern IntPtr msgPB(IntPtr r, IntPtr s, IntPtr a, byte b);

        [DllImport(Lib, EntryPoint = "objc_msgSend")]
        static extern IntPtr msgN(IntPtr r, IntPtr s, nint a);

        [DllImport(Lib, EntryPoint = "objc_msgSend")]
        static extern IntPtr msgD(IntPtr r, IntPtr s, double a);

        [DllImport(Lib, EntryPoint = "objc_msgSend")]
        static extern IntPtr msgB(IntPtr r, IntPtr s, byte a);

        [DllImport(Lib, EntryPoint = "objc_msgSend")]
        static extern IntPtr msgPPPP(IntPtr r, IntPtr s, IntPtr a, IntPtr b, IntPtr c, IntPtr d);

        [DllImport(Lib, EntryPoint = "objc_msgSend")]
        static extern IntPtr msgDraw(IntPtr r, IntPtr s, MacCG.CGRect frame, IntPtr view);

        [DllImport(Lib, EntryPoint = "objc_msgSend")]
        static extern double msgDouble(IntPtr r, IntPtr s);

        [DllImport(Lib, EntryPoint = "objc_msgSend")]
        static extern double msgDoubleNN(IntPtr r, IntPtr s, nint a, nint b);

        [DllImport(Lib, EntryPoint = "objc_msgSend")]
        static extern MacCG.CGSize msgSize(IntPtr r, IntPtr s);

        public static IntPtr Cls(string name)
        {
            if (!_classes.TryGetValue(name, out var c))
                _classes[name] = c = objc_getClass(name);
            return c;
        }

        static IntPtr Sel(string name)
        {
            if (!_selectors.TryGetValue(name, out var s))
                _selectors[name] = s = sel_registerName(name);
            return s;
        }

        public static IntPtr PoolPush() => objc_autoreleasePoolPush();
        public static void PoolPop(IntPtr pool) => objc_autoreleasePoolPop(pool);

        public static IntPtr Send(IntPtr o, string sel) => msg(o, Sel(sel));
        public static IntPtr SendP(IntPtr o, string sel, IntPtr a) => msgP(o, Sel(sel), a);
        public static IntPtr SendPB(IntPtr o, string sel, IntPtr a, bool b) => msgPB(o, Sel(sel), a, b ? (byte)1 : (byte)0);
        public static IntPtr SendN(IntPtr o, string sel, nint a) => msgN(o, Sel(sel), a);
        public static IntPtr SendD(IntPtr o, string sel, double a) => msgD(o, Sel(sel), a);
        public static IntPtr SendB(IntPtr o, string sel, bool a) => msgB(o, Sel(sel), a ? (byte)1 : (byte)0);
        public static IntPtr SendPPPP(IntPtr o, string sel, IntPtr a, IntPtr b, IntPtr c, IntPtr d) => msgPPPP(o, Sel(sel), a, b, c, d);
        public static IntPtr SendDraw(IntPtr o, string sel, MacCG.CGRect frame, IntPtr view) => msgDraw(o, Sel(sel), frame, view);
        public static double Double(IntPtr o, string sel) => msgDouble(o, Sel(sel));
        public static double DoubleNN(IntPtr o, string sel, nint a, nint b) => msgDoubleNN(o, Sel(sel), a, b);
        public static MacCG.CGSize Size(IntPtr o, string sel) => msgSize(o, Sel(sel));
    }

    static class MacCG
    {
        const string Lib = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";

        [StructLayout(LayoutKind.Sequential)]
        public struct CGRect
        {
            public double X, Y, W, H;
            public CGRect(double x, double y, double w, double h) { X = x; Y = y; W = w; H = h; }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct CGSize
        {
            public double W, H;
            public CGSize(double w, double h) { W = w; H = h; }
        }

        [DllImport(Lib)]
        public static extern IntPtr CGColorSpaceCreateDeviceRGB();

        [DllImport(Lib)]
        public static extern void CGColorSpaceRelease(IntPtr space);

        [DllImport(Lib)]
        public static extern IntPtr CGBitmapContextCreate(IntPtr data, nuint width, nuint height, nuint bitsPerComponent,
                                                          nuint bytesPerRow, IntPtr space, uint bitmapInfo);

        [DllImport(Lib)]
        public static extern void CGContextRelease(IntPtr ctx);

        [DllImport(Lib)]
        public static extern void CGContextScaleCTM(IntPtr ctx, double sx, double sy);

        [DllImport(Lib)]
        public static extern void CGContextSaveGState(IntPtr ctx);

        [DllImport(Lib)]
        public static extern void CGContextRestoreGState(IntPtr ctx);

        [DllImport(Lib)]
        public static extern void CGContextSetFillColorWithColor(IntPtr ctx, IntPtr color);

        [DllImport(Lib)]
        public static extern void CGContextSetStrokeColorWithColor(IntPtr ctx, IntPtr color);

        [DllImport(Lib)]
        public static extern void CGContextSetLineWidth(IntPtr ctx, double width);

        [DllImport(Lib)]
        public static extern void CGContextSetLineCap(IntPtr ctx, int cap);

        [DllImport(Lib)]
        public static extern void CGContextSetLineJoin(IntPtr ctx, int join);

        [DllImport(Lib)]
        public static extern void CGContextSetShadowWithColor(IntPtr ctx, CGSize offset, double blur, IntPtr color);

        [DllImport(Lib)]
        public static extern void CGContextFillRect(IntPtr ctx, CGRect rect);

        [DllImport(Lib)]
        public static extern void CGContextFillEllipseInRect(IntPtr ctx, CGRect rect);

        [DllImport(Lib)]
        public static extern void CGContextStrokeEllipseInRect(IntPtr ctx, CGRect rect);

        [DllImport(Lib)]
        public static extern void CGContextBeginPath(IntPtr ctx);

        [DllImport(Lib)]
        public static extern void CGContextMoveToPoint(IntPtr ctx, double x, double y);

        [DllImport(Lib)]
        public static extern void CGContextAddLineToPoint(IntPtr ctx, double x, double y);

        [DllImport(Lib)]
        public static extern void CGContextAddPath(IntPtr ctx, IntPtr path);

        [DllImport(Lib)]
        public static extern void CGContextFillPath(IntPtr ctx);

        [DllImport(Lib)]
        public static extern void CGContextStrokePath(IntPtr ctx);

        [DllImport(Lib)]
        public static extern IntPtr CGPathCreateWithRoundedRect(CGRect rect, double cornerWidth, double cornerHeight, IntPtr transform);

        [DllImport(Lib)]
        public static extern void CGPathRelease(IntPtr path);
    }

    #endregion
}