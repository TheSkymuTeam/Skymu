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
    [Flags]
    enum GtkDraw
    {
        None = 0,
        Background = 1,
        Frame = 2,
        Check = 4,
        Option = 8,
        Arrow = 16,
        Strip = 32,
        BackgroundFrame = Background | Frame,
    }

    sealed record GtkNode(string Name, string[] Classes, bool Stateful);

    sealed record GtkPartSpec(GtkNode[] Nodes, GtkDraw Draw, double Angle = 0, double ArrowScale = 1);

    internal sealed class GtkThemeBackend : INativeThemeBackend
    {
        const int Normal = 0, Active = 1, Prelight = 2, Insensitive = 8, Inconsistent = 16,
                  Focused = 32, Checked = 2048, FocusVisible = 8192;

        const ulong GTypeInt = 24, GTypeString = 64;
        const int IconSizeMenu = 1;

        readonly Dictionary<(NativePartKind, bool, int), IntPtr> _contexts = new();
        bool? _supported;

        public bool IsSupported => _supported ??= Probe();

        static bool Probe()
        {
            if (!OperatingSystem.IsLinux()) return false;
            try
            {
                GtkNative.gtk_disable_setlocale();
                return GtkNative.gtk_init_check(IntPtr.Zero, IntPtr.Zero);
            }
            catch (DllNotFoundException) { return false; }
            catch (EntryPointNotFoundException) { return false; }
        }

        static GtkNode Node(string name, params string[] classes) => new GtkNode(name, classes, false);
        static GtkNode StatefulNode(string name, params string[] classes) => new GtkNode(name, classes, true);

        static GtkPartSpec Describe(NativePartKind kind, bool vertical)
        {
            string orient = vertical ? "vertical" : "horizontal";
            return kind switch
            {
                NativePartKind.PushButton => new GtkPartSpec(new[] { Node("button") }, GtkDraw.BackgroundFrame),
                NativePartKind.CheckBox => new GtkPartSpec(new[] { StatefulNode("checkbutton"), Node("check") }, GtkDraw.Check),
                NativePartKind.RadioButton => new GtkPartSpec(new[] { StatefulNode("radiobutton"), Node("radio") }, GtkDraw.Option),
                NativePartKind.EditBorder => new GtkPartSpec(new[] { Node("entry") }, GtkDraw.BackgroundFrame),
                NativePartKind.ProgressTrack => new GtkPartSpec(new[] { Node("progressbar", orient), Node("trough") }, GtkDraw.BackgroundFrame),
                NativePartKind.ProgressFill => new GtkPartSpec(new[] { Node("progressbar", orient), Node("trough"), Node("progress") }, GtkDraw.BackgroundFrame),
                NativePartKind.ScrollArrowUp => new GtkPartSpec(new[] { Node("scrollbar", "vertical"), Node("button", "up") }, GtkDraw.BackgroundFrame | GtkDraw.Arrow, 0, 0.5),
                NativePartKind.ScrollArrowDown => new GtkPartSpec(new[] { Node("scrollbar", "vertical"), Node("button", "down") }, GtkDraw.BackgroundFrame | GtkDraw.Arrow, Math.PI, 0.5),
                NativePartKind.ScrollArrowLeft => new GtkPartSpec(new[] { Node("scrollbar", "horizontal"), Node("button", "left") }, GtkDraw.BackgroundFrame | GtkDraw.Arrow, 1.5 * Math.PI, 0.5),
                NativePartKind.ScrollArrowRight => new GtkPartSpec(new[] { Node("scrollbar", "horizontal"), Node("button", "right") }, GtkDraw.BackgroundFrame | GtkDraw.Arrow, 0.5 * Math.PI, 0.5),
                NativePartKind.ScrollThumbV => new GtkPartSpec(new[] { Node("scrollbar", "vertical"), Node("trough"), Node("slider") }, GtkDraw.BackgroundFrame),
                NativePartKind.ScrollThumbH => new GtkPartSpec(new[] { Node("scrollbar", "horizontal"), Node("trough"), Node("slider") }, GtkDraw.BackgroundFrame),
                NativePartKind.ScrollTrackLowerV or NativePartKind.ScrollTrackUpperV =>
                    new GtkPartSpec(new[] { Node("scrollbar", "vertical"), Node("trough") }, GtkDraw.BackgroundFrame),
                NativePartKind.ScrollTrackLowerH or NativePartKind.ScrollTrackUpperH =>
                    new GtkPartSpec(new[] { Node("scrollbar", "horizontal"), Node("trough") }, GtkDraw.BackgroundFrame),
                NativePartKind.ComboReadOnly => new GtkPartSpec(new[] { StatefulNode("combobox"), Node("box", "linked"), Node("button", "combo") }, GtkDraw.BackgroundFrame),
                NativePartKind.ComboBorder => new GtkPartSpec(new[] { StatefulNode("combobox"), Node("box", "linked"), Node("entry") }, GtkDraw.BackgroundFrame),
                NativePartKind.ComboDropButton => new GtkPartSpec(new[] { StatefulNode("combobox"), Node("box", "linked"), Node("button", "combo"), Node("box"), Node("arrow") }, GtkDraw.Arrow, Math.PI, 0.5),
                NativePartKind.TabItem => new GtkPartSpec(new[] { Node("notebook"), Node("header", "top"), Node("tabs"), Node("tab") }, GtkDraw.BackgroundFrame),
                NativePartKind.TabPane => new GtkPartSpec(new[] { Node("notebook"), Node("stack") }, GtkDraw.BackgroundFrame),
                NativePartKind.SliderTrackH => new GtkPartSpec(new[] { Node("scale", "horizontal"), Node("trough") }, GtkDraw.BackgroundFrame),
                NativePartKind.SliderTrackV => new GtkPartSpec(new[] { Node("scale", "vertical"), Node("trough") }, GtkDraw.BackgroundFrame),
                NativePartKind.SliderThumbH => new GtkPartSpec(new[] { Node("scale", "horizontal"), Node("trough"), Node("slider") }, GtkDraw.BackgroundFrame),
                NativePartKind.SliderThumbV => new GtkPartSpec(new[] { Node("scale", "vertical"), Node("trough"), Node("slider") }, GtkDraw.BackgroundFrame),
                NativePartKind.MenuBarBackground => new GtkPartSpec(new[] { Node("menubar") }, GtkDraw.BackgroundFrame),
                NativePartKind.MenuBarItem => new GtkPartSpec(new[] { Node("menubar"), Node("menuitem") }, GtkDraw.BackgroundFrame),
                NativePartKind.MenuPopupBackground => new GtkPartSpec(new[] { Node("menu") }, GtkDraw.Background),
                NativePartKind.MenuPopupBorders => new GtkPartSpec(new[] { Node("menu") }, GtkDraw.Frame),
                NativePartKind.MenuPopupGutter => new GtkPartSpec(new[] { Node("menu") }, GtkDraw.None),
                NativePartKind.MenuPopupItem => new GtkPartSpec(new[] { Node("menu"), Node("menuitem") }, GtkDraw.BackgroundFrame),
                NativePartKind.MenuPopupSeparator => new GtkPartSpec(new[] { Node("menu"), Node("separator") }, GtkDraw.Strip),
                NativePartKind.MenuSubmenuArrow => new GtkPartSpec(new[] { Node("menu"), StatefulNode("menuitem"), Node("arrow", "right") }, GtkDraw.Arrow, 0.5 * Math.PI, 0.5),
                NativePartKind.MenuCheck => new GtkPartSpec(new[] { Node("menu"), StatefulNode("menuitem"), Node("check") }, GtkDraw.Check),
                _ => new GtkPartSpec(new[] { Node("button") }, GtkDraw.BackgroundFrame),
            };
        }

        IntPtr Context(NativePartKind kind, bool vertical, int state)
        {
            var key = (kind, vertical, state);
            if (_contexts.TryGetValue(key, out var cached)) return cached;

            var spec = Describe(kind, vertical);
            IntPtr path = GtkNative.gtk_widget_path_new();
            for (int i = 0; i < spec.Nodes.Length; i++)
            {
                var node = spec.Nodes[i];
                int pos = GtkNative.gtk_widget_path_append_type(path, GtkNative.gtk_widget_get_type());
                GtkNative.gtk_widget_path_iter_set_object_name(path, pos, node.Name);
                foreach (var cls in node.Classes)
                    GtkNative.gtk_widget_path_iter_add_class(path, pos, cls);
                if (node.Stateful || i == spec.Nodes.Length - 1)
                    GtkNative.gtk_widget_path_iter_set_state(path, pos, state);
            }

            IntPtr ctx = GtkNative.gtk_style_context_new();
            GtkNative.gtk_style_context_set_path(ctx, path);
            GtkNative.gtk_widget_path_unref(path);
            GtkNative.gtk_style_context_set_state(ctx, state);
            _contexts[key] = ctx;
            return ctx;
        }

        static IntPtr NewValue(ulong gtype)
        {
            IntPtr v = Marshal.AllocHGlobal(32);
            for (int i = 0; i < 32; i += 8) Marshal.WriteInt64(v, i, 0);
            GObjectNative.g_value_init(v, new UIntPtr(gtype));
            return v;
        }

        static void FreeValue(IntPtr v)
        {
            GObjectNative.g_value_unset(v);
            Marshal.FreeHGlobal(v);
        }

        static int StyleInt(IntPtr ctx, string prop, int state)
        {
            IntPtr v = NewValue(GTypeInt);
            try
            {
                GtkNative.gtk_style_context_get_property(ctx, prop, state, v);
                return GObjectNative.g_value_get_int(v);
            }
            finally { FreeValue(v); }
        }

        static Size Extents(IntPtr ctx, int state, bool margins)
        {
            double w = StyleInt(ctx, "min-width", state), h = StyleInt(ctx, "min-height", state);
            GtkNative.gtk_style_context_get_padding(ctx, state, out var p);
            GtkNative.gtk_style_context_get_border(ctx, state, out var b);
            w += p.left + p.right + b.left + b.right;
            h += p.top + p.bottom + b.top + b.bottom;
            if (margins)
            {
                GtkNative.gtk_style_context_get_margin(ctx, state, out var mg);
                w += mg.left + mg.right;
                h += mg.top + mg.bottom;
            }
            return new Size(Math.Max(0, w), Math.Max(0, h));
        }

        static Thickness Pad(IntPtr ctx, int state)
        {
            GtkNative.gtk_style_context_get_padding(ctx, state, out var p);
            GtkNative.gtk_style_context_get_border(ctx, state, out var b);
            return new Thickness(p.left + b.left, p.top + b.top, p.right + b.right, p.bottom + b.bottom);
        }

        static string B(double v) =>
            ((int)Math.Round(Math.Clamp(v, 0, 1) * 255)).ToString("X2", CultureInfo.InvariantCulture);

        static string Hex(GtkNative.GdkRGBA c) => "#" + B(c.alpha) + B(c.red) + B(c.green) + B(c.blue);

        static string ForegroundOf(IntPtr ctx, int state)
        {
            GtkNative.gtk_style_context_set_state(ctx, state);
            GtkNative.gtk_style_context_get_color(ctx, state, out var c);
            return Hex(c);
        }

        static string? OpaqueBackgroundOf(IntPtr ctx, int state)
        {
            GtkNative.gtk_style_context_set_state(ctx, state);
            GtkNative.gtk_style_context_get_background_color(ctx, state, out var c);
            return c.alpha > 0.5 ? Hex(c) : null;
        }

        static string? Named(IntPtr ctx, string name) =>
            GtkNative.gtk_style_context_lookup_color(ctx, name, out var c) ? Hex(c) : null;

        static readonly HashSet<string> StyleWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "Bold", "Italic", "Oblique", "Light", "Regular", "Medium", "Semi-Bold", "Semibold",
            "Heavy", "Thin", "Condensed", "Book", "Normal",
        };

        static (string Family, double Px, bool Bold) MenuFont()
        {
            string name = "Sans 10";
            IntPtr settings = GtkNative.gtk_settings_get_default();
            if (settings != IntPtr.Zero)
            {
                IntPtr v = NewValue(GTypeString);
                try
                {
                    GObjectNative.g_object_get_property(settings, "gtk-font-name", v);
                    IntPtr s = GObjectNative.g_value_get_string(v);
                    if (s != IntPtr.Zero)
                        name = Marshal.PtrToStringUTF8(s) ?? name;
                }
                finally { FreeValue(v); }
            }

            var parts = new List<string>(name.Split(' ', StringSplitOptions.RemoveEmptyEntries));
            double pt = 10;
            if (parts.Count > 1 && double.TryParse(parts[^1], NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) && parsed > 0)
            {
                pt = parsed;
                parts.RemoveAt(parts.Count - 1);
            }

            bool bold = false;
            while (parts.Count > 1 && StyleWords.Contains(parts[^1]))
            {
                if (parts[^1].Contains("Bold", StringComparison.OrdinalIgnoreCase)) bold = true;
                parts.RemoveAt(parts.Count - 1);
            }

            return (string.Join(" ", parts), pt * 96.0 / 72.0, bold);
        }

        public NativeThemeMetrics GetMetrics()
        {
            var m = new NativeThemeMetrics();

            IntPtr button = Context(NativePartKind.PushButton, false, Normal);
            IntPtr buttonOff = Context(NativePartKind.PushButton, false, Insensitive);
            IntPtr entry = Context(NativePartKind.EditBorder, false, Normal);
            IntPtr item = Context(NativePartKind.MenuPopupItem, false, Normal);
            IntPtr itemHot = Context(NativePartKind.MenuPopupItem, false, Prelight);

            m.ButtonText = ForegroundOf(button, Normal);
            m.WindowText = ForegroundOf(entry, Normal);
            m.Window = Named(entry, "theme_base_color") ?? OpaqueBackgroundOf(entry, Normal) ?? "#FFFFFFFF";
            m.GrayText = ForegroundOf(buttonOff, Insensitive);
            m.Highlight = Named(entry, "theme_selected_bg_color") ?? OpaqueBackgroundOf(itemHot, Prelight) ?? "#FF3584E4";
            m.HighlightText = Named(entry, "theme_selected_fg_color") ?? ForegroundOf(itemHot, Prelight);
            m.Frame = Named(entry, "borders") ?? "#FF808080";
            m.Highlight3D = "#00000000";
            m.MenuText = ForegroundOf(item, Normal);

            var vSlider = Extents(Context(NativePartKind.ScrollThumbV, false, Normal), Normal, true);
            var vButton = Extents(Context(NativePartKind.ScrollArrowUp, false, Normal), Normal, false);
            var hSlider = Extents(Context(NativePartKind.ScrollThumbH, false, Normal), Normal, true);
            var hButton = Extents(Context(NativePartKind.ScrollArrowLeft, false, Normal), Normal, false);

            m.VScrollWidth = (int)Math.Ceiling(Math.Max(vSlider.Width, vButton.Width));
            if (m.VScrollWidth <= 0) m.VScrollWidth = 14;
            m.VScrollArrowHeight = m.VScrollWidth;
            m.HScrollHeight = (int)Math.Ceiling(Math.Max(hSlider.Height, hButton.Height));
            if (m.HScrollHeight <= 0) m.HScrollHeight = 14;
            m.HScrollArrowWidth = m.HScrollHeight;
            m.VThumbMin = vSlider.Height > 0 ? (int)Math.Ceiling(vSlider.Height) : 20;
            m.HThumbMin = hSlider.Width > 0 ? (int)Math.Ceiling(hSlider.Width) : 20;

            m.SliderThumbH = Extents(Context(NativePartKind.SliderThumbH, false, Normal), Normal, false);
            m.SliderThumbV = Extents(Context(NativePartKind.SliderThumbV, true, Normal), Normal, false);
            if (m.SliderThumbH.Width <= 0 || m.SliderThumbH.Height <= 0) m.SliderThumbH = new Size(16, 16);
            if (m.SliderThumbV.Width <= 0 || m.SliderThumbV.Height <= 0) m.SliderThumbV = new Size(16, 16);

            var font = MenuFont();
            m.MenuFontFamily = font.Family;
            m.MenuFontSize = font.Px;
            m.MenuFontBold = font.Bold;
            m.Menu = BuildMenuMetrics(font.Px);
            return m;
        }

        MenuMetrics BuildMenuMetrics(double fontPx)
        {
            var m = new MenuMetrics();
            double lineH = Math.Ceiling(fontPx * 1.25);

            int iconW = 16;
            if (GtkNative.gtk_icon_size_lookup(IconSizeMenu, out int iw, out _) && iw > 0) iconW = iw;
            m.IconSize = iconW;

            IntPtr barCtx = Context(NativePartKind.MenuBarItem, false, Normal);
            var barItem = Extents(barCtx, Normal, false);
            m.BarHeight = Math.Ceiling(barItem.Height + lineH);
            m.BarItemPadding = Pad(barCtx, Normal);

            IntPtr itemCtx = Context(NativePartKind.MenuPopupItem, false, Normal);
            var item = Extents(itemCtx, Normal, false);
            var itemPad = Pad(itemCtx, Normal);

            var check = Extents(Context(NativePartKind.MenuCheck, false, Checked), Checked, true);
            m.CheckBoxW = check.Width;
            m.CheckBoxH = check.Height;
            m.GutterWidth = Math.Max(m.IconSize, m.CheckBoxW) + itemPad.Left;
            m.GutterLineWidth = 0;
            m.TextBorder = 6;
            m.ItemMinHeight = Math.Ceiling(Math.Max(item.Height + lineH, m.CheckBoxH));

            var arrow = Extents(Context(NativePartKind.MenuSubmenuArrow, false, Normal), Normal, false);
            m.ArrowW = arrow.Width > 0 ? arrow.Width : m.IconSize;
            m.ArrowH = arrow.Height > 0 ? arrow.Height : m.IconSize;
            m.ArrowColumn = m.ArrowW;

            var sep = Extents(Context(NativePartKind.MenuPopupSeparator, false, Normal), Normal, true);
            m.SeparatorHeight = Math.Max(1, sep.Height);

            m.PopupPadding = Pad(Context(NativePartKind.MenuPopupBackground, false, Normal), Normal);

            m.Report = $"NativeMenuMetrics (gtk): barH={m.BarHeight} gutter={m.GutterWidth} rowMin={m.ItemMinHeight} sepH={m.SeparatorHeight} arrow={m.ArrowW}x{m.ArrowH}";
            return m;
        }

        public int ResolveState(NativePartKind kind, NativePartFlags f)
        {
            bool Has(NativePartFlags x) => (f & x) == x;

            bool dis = Has(NativePartFlags.Disabled), pressed = Has(NativePartFlags.Pressed), hot = Has(NativePartFlags.Hot);
            bool sel = Has(NativePartFlags.Selected), dropOpen = Has(NativePartFlags.DropDownOpen);
            int basic = dis ? Insensitive : pressed ? (Active | Prelight) : hot ? Prelight : Normal;

            switch (kind)
            {
                case NativePartKind.PushButton:
                    return dis ? basic : basic | (Has(NativePartFlags.FocusVisible) ? (Focused | FocusVisible) : 0);

                case NativePartKind.CheckBox:
                    return basic | (Has(NativePartFlags.Checked) ? Checked : 0)
                                 | (Has(NativePartFlags.Indeterminate) ? Inconsistent : 0);

                case NativePartKind.RadioButton:
                    return basic | (Has(NativePartFlags.Checked) ? Checked : 0);

                case NativePartKind.EditBorder:
                    return dis ? Insensitive : ((hot ? Prelight : 0) | (Has(NativePartFlags.Focus) ? Focused : 0));

                case NativePartKind.ProgressTrack:
                case NativePartKind.ProgressFill:
                case NativePartKind.ScrollTrackLowerV:
                case NativePartKind.ScrollTrackUpperV:
                case NativePartKind.ScrollTrackLowerH:
                case NativePartKind.ScrollTrackUpperH:
                case NativePartKind.TabPane:
                case NativePartKind.SliderTrackH:
                case NativePartKind.SliderTrackV:
                case NativePartKind.MenuBarBackground:
                case NativePartKind.MenuPopupBackground:
                case NativePartKind.MenuPopupBorders:
                case NativePartKind.MenuPopupGutter:
                case NativePartKind.MenuPopupSeparator:
                    return Normal;

                case NativePartKind.MenuBarItem:
                    return dis ? Insensitive : (Has(NativePartFlags.Open) || sel) ? Prelight : Normal;

                case NativePartKind.MenuPopupItem:
                case NativePartKind.MenuSubmenuArrow:
                    return dis ? Insensitive : sel ? Prelight : Normal;

                case NativePartKind.MenuCheck:
                    return Checked | (dis ? Insensitive : sel ? Prelight : 0);

                case NativePartKind.ComboReadOnly:
                case NativePartKind.ComboDropButton:
                    return dis ? Insensitive : ((hot ? Prelight : 0) | (dropOpen || pressed ? Checked : 0));

                case NativePartKind.ComboBorder:
                    return dis ? Insensitive : ((hot ? Prelight : 0) | (Has(NativePartFlags.Focus) || dropOpen ? Focused : 0));

                case NativePartKind.TabItem:
                    return dis ? Insensitive : ((sel ? Checked : 0) | (hot ? Prelight : 0));

                default:
                    return basic;
            }
        }

        public WriteableBitmap? Render(NativePartKind kind, bool vertical, int state, int w, int h, uint dpi)
        {
            if (!IsSupported) return null;

            var spec = Describe(kind, vertical);
            if (spec.Draw == GtkDraw.None) return null;

            IntPtr ctx = Context(kind, vertical, state);
            double scale = dpi / 96.0;
            GtkNative.gtk_style_context_set_scale(ctx, Math.Max(1, (int)Math.Round(scale)));

            IntPtr surface = CairoNative.cairo_image_surface_create(0, w, h);
            IntPtr cr = CairoNative.cairo_create(surface);
            try
            {
                CairoNative.cairo_scale(cr, scale, scale);
                double lw = w / scale, lh = h / scale;

                if (spec.Draw.HasFlag(GtkDraw.Strip))
                {
                    double sh = Math.Max(1, StyleInt(ctx, "min-height", state));
                    double y = Math.Floor((lh - sh) / 2);
                    GtkNative.gtk_render_background(ctx, cr, 0, y, lw, sh);
                    GtkNative.gtk_render_frame(ctx, cr, 0, y, lw, sh);
                }
                if (spec.Draw.HasFlag(GtkDraw.Background))
                    GtkNative.gtk_render_background(ctx, cr, 0, 0, lw, lh);
                if (spec.Draw.HasFlag(GtkDraw.Frame))
                    GtkNative.gtk_render_frame(ctx, cr, 0, 0, lw, lh);
                if (spec.Draw.HasFlag(GtkDraw.Check))
                    GtkNative.gtk_render_check(ctx, cr, 0, 0, lw, lh);
                if (spec.Draw.HasFlag(GtkDraw.Option))
                    GtkNative.gtk_render_option(ctx, cr, 0, 0, lw, lh);
                if (spec.Draw.HasFlag(GtkDraw.Arrow))
                {
                    double size = Math.Max(1, Math.Floor(Math.Min(lw, lh) * spec.ArrowScale));
                    GtkNative.gtk_render_arrow(ctx, cr, spec.Angle, (lw - size) / 2, (lh - size) / 2, size);
                }

                CairoNative.cairo_surface_flush(surface);
                IntPtr data = CairoNative.cairo_image_surface_get_data(surface);
                int stride = CairoNative.cairo_image_surface_get_stride(surface);
                if (data == IntPtr.Zero) return null;

                var bmp = new WriteableBitmap(new PixelSize(w, h), new Vector(dpi, dpi),
                                              PixelFormat.Bgra8888, AlphaFormat.Premul);
                using (var fb = bmp.Lock())
                {
                    var row = new byte[w * 4];
                    for (int y = 0; y < h; y++)
                    {
                        Marshal.Copy(data + y * stride, row, 0, w * 4);
                        Marshal.Copy(row, 0, fb.Address + y * fb.RowBytes, w * 4);
                    }
                }
                return bmp;
            }
            finally
            {
                CairoNative.cairo_destroy(cr);
                CairoNative.cairo_surface_destroy(surface);
            }
        }

        public Size PartSize(NativePartKind kind, bool vertical, int state, uint dpi)
        {
            double scale = dpi / 96.0;
            var e = Extents(Context(kind, vertical, state), state, false);
            if (e.Width <= 0 || e.Height <= 0)
                return new Size(16 * scale, 16 * scale);
            return new Size(e.Width * scale, e.Height * scale);
        }

        public double TransitionMs(NativePartKind kind, bool vertical, int from, int to, uint dpi) => 0;

        public void Clear()
        {
            if (_supported != true) return;

            for (int i = 0; i < 64 && GtkNative.gtk_events_pending(); i++)
                GtkNative.gtk_main_iteration_do(false);

            foreach (var ctx in _contexts.Values)
                if (ctx != IntPtr.Zero) GObjectNative.g_object_unref(ctx);
            _contexts.Clear();
        }
    }

    #region P/Invoke

    static class GtkNative
    {
        const string Lib = "libgtk-3.so.0";

        [StructLayout(LayoutKind.Sequential)]
        public struct GtkBorder { public short left, right, top, bottom; }

        [StructLayout(LayoutKind.Sequential)]
        public struct GdkRGBA { public double red, green, blue, alpha; }

        [DllImport(Lib)]
        public static extern void gtk_disable_setlocale();

        [DllImport(Lib)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool gtk_init_check(IntPtr argc, IntPtr argv);

        [DllImport(Lib)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool gtk_events_pending();

        [DllImport(Lib)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool gtk_main_iteration_do([MarshalAs(UnmanagedType.Bool)] bool blocking);

        [DllImport(Lib)]
        public static extern UIntPtr gtk_widget_get_type();

        [DllImport(Lib)]
        public static extern IntPtr gtk_widget_path_new();

        [DllImport(Lib)]
        public static extern int gtk_widget_path_append_type(IntPtr path, UIntPtr type);

        [DllImport(Lib)]
        public static extern void gtk_widget_path_iter_set_object_name(IntPtr path, int pos,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string name);

        [DllImport(Lib)]
        public static extern void gtk_widget_path_iter_add_class(IntPtr path, int pos,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string name);

        [DllImport(Lib)]
        public static extern void gtk_widget_path_iter_set_state(IntPtr path, int pos, int state);

        [DllImport(Lib)]
        public static extern void gtk_widget_path_unref(IntPtr path);

        [DllImport(Lib)]
        public static extern IntPtr gtk_style_context_new();

        [DllImport(Lib)]
        public static extern void gtk_style_context_set_path(IntPtr ctx, IntPtr path);

        [DllImport(Lib)]
        public static extern void gtk_style_context_set_state(IntPtr ctx, int state);

        [DllImport(Lib)]
        public static extern void gtk_style_context_set_scale(IntPtr ctx, int scale);

        [DllImport(Lib)]
        public static extern void gtk_style_context_get_padding(IntPtr ctx, int state, out GtkBorder border);

        [DllImport(Lib)]
        public static extern void gtk_style_context_get_border(IntPtr ctx, int state, out GtkBorder border);

        [DllImport(Lib)]
        public static extern void gtk_style_context_get_margin(IntPtr ctx, int state, out GtkBorder border);

        [DllImport(Lib)]
        public static extern void gtk_style_context_get_color(IntPtr ctx, int state, out GdkRGBA color);

        [DllImport(Lib)]
        public static extern void gtk_style_context_get_background_color(IntPtr ctx, int state, out GdkRGBA color);

        [DllImport(Lib)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool gtk_style_context_lookup_color(IntPtr ctx,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string name, out GdkRGBA color);

        [DllImport(Lib)]
        public static extern void gtk_style_context_get_property(IntPtr ctx,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string property, int state, IntPtr value);

        [DllImport(Lib)]
        public static extern void gtk_render_background(IntPtr ctx, IntPtr cr, double x, double y, double w, double h);

        [DllImport(Lib)]
        public static extern void gtk_render_frame(IntPtr ctx, IntPtr cr, double x, double y, double w, double h);

        [DllImport(Lib)]
        public static extern void gtk_render_check(IntPtr ctx, IntPtr cr, double x, double y, double w, double h);

        [DllImport(Lib)]
        public static extern void gtk_render_option(IntPtr ctx, IntPtr cr, double x, double y, double w, double h);

        [DllImport(Lib)]
        public static extern void gtk_render_arrow(IntPtr ctx, IntPtr cr, double angle, double x, double y, double size);

        [DllImport(Lib)]
        public static extern IntPtr gtk_settings_get_default();

        [DllImport(Lib)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool gtk_icon_size_lookup(int size, out int width, out int height);
    }

    static class GObjectNative
    {
        const string Lib = "libgobject-2.0.so.0";

        [DllImport(Lib)]
        public static extern void g_object_unref(IntPtr obj);

        [DllImport(Lib)]
        public static extern void g_object_get_property(IntPtr obj,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string name, IntPtr value);

        [DllImport(Lib)]
        public static extern IntPtr g_value_init(IntPtr value, UIntPtr type);

        [DllImport(Lib)]
        public static extern void g_value_unset(IntPtr value);

        [DllImport(Lib)]
        public static extern int g_value_get_int(IntPtr value);

        [DllImport(Lib)]
        public static extern IntPtr g_value_get_string(IntPtr value);
    }

    static class CairoNative
    {
        const string Lib = "libcairo.so.2";

        [DllImport(Lib)]
        public static extern IntPtr cairo_image_surface_create(int format, int width, int height);

        [DllImport(Lib)]
        public static extern IntPtr cairo_create(IntPtr surface);

        [DllImport(Lib)]
        public static extern void cairo_destroy(IntPtr cr);

        [DllImport(Lib)]
        public static extern void cairo_surface_destroy(IntPtr surface);

        [DllImport(Lib)]
        public static extern void cairo_surface_flush(IntPtr surface);

        [DllImport(Lib)]
        public static extern IntPtr cairo_image_surface_get_data(IntPtr surface);

        [DllImport(Lib)]
        public static extern int cairo_image_surface_get_stride(IntPtr surface);

        [DllImport(Lib)]
        public static extern void cairo_scale(IntPtr cr, double sx, double sy);
    }

    #endregion
}
