/*==========================================================*/
// NativeTheme.Avalonia copyright (C) OmegaAOL, 2026.
/*==========================================================*/
// License: https://opensource.org/license/mit
// SPDX-License-Identifier: MIT
/*==========================================================*/

using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace NativeTheme.Avalonia
{
    internal sealed class Win32ThemeBackend : INativeThemeBackend
    {
        // UxTheme MENU class part ids
        const int POPUPBACKGROUND = 9, POPUPCHECK = 11, POPUPCHECKBACKGROUND = 12, POPUPGUTTER = 13,
                  POPUPITEM = 14, POPUPSEPARATOR = 15, POPUPSUBMENU = 16, BARITEM = 8;
        // property ids
        const int TMT_BORDERSIZE = 2403, TMT_SIZINGMARGINS = 3601, TMT_CONTENTMARGINS = 3602;

        public bool IsSupported =>
            OperatingSystem.IsWindows()
            && Win32.IsThemeActive()
            && !IsUsingLuna10();

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryEx(
    string fileName,
    IntPtr file,
    uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "LoadStringW")]
        private static extern int LoadString(
            IntPtr instance,
            uint id,
            StringBuilder buffer,
            int bufferMax);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FreeLibrary(IntPtr module);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int GetCurrentThemeName(
    StringBuilder themeFileName,
    int maxNameChars,
    StringBuilder colorName,
    int maxColorChars,
    StringBuilder sizeName,
    int maxSizeChars);

        [SupportedOSPlatform("windows")]
        public static bool IsUsingLuna10() // for SOME reason this larp makes nativetheme crash the whole app, wtf...
        {
            StringBuilder themePath = new StringBuilder(1024);
            StringBuilder color = new StringBuilder(256);
            StringBuilder size = new StringBuilder(256);

            if (GetCurrentThemeName(
                themePath, themePath.Capacity,
                color, color.Capacity,
                size, size.Capacity) != 0)
                return false;

            const uint LOAD_LIBRARY_AS_DATAFILE = 0x00000002;
            const uint LOAD_LIBRARY_AS_IMAGE_RESOURCE = 0x00000020;

            IntPtr module = LoadLibraryEx(
                themePath.ToString(),
                IntPtr.Zero,
                LOAD_LIBRARY_AS_DATAFILE | LOAD_LIBRARY_AS_IMAGE_RESOURCE);

            if (module == IntPtr.Zero)
                return false;

            try
            {
                StringBuilder value = new StringBuilder(256);

                int length = LoadString(module, 104, value, value.Capacity);

                return length > 0
                    && string.Equals(
                        value.ToString(),
                        "vaporvan",
                        StringComparison.OrdinalIgnoreCase);
            }
            finally
            {
                FreeLibrary(module);
            }
        }

        static string Hex(int colorIndex)
        {
            uint c = Win32.GetSysColor(colorIndex); // 0x00BBGGRR
            return $"#{c & 0xFF:X2}{(c >> 8) & 0xFF:X2}{(c >> 16) & 0xFF:X2}";
        }

        public NativeThemeMetrics GetMetrics()
        {
            var m = new NativeThemeMetrics();
            m.ButtonText = Hex(18);
            m.WindowText = Hex(8);
            m.Window = Hex(5);
            m.GrayText = Hex(17);
            m.Highlight = Hex(13);
            m.HighlightText = Hex(14);

            m.VScrollWidth = Win32.Metric(2);   // SM_CXVSCROLL  (vertical bar width)
            m.VScrollArrowHeight = Win32.Metric(20); // SM_CYVSCROLL (arrow height)
            m.HScrollHeight = Win32.Metric(3);   // SM_CYHSCROLL  (horizontal bar height)
            m.HScrollArrowWidth = Win32.Metric(21); // SM_CXHSCROLL (arrow width)
            m.VThumbMin = Win32.Metric(9);  // SM_CYVTHUMB
            m.HThumbMin = Win32.Metric(10); // SM_CXHTHUMB
            m.Frame = Hex(6);          // COLOR_WINDOWFRAME
            m.SliderThumbH = NativeRenderer.PartSize("TRACKBAR", 3, 1, 96); // TKP_THUMB
            m.SliderThumbV = NativeRenderer.PartSize("TRACKBAR", 6, 1, 96); // TKP_THUMBVERT
            m.Highlight3D = Hex(20);      // COLOR_3DHILIGHT
            m.MenuText = Hex(7);       // COLOR_MENUTEXT
            var mf = Win32.MenuFont();
            m.MenuFontFamily = mf.Family;
            m.MenuFontSize = mf.Size;
            m.MenuFontBold = mf.Bold;
            m.Menu = ReadMenuMetrics();
            return m;
        }

        static string Fmt(Win32.MARGINS g) => g.left + "," + g.top + "," + g.right + "," + g.bottom;

        static MenuMetrics ReadMenuMetrics(uint dpi = 96)
        {
            var m = new MenuMetrics();
            var r = new StringBuilder("NativeMenuMetrics @" + dpi + "dpi:");

            int cyMenu = Win32.Metric(15); // SM_CYMENU
            if (cyMenu > 0) { m.BarHeight = cyMenu; r.Append(" barH=" + cyMenu); }
            int icon = Win32.Metric(49);   // SM_CXSMICON
            if (icon > 0) { m.IconSize = icon; r.Append(" icon=" + icon); }
            m.DropRight = Win32.Metric(40) != 0; // SM_MENUDROPALIGNMENT
            r.Append(" dropRight=" + m.DropRight);

            bool okItem = NativeRenderer.TryMargins("MENU", POPUPITEM, TMT_CONTENTMARGINS, dpi, out var item);
            bool okCheck = NativeRenderer.TryTrueSize("MENU", POPUPCHECK, dpi, out var check);
            bool okCheckM = NativeRenderer.TryMargins("MENU", POPUPCHECK, TMT_CONTENTMARGINS, dpi, out var checkM);
            bool okCbM = NativeRenderer.TryMargins("MENU", POPUPCHECKBACKGROUND, TMT_CONTENTMARGINS, dpi, out var cbM);
            r.Append(" | itemM=" + (okItem ? Fmt(item) : "n/a"));
            r.Append(" check=" + (okCheck ? check.cx + "x" + check.cy : "n/a"));
            r.Append(" checkM=" + (okCheckM ? Fmt(checkM) : "n/a"));
            r.Append(" checkBgM=" + (okCbM ? Fmt(cbM) : "n/a"));

            if (okCheck && check.cx > 0 && check.cy > 0)
            {
                int cmx = okCheckM ? checkM.left + checkM.right : 0, cmy = okCheckM ? checkM.top + checkM.bottom : 0;
                m.CheckBoxW = check.cx + cmx;
                m.CheckBoxH = check.cy + cmy;
                m.ItemMinHeight = m.CheckBoxH; // a themed row is never shorter than its check box
                m.GutterWidth = (okItem ? item.left : 0) + (okCbM ? cbM.left + cbM.right : 0) + cmx + Math.Max(m.IconSize, check.cx);
            }

            if (NativeRenderer.TryInt("MENU", POPUPBACKGROUND, TMT_BORDERSIZE, dpi, out int tb) && tb > 0)
                m.TextBorder = tb;
            r.Append(" textBorder=" + m.TextBorder);

            m.GutterLineWidth = (NativeRenderer.TryTrueSize("MENU", POPUPGUTTER, dpi, out var gut) && gut.cx > 0)
    ? gut.cx
    : 2;   // include 3d border in gutter width if no theme info
            r.Append(" gutterLine=" + m.GutterLineWidth);

            bool okArrow = NativeRenderer.TryTrueSize("MENU", POPUPSUBMENU, dpi, out var arrow);
            bool okArrowM = NativeRenderer.TryMargins("MENU", POPUPSUBMENU, TMT_CONTENTMARGINS, dpi, out var arrowM);
            if (okArrow && arrow.cx > 0 && arrow.cy > 0)
            {
                m.ArrowW = arrow.cx; m.ArrowH = arrow.cy;
                m.ArrowColumn = arrow.cx + (okArrowM ? arrowM.left + arrowM.right : 0);
            }
            r.Append(" arrow=" + (okArrow ? arrow.cx + "x" + arrow.cy : "n/a") + " arrowCol=" + m.ArrowColumn);

            bool okSep = NativeRenderer.TryTrueSize("MENU", POPUPSEPARATOR, dpi, out var sep);
            bool okSepM = NativeRenderer.TryMargins("MENU", POPUPSEPARATOR, TMT_CONTENTMARGINS, dpi, out var sepM);
            if (okSepM && sepM.top + sepM.bottom == 0)
                okSepM = NativeRenderer.TryMargins("MENU", POPUPSEPARATOR, TMT_SIZINGMARGINS, dpi, out sepM);
            if (okSep && sep.cy > 0)
                m.SeparatorHeight = sep.cy + (okSepM ? sepM.top + sepM.bottom : 0);
            r.Append(" sep=" + (okSep ? sep.cy.ToString() : "n/a") + " sepM=" + (okSepM ? Fmt(sepM) : "n/a"));
            if (NativeRenderer.TryMargins("MENU", BARITEM, TMT_CONTENTMARGINS, dpi, out var bar)
                && bar.left + bar.right + bar.top + bar.bottom > 0)
            {
                m.BarItemPadding = new Thickness(bar.left, bar.top, bar.right, bar.bottom);
                r.Append(" barItemM=" + Fmt(bar));
            }
            else r.Append(" barItemM=n/a(fallback 6,0,6,0)");

            r.Append(" => gutter=" + m.GutterWidth + " rowMin=" + m.ItemMinHeight + " sepH=" + m.SeparatorHeight);
            m.Report = r.ToString();
            return m;
        }

        public int ResolveState(NativePartKind kind, NativePartFlags f)
        {
            bool Has(NativePartFlags x) => (f & x) == x;

            bool dis = Has(NativePartFlags.Disabled), pressed = Has(NativePartFlags.Pressed), hot = Has(NativePartFlags.Hot);
            int s = dis ? 4 : pressed ? 3 : hot ? 2 : 1; // NORMAL, HOT, PRESSED, DISABLED

            switch (kind)
            {
                case NativePartKind.PushButton:
                    // PBS_DEFAULTED (5) for keyboard-focused buttons .
                    return s == 1 && Has(NativePartFlags.FocusVisible) ? 5 : s;

                case NativePartKind.CheckBox:
                    {
                        int b = Has(NativePartFlags.Checked) ? 5 : Has(NativePartFlags.Indeterminate) ? 9 : 1;
                        return b + (s - 1);
                    }
                case NativePartKind.RadioButton:
                    return (Has(NativePartFlags.Checked) ? 5 : 1) + (s - 1);

                case NativePartKind.EditBorder:
                    return dis ? 4 : Has(NativePartFlags.Focus) ? 3 : hot ? 2 : 1;

                case NativePartKind.ScrollArrowUp: return 1 + (s - 1);
                case NativePartKind.ScrollArrowDown: return 5 + (s - 1);
                case NativePartKind.ScrollArrowLeft: return 9 + (s - 1);
                case NativePartKind.ScrollArrowRight: return 13 + (s - 1);

                case NativePartKind.ProgressTrack:
                case NativePartKind.ProgressFill:
                case NativePartKind.TabPane:
                case NativePartKind.SliderTrackH:
                case NativePartKind.SliderTrackV:
                    return 1;

                case NativePartKind.MenuBarBackground:
                case NativePartKind.MenuPopupBackground:
                case NativePartKind.MenuPopupBorders:
                case NativePartKind.MenuPopupGutter:
                case NativePartKind.MenuPopupSeparator:
                    return 1;

                case NativePartKind.MenuBarItem:
                    {
                        bool open = Has(NativePartFlags.Open), sel = Has(NativePartFlags.Selected);
                        return dis ? (open ? 6 : sel ? 5 : 4) : open ? 3 : sel ? 2 : 1; // MBI_*
                    }
                case NativePartKind.MenuPopupItem:
                    return dis ? (Has(NativePartFlags.Selected) ? 4 : 3) : Has(NativePartFlags.Selected) ? 2 : 1; // MPI_*

                case NativePartKind.MenuSubmenuArrow:
                    return dis ? 2 : 1; // MSM_NORMAL / MSM_DISABLED

                case NativePartKind.MenuCheck:
                    return 2; // MCB_NORMAL (background) . and the checkmark itself is drawn as the "gripper" part

                case NativePartKind.ComboReadOnly:
                    return dis ? 4 : Has(NativePartFlags.DropDownOpen) ? 3 : hot ? 2 : 1;

                case NativePartKind.ComboBorder:
                    return dis ? 4 : Has(NativePartFlags.Focus) || Has(NativePartFlags.DropDownOpen) ? 3 : hot ? 2 : 1;

                case NativePartKind.ComboDropButton:
                    return dis ? 4 : Has(NativePartFlags.DropDownOpen) || pressed ? 3 : hot ? 2 : 1;

                case NativePartKind.TabItem:
                    return dis ? 4 : Has(NativePartFlags.Selected) ? 3 : hot ? 2 : 1;

                case NativePartKind.SliderThumbH:
                case NativePartKind.SliderThumbV:
                    return dis ? 5 : s; // TUS_DISABLED is 5 (4 is FOCUSED)

                default:
                    return s; // thumbs and tracks use NORMAL/HOT/PRESSED/DISABLED directly
            }
        }

        public WriteableBitmap? Render(NativePartKind kind, bool vertical, int state, int w, int h, uint dpi) =>
            NativeRenderer.Get(kind, vertical, state, w, h, dpi);

        public Size PartSize(NativePartKind kind, bool vertical, int state, uint dpi)
        {
            var (cls, parts, _) = NativeRenderer.Describe(kind, vertical);
            return NativeRenderer.PartSize(cls, parts[0], state, dpi);
        }

        public double TransitionMs(NativePartKind kind, bool vertical, int from, int to, uint dpi) =>
            NativeRenderer.TransitionMs(kind, vertical, from, to, dpi);

        public void Clear() => NativeRenderer.Clear();
    }

    #region Rendering

    static class NativeRenderer
    {
        static readonly Dictionary<(string, uint), IntPtr> _themes = new();
        static readonly Dictionary<(string, int, int, uint), Size> _sizes = new();
        static readonly Dictionary<(NativePartKind, bool, int, int, uint), double> _durations = new();
        static readonly object _lock = new();

        public static void Clear()
        {
            lock (_lock)
            {
                _sizes.Clear();
                _durations.Clear();
                foreach (var h in _themes.Values)
                    if (h != IntPtr.Zero) Win32.CloseThemeData(h);
                _themes.Clear();
            }
        }

        /// <summary>UxTheme class, candidate part ids (first that draws wins), optional gripper part.</summary>
        public static (string cls, int[] parts, int gripper) Describe(NativePartKind kind, bool vertical) => kind switch
        {
            NativePartKind.PushButton => ("BUTTON", new[] { 1 }, 0),
            NativePartKind.RadioButton => ("BUTTON", new[] { 2 }, 0),
            NativePartKind.CheckBox => ("BUTTON", new[] { 3 }, 0),
            NativePartKind.EditBorder => ("EDIT", new[] { 6, 1 }, 0), // EDITBORDER_NOSCROLL, EDITTEXT
            NativePartKind.ProgressTrack => ("PROGRESS", new[] { vertical ? 2 : 1 }, 0),
            NativePartKind.ProgressFill => ("PROGRESS", vertical ? new[] { 6, 4 } : new[] { 5, 3 }, 0),
            NativePartKind.ScrollArrowUp or NativePartKind.ScrollArrowDown or
            NativePartKind.ScrollArrowLeft or NativePartKind.ScrollArrowRight => ("SCROLLBAR", new[] { 1 }, 0),
            NativePartKind.ScrollThumbH => ("SCROLLBAR", new[] { 2 }, 8),
            NativePartKind.ScrollThumbV => ("SCROLLBAR", new[] { 3 }, 9),
            NativePartKind.ScrollTrackLowerH => ("SCROLLBAR", new[] { 4 }, 0),
            NativePartKind.ScrollTrackUpperH => ("SCROLLBAR", new[] { 5 }, 0),
            NativePartKind.ScrollTrackLowerV => ("SCROLLBAR", new[] { 6 }, 0),
            NativePartKind.ScrollTrackUpperV => ("SCROLLBAR", new[] { 7 }, 0),
            NativePartKind.ComboReadOnly => ("COMBOBOX", new[] { 5 }, 0),        // CP_READONLY (glossy, non-editable)
            NativePartKind.ComboBorder => ("COMBOBOX", new[] { 4 }, 0),          // CP_BORDER
            NativePartKind.ComboDropButton => ("COMBOBOX", new[] { 6, 1 }, 0),   // CP_DROPDOWNBUTTONRIGHT, CP_DROPDOWNBUTTON
            NativePartKind.TabItem => ("TAB", new[] { 1 }, 0),                   // TABP_TABITEM
            NativePartKind.TabPane => ("TAB", new[] { 9, 10 }, 0),               // TABP_PANE, TABP_BODY
            NativePartKind.SliderTrackH => ("TRACKBAR", new[] { 1 }, 0),         // TKP_TRACK
            NativePartKind.SliderTrackV => ("TRACKBAR", new[] { 2 }, 0),         // TKP_TRACKVERT
            NativePartKind.SliderThumbH => ("TRACKBAR", new[] { 3 }, 0),         // TKP_THUMB
            NativePartKind.SliderThumbV => ("TRACKBAR", new[] { 6 }, 0),         // TKP_THUMBVERT
            NativePartKind.MenuBarBackground => ("MENU", new[] { 7 }, 0),        // MENU_BARBACKGROUND
            NativePartKind.MenuBarItem => ("MENU", new[] { 8 }, 0),              // MENU_BARITEM
            NativePartKind.MenuPopupBackground => ("MENU", new[] { 9 }, 0),      // MENU_POPUPBACKGROUND
            NativePartKind.MenuPopupBorders => ("MENU", new[] { 10 }, 0),        // MENU_POPUPBORDERS
            NativePartKind.MenuPopupGutter => ("MENU", new[] { 13 }, 0),         // MENU_POPUPGUTTER
            NativePartKind.MenuPopupItem => ("MENU", new[] { 14 }, 0),           // MENU_POPUPITEM
            NativePartKind.MenuPopupSeparator => ("MENU", new[] { 15 }, 0),      // MENU_POPUPSEPARATOR
            NativePartKind.MenuSubmenuArrow => ("MENU", new[] { 16 }, 0),        // MENU_POPUPSUBMENU
            NativePartKind.MenuCheck => ("MENU", new[] { 12 }, 11),              // POPUPCHECKBACKGROUND + POPUPCHECK
            _ => ("BUTTON", new[] { 1 }, 0),
        };

        static IntPtr Theme(string cls, uint dpi)
        {
            if (_themes.TryGetValue((cls, dpi), out var h)) return h;
            try { h = Win32.OpenThemeDataForDpi(IntPtr.Zero, cls, dpi); }
            catch (EntryPointNotFoundException) { h = Win32.OpenThemeData(IntPtr.Zero, cls); }
            _themes[(cls, dpi)] = h;
            return h;
        }

        public static double TransitionMs(NativePartKind kind, bool vertical, int from, int to, uint dpi)
        {
            if (!Win32.ClientAreaAnimation())
                return 0;

            lock (_lock)
            {
                var key = (kind, vertical, from, to, dpi);
                if (_durations.TryGetValue(key, out var cached)) return cached;

                double ms = 0;
                var (cls, parts, _) = Describe(kind, vertical);
                var theme = Theme(cls, dpi);
                if (theme != IntPtr.Zero)
                {
                    foreach (int part in parts)
                    {
                        // TMT_TRANSITIONDURATIONS = 6000
                        if (Win32.GetThemeTransitionDuration(theme, part, from, to, 6000, out uint d) == 0 && d > 0)
                        {
                            ms = d;
                            break;
                        }
                    }
                }
                _durations[key] = ms;
                return ms;
            }
        }

        // ---- raw UxTheme queries for layout metrics (state 0 = part-level values, as native menu code uses)
        public static bool TryTrueSize(string cls, int part, uint dpi, out Win32.SIZE size)
        {
            lock (_lock)
            {
                size = default;
                var theme = Theme(cls, dpi);
                if (theme == IntPtr.Zero) return false;
                IntPtr hdc = Win32.CreateCompatibleDC(IntPtr.Zero);
                try { return Win32.GetThemePartSize(theme, hdc, part, 0, IntPtr.Zero, 1 /*TS_TRUE*/, out size) == 0; }
                finally { Win32.DeleteDC(hdc); }
            }
        }

        public static bool TryMargins(string cls, int part, int prop, uint dpi, out Win32.MARGINS margins)
        {
            lock (_lock)
            {
                margins = default;
                var theme = Theme(cls, dpi);
                return theme != IntPtr.Zero
                    && Win32.GetThemeMargins(theme, IntPtr.Zero, part, 0, prop, IntPtr.Zero, out margins) == 0;
            }
        }

        public static bool TryInt(string cls, int part, int prop, uint dpi, out int value)
        {
            lock (_lock)
            {
                value = 0;
                var theme = Theme(cls, dpi);
                return theme != IntPtr.Zero && Win32.GetThemeInt(theme, part, 0, prop, out value) == 0;
            }
        }

        public static Size PartSize(string cls, int part, int state, uint dpi)
        {
            lock (_lock)
            {
                if (_sizes.TryGetValue((cls, part, state, dpi), out var cached)) return cached;
                var size = new Size(13 * dpi / 96.0, 13 * dpi / 96.0); // sane fallback
                var theme = Theme(cls, dpi);
                if (theme != IntPtr.Zero)
                {
                    IntPtr hdc = Win32.CreateCompatibleDC(IntPtr.Zero);
                    try
                    {
                        // TS_DRAW = 2
                        if (Win32.GetThemePartSize(theme, hdc, part, state, IntPtr.Zero, 2, out var s) == 0
                            && s.cx > 0 && s.cy > 0)
                            size = new Size(s.cx, s.cy);
                    }
                    finally { Win32.DeleteDC(hdc); }
                }
                _sizes[(cls, part, state, dpi)] = size;
                return size;
            }
        }

        public static WriteableBitmap? Get(NativePartKind kind, bool vertical, int state, int w, int h, uint dpi)
        {
            lock (_lock)
            {
                return Render(kind, vertical, state, w, h, dpi);
            }
        }

        static WriteableBitmap? Render(NativePartKind kind, bool vertical, int state, int w, int h, uint dpi)
        {
            var (cls, parts, gripper) = Describe(kind, vertical);
            var theme = Theme(cls, dpi);
            if (theme == IntPtr.Zero) return null;

            int len = w * h * 4;
            IntPtr hdc = Win32.CreateCompatibleDC(IntPtr.Zero);
            var bi = new Win32.BITMAPINFOHEADER
            {
                biSize = (uint)Marshal.SizeOf<Win32.BITMAPINFOHEADER>(),
                biWidth = w,
                biHeight = -h, // top-down
                biPlanes = 1,
                biBitCount = 32,
                biCompression = 0,
            };
            IntPtr dib = Win32.CreateDIBSection(hdc, ref bi, 0, out IntPtr bits, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero)
            {
                Win32.DeleteDC(hdc);
                return null;
            }
            IntPtr old = Win32.SelectObject(hdc, dib);

            try
            {
                var onBlack = new byte[len];
                var onWhite = new byte[len];

                // PASS ONE LA
                Marshal.Copy(onBlack, 0, bits, len);
                if (!DrawAll(theme, hdc, parts, gripper, state, w, h)) return null;
                Marshal.Copy(bits, onBlack, 0, len);

                // PASS TWO LA
                Array.Fill(onWhite, (byte)0xFF);
                Marshal.Copy(onWhite, 0, bits, len);
                DrawAll(theme, hdc, parts, gripper, state, w, h);
                Marshal.Copy(bits, onWhite, 0, len);

                var result = new byte[len];
                for (int i = 0; i < len; i += 4)
                {
                    int b = onBlack[i], g = onBlack[i + 1], r = onBlack[i + 2];
                    int diff = ((onWhite[i] - b) + (onWhite[i + 1] - g) + (onWhite[i + 2] - r)) / 3;
                    int a = Math.Clamp(255 - diff, 0, 255);
                    result[i] = (byte)Math.Min(b, a);
                    result[i + 1] = (byte)Math.Min(g, a);
                    result[i + 2] = (byte)Math.Min(r, a);
                    result[i + 3] = (byte)a;
                }

                var bmp = new WriteableBitmap(new PixelSize(w, h), new Vector(dpi, dpi),
                                              PixelFormat.Bgra8888, AlphaFormat.Premul);
                using (var fb = bmp.Lock())
                {
                    for (int y = 0; y < h; y++)
                        Marshal.Copy(result, y * w * 4, fb.Address + y * fb.RowBytes, w * 4);
                }
                return bmp;
            }
            finally
            {
                Win32.SelectObject(hdc, old);
                Win32.DeleteObject(dib);
                Win32.DeleteDC(hdc);
            }
        }

        static bool DrawAll(IntPtr theme, IntPtr hdc, int[] parts, int gripper, int state, int w, int h)
        {
            var rc = new Win32.RECT { left = 0, top = 0, right = w, bottom = h };
            bool drawn = false;
            foreach (int part in parts)
            {
                if (Win32.DrawThemeBackground(theme, hdc, part, state, ref rc, IntPtr.Zero) == 0)
                {
                    drawn = true;
                    break;
                }
            }
            if (!drawn) return false;

            if (gripper != 0 &&
                Win32.GetThemePartSize(theme, hdc, gripper, 1, IntPtr.Zero, 2, out var gs) == 0 &&
                gs.cx > 0 && gs.cy > 0 && gs.cx <= w && gs.cy <= h)
            {
                int x = (w - gs.cx) / 2, y = (h - gs.cy) / 2;
                var grc = new Win32.RECT { left = x, top = y, right = x + gs.cx, bottom = y + gs.cy };
                Win32.DrawThemeBackground(theme, hdc, gripper, 1, ref grc, IntPtr.Zero);
            }
            return true;
        }
    }

    #endregion

    #region P/Invoke

    static class Win32
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int left, top, right, bottom; }

        [StructLayout(LayoutKind.Sequential)]
        public struct SIZE { public int cx, cy; }

        [StructLayout(LayoutKind.Sequential)]
        public struct MARGINS { public int left, right, top, bottom; } // cxLeftWidth, cxRightWidth, cyTopHeight, cyBottomHeight

        [DllImport("uxtheme.dll")]
        public static extern int GetThemeMargins(IntPtr hTheme, IntPtr hdc, int part, int state, int prop, IntPtr rect, out MARGINS margins);

        [DllImport("uxtheme.dll")]
        public static extern int GetThemeInt(IntPtr hTheme, int part, int state, int prop, out int value);

        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth, biHeight;
            public ushort biPlanes, biBitCount;
            public uint biCompression, biSizeImage;
            public int biXPelsPerMeter, biYPelsPerMeter;
            public uint biClrUsed, biClrImportant;
        }

        [DllImport("uxtheme.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool IsThemeActive();

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr OpenThemeData(IntPtr hwnd, string classList);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr OpenThemeDataForDpi(IntPtr hwnd, string classList, uint dpi);

        [DllImport("uxtheme.dll")]
        public static extern int CloseThemeData(IntPtr hTheme);

        [DllImport("uxtheme.dll")]
        public static extern int DrawThemeBackground(IntPtr hTheme, IntPtr hdc, int part, int state,
                                                     ref RECT rect, IntPtr clipRect);

        [DllImport("uxtheme.dll")]
        public static extern int GetThemePartSize(IntPtr hTheme, IntPtr hdc, int part, int state,
                                                  IntPtr rect, int themeSize, out SIZE size);

        [DllImport("uxtheme.dll")]
        public static extern int GetThemeTransitionDuration(IntPtr hTheme, int partId, int stateFrom,
          int stateTo, int propId, out uint duration);

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool SystemParametersInfoInt(uint action, uint param, ref int value, uint winIni);

        public static bool ClientAreaAnimation()
        {
            int v = 1;
            return !SystemParametersInfoInt(0x1042, 0, ref v, 0) || v != 0;
        }

        [DllImport("gdi32.dll")]
        public static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER bmi, uint usage,
                                                     out IntPtr bits, IntPtr section, uint offset);

        [DllImport("gdi32.dll")]
        public static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool DeleteObject(IntPtr obj);

        [DllImport("user32.dll")]
        public static extern uint GetSysColor(int index);

        [DllImport("user32.dll")]
        static extern int GetSystemMetrics(int index);

        [DllImport("user32.dll")]
        static extern int GetSystemMetricsForDpi(int index, uint dpi);

        /// <summary>System metric in pixels at 96 D.P.I... scaling will not work good la....</summary>
        public static int Metric(int index)
        {
            try { return GetSystemMetricsForDpi(index, 96); }
            catch (EntryPointNotFoundException) { return GetSystemMetrics(index); }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct LOGFONT
        {
            public int lfHeight, lfWidth, lfEscapement, lfOrientation, lfWeight;
            public byte lfItalic, lfUnderline, lfStrikeOut, lfCharSet,
                        lfOutPrecision, lfClipPrecision, lfQuality, lfPitchAndFamily;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string lfFaceName;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct NONCLIENTMETRICS
        {
            public uint cbSize;
            public int iBorderWidth, iScrollWidth, iScrollHeight, iCaptionWidth, iCaptionHeight;
            public LOGFONT lfCaptionFont;
            public int iSmCaptionWidth, iSmCaptionHeight;
            public LOGFONT lfSmCaptionFont;
            public int iMenuWidth, iMenuHeight;
            public LOGFONT lfMenuFont;
            public LOGFONT lfStatusFont;
            public LOGFONT lfMessageFont;
            public int iPaddedBorderWidth;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SystemParametersInfoW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool SystemParametersInfo(uint action, uint param, ref NONCLIENTMETRICS ncm, uint winIni);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool SystemParametersInfoForDpi(uint action, uint param, ref NONCLIENTMETRICS ncm, uint winIni, uint dpi);


        public static (string Family, int Size, bool Bold) MenuFont()
        {
            const uint SPI_GETNONCLIENTMETRICS = 0x0029;
            var ncm = new NONCLIENTMETRICS { cbSize = (uint)Marshal.SizeOf<NONCLIENTMETRICS>() };
            bool ok;
            try { ok = SystemParametersInfoForDpi(SPI_GETNONCLIENTMETRICS, ncm.cbSize, ref ncm, 0, 96); }
            catch (EntryPointNotFoundException) { ok = SystemParametersInfo(SPI_GETNONCLIENTMETRICS, ncm.cbSize, ref ncm, 0); }

            var f = ncm.lfMenuFont;
            if (!ok || string.IsNullOrWhiteSpace(f.lfFaceName) || f.lfHeight == 0)
                return ("Segoe UI", 12, false);

            return (f.lfFaceName, Math.Abs(f.lfHeight), f.lfWeight >= 700);
        }
    }

    #endregion
}
