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

// SO FAR COVERED : Button, CheckBox, RadioButton, TextBox, ProgressBar, ScrollBar, ComboBox (+ComboBoxItem), TabControl (top placement only), Slider, Menu, MenuItem, ContextMenu, Separator
// Everything else falls through to SimpleTheme, not PIK la...
// TODO(omega, patrick, hubaxe): Finish all the controls.
// TODO(FOR OMEGA USING " ."): STOP COPYING ME LA PTN - SK

// To add a control, you must add a NativePartKind, map it in Describe()/State(), and then finally add a ControlTheme in BuildXaml().

// TODO(omega): After this is done, make it a library instead of bundling the code with Skymu, it's more sensible...

using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Globalization;
using System.Diagnostics;
using Avalonia.Threading;
using System.Security;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Themes.Simple;
using Avalonia.VisualTree;

namespace Skymu.AvaloniaTools
{
    public enum NativePartKind
    {
        PushButton,
        CheckBox,
        RadioButton,
        EditBorder,
        ProgressTrack,
        ProgressFill,
        ScrollArrowUp,
        ScrollArrowDown,
        ScrollArrowLeft,
        ScrollArrowRight,
        ScrollThumbV,
        ScrollThumbH,
        ScrollTrackLowerV,
        ScrollTrackUpperV,
        ScrollTrackLowerH,
        ScrollTrackUpperH,
        ComboBorder,
        ComboReadOnly,
        ComboDropButton,
        TabItem,
        TabPane,
        SliderTrackH,
        SliderTrackV,
        SliderThumbH,
        SliderThumbV,
        MenuBarBackground,
        MenuBarItem,
        MenuPopupBackground,
        MenuPopupBorders,
        MenuPopupGutter,
        MenuPopupItem,
        MenuPopupSeparator,
        MenuSubmenuArrow,
        MenuCheck,
    }

    [Flags]
    public enum NativePartFlags
    {
        None = 0,
        Disabled = 1,
        Pressed = 2,
        Hot = 4,
        Focus = 8,
        FocusVisible = 16,
        Checked = 32,
        Indeterminate = 64,
        Selected = 128,
        Open = 256,
        DropDownOpen = 512,
    }

    public class NativeThemeMetrics
    {
        public string ButtonText = "", WindowText = "", Window = "";
        public string GrayText = "", Highlight = "", HighlightText = "";
        public string Frame = "", Highlight3D = "", MenuText = "";
        public int VScrollWidth, VScrollArrowHeight, HScrollHeight, HScrollArrowWidth;
        public int VThumbMin, HThumbMin;
        public Size SliderThumbH, SliderThumbV;
        public string MenuFontFamily = "";
        public double MenuFontSize;
        public bool MenuFontBold;
        public MenuMetrics Menu = new MenuMetrics();
    }

    public interface INativeThemeBackend
    {
        bool IsSupported { get; }
        NativeThemeMetrics GetMetrics();
        int ResolveState(NativePartKind kind, NativePartFlags flags);
        WriteableBitmap? Render(NativePartKind kind, bool vertical, int state, int w, int h, uint dpi);
        Size PartSize(NativePartKind kind, bool vertical, int state, uint dpi);
        double TransitionMs(NativePartKind kind, bool vertical, int from, int to, uint dpi);
        void Clear();
    }

    public static class NativeTheme
    {
        record struct Key(NativePartKind Kind, bool Vertical, int State, int W, int H, uint Dpi);

        sealed class BitmapEntry
        {
            public WriteableBitmap? Bitmap;
            public long Bytes;
            public LinkedListNode<Key> Node;
        }

        const long MaxBitmapCacheBytes = 64L * 1024 * 1024;

        static readonly Dictionary<Key, BitmapEntry> _bitmaps = new();
        static readonly LinkedList<Key> _bitmapOrder = new();
        static long _bitmapBytes;
        static readonly object _lock = new();
        static INativeThemeBackend? _backend;
        static bool _backendResolved;

        /// <summary>Raised after Invalidate() , ThemePart controls will repaint themselves.</summary>
        public static event Action? Changed;

        internal static INativeThemeBackend? Backend
        {
            get
            {
                if (!_backendResolved)
                {
                    _backend = CreateBackend();
                    _backendResolved = true;
                }
                return _backend;
            }
        }

        static INativeThemeBackend? CreateBackend()
        {
            if (OperatingSystem.IsWindows()) return new Win32ThemeBackend();
            if (OperatingSystem.IsLinux()) return new GtkThemeBackend();
            if (OperatingSystem.IsMacOS()) return new MacOSThemeBackend();
            return null;
        }

        public static bool IsSupported => Backend?.IsSupported ?? false;

        /// <summary>Call it when the Windows visual style or DPI settings change.</summary>
        public static void Invalidate()
        {
            lock (_lock)
            {
                _bitmaps.Clear();
                _bitmapOrder.Clear();
                _bitmapBytes = 0;
                Backend?.Clear();
            }
            Changed?.Invoke();
        }

        internal static WriteableBitmap? GetPartBitmap(NativePartKind kind, bool vertical, int state, int w, int h, uint dpi)
        {
            var key = new Key(kind, vertical, state, w, h, dpi);
            lock (_lock)
            {
                if (_bitmaps.TryGetValue(key, out var cached))
                {
                    _bitmapOrder.Remove(cached.Node);
                    _bitmapOrder.AddLast(cached.Node);
                    return cached.Bitmap;
                }

                var bmp = Backend?.Render(kind, vertical, state, w, h, dpi);
                if (bmp == null)
                    return null;

                long bytes = (long)w * h * 4;
                var node = _bitmapOrder.AddLast(key);
                _bitmaps[key] = new BitmapEntry { Bitmap = bmp, Bytes = bytes, Node = node };
                _bitmapBytes += bytes;

                while ((_bitmapOrder.Count > 512 || _bitmapBytes > MaxBitmapCacheBytes) && _bitmapOrder.Count > 0)
                {
                    Key oldest = _bitmapOrder.First.Value;
                    _bitmapOrder.RemoveFirst();
                    if (_bitmaps.TryGetValue(oldest, out var removed))
                    {
                        _bitmapBytes -= removed.Bytes;
                        _bitmaps.Remove(oldest);
                    }
                }

                return bmp;
            }
        }

        /// <summary>Returns the finally theme, and then the SimpleTheme is included underneath for uncovered controls.</summary>
        public static IStyle Generate()
        {
            var styles = new Styles();
            styles.Add(new SimpleTheme());
            if (!IsSupported)
                return styles;

            styles.Add(AvaloniaRuntimeXamlLoader.Parse<Styles>(
                BuildXaml(Backend!.GetMetrics()), typeof(NativeTheme).Assembly));
            return styles;
        }

        #region AXAML

        static string N(int v) => v.ToString(CultureInfo.InvariantCulture);
        static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        static string Th(Thickness t) => N(t.Left) + "," + N(t.Top) + "," + N(t.Right) + "," + N(t.Bottom);

        static string Part(string name, string kind, string attrs = "") =>
            "<RepeatButton Name=\"" + name + "\" Focusable=\"False\" MinWidth=\"0\" MinHeight=\"0\" Padding=\"0\" " + attrs + ">" +
            "<RepeatButton.Template><ControlTemplate><n:ThemePart Kind=\"" + kind + "\"/></ControlTemplate></RepeatButton.Template>" +
            "</RepeatButton>";

        static string BuildXaml(NativeThemeMetrics metrics)
        {
            string asm = typeof(NativeTheme).Assembly.GetName().Name!;
            string btnText = metrics.ButtonText, windowText = metrics.WindowText, window = metrics.Window;
            string gray = metrics.GrayText, highlight = metrics.Highlight, highlightText = metrics.HighlightText;

            int vW = metrics.VScrollWidth;
            int vArrowH = metrics.VScrollArrowHeight;
            int hH = metrics.HScrollHeight;
            int hArrowW = metrics.HScrollArrowWidth;
            int vThumbMin = metrics.VThumbMin;
            int hThumbMin = metrics.HThumbMin;
            string frame = metrics.Frame;
            int comboBtnW = vW;             // dropdown button is as wide as a scrollbar
            var sliderThumbH = metrics.SliderThumbH;
            var sliderThumbV = metrics.SliderThumbV;
            string highlight3d = metrics.Highlight3D;
            string menuText = metrics.MenuText;
            string menuFont = SecurityElement.Escape(metrics.MenuFontFamily);
            string menuFontSize = N(metrics.MenuFontSize);
            string menuFontWeight = metrics.MenuFontBold ? "Bold" : "Normal";
            MenuMetrics mm = metrics.Menu;
            NativeMenuConverters.Current = mm;
            System.Diagnostics.Debug.WriteLine(mm.Report);
            double menuBarH = mm.BarHeight;
            double gutterW = mm.GutterWidth;   // icon/check column width in popup menus
            string popupPad = Th(mm.PopupPadding);
            string barPadding = N(mm.BarItemPadding.Left) + ",0," + N(mm.BarItemPadding.Right) + ",0";

            return @"<Styles xmlns=""https://github.com/avaloniaui""
        xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""
        xmlns:n=""clr-namespace:Skymu.AvaloniaTools;assembly=" + (asm) + @""">
  <Styles.Resources>
    <ResourceDictionary>

      <!-- ===================== Button ===================== -->
      <ControlTheme x:Key=""{x:Type Button}"" TargetType=""Button"">
        <Setter Property=""Foreground"" Value=""" + (btnText) + @"""/>
        <Setter Property=""Background"" Value=""Transparent""/>
        <Setter Property=""Padding"" Value=""8,2""/>
        <Setter Property=""MinWidth"" Value=""77""/>
        <Setter Property=""MinHeight"" Value=""25""/>
        <Setter Property=""HorizontalContentAlignment"" Value=""Center""/>
        <Setter Property=""VerticalContentAlignment"" Value=""Center""/>
        <Setter Property=""Template"">
          <ControlTemplate>
            <Panel>
              <n:ThemePart Kind=""PushButton""/>
              <ContentPresenter Name=""PART_ContentPresenter""
                                Content=""{TemplateBinding Content}""
                                ContentTemplate=""{TemplateBinding ContentTemplate}""
                                Foreground=""{TemplateBinding Foreground}""
                                Padding=""{TemplateBinding Padding}""
                                HorizontalContentAlignment=""{TemplateBinding HorizontalContentAlignment}""
                                VerticalContentAlignment=""{TemplateBinding VerticalContentAlignment}""
                                RecognizesAccessKey=""True""/>
            </Panel>
          </ControlTemplate>
        </Setter>
        <Style Selector=""^:disabled"">
          <Setter Property=""Foreground"" Value=""" + (gray) + @"""/>
        </Style>
      </ControlTheme>

      <!-- ===================== CheckBox ===================== -->
      <ControlTheme x:Key=""{x:Type CheckBox}"" TargetType=""CheckBox"">
        <Setter Property=""Foreground"" Value=""" + (btnText) + @"""/>
        <Setter Property=""Background"" Value=""Transparent""/>
        <Setter Property=""Padding"" Value=""4,0,0,0""/>
        <Setter Property=""HorizontalContentAlignment"" Value=""Left""/>
        <Setter Property=""VerticalContentAlignment"" Value=""Center""/>
        <Setter Property=""Template"">
          <ControlTemplate>
            <Border Background=""{TemplateBinding Background}"">
              <Grid ColumnDefinitions=""Auto,*"">
                <n:ThemePart Kind=""CheckBox"" HorizontalAlignment=""Left"" VerticalAlignment=""Center""/>
                <ContentPresenter Name=""PART_ContentPresenter"" Grid.Column=""1""
                                  Content=""{TemplateBinding Content}""
                                  ContentTemplate=""{TemplateBinding ContentTemplate}""
                                  Foreground=""{TemplateBinding Foreground}""
                                  Padding=""{TemplateBinding Padding}""
                                  HorizontalContentAlignment=""{TemplateBinding HorizontalContentAlignment}""
                                  VerticalContentAlignment=""{TemplateBinding VerticalContentAlignment}""
                                  VerticalAlignment=""Center""
                                  RecognizesAccessKey=""True""/>
              </Grid>
            </Border>
          </ControlTemplate>
        </Setter>
        <Style Selector=""^:disabled"">
          <Setter Property=""Foreground"" Value=""" + (gray) + @"""/>
        </Style>
      </ControlTheme>

      <!-- ===================== RadioButton ===================== -->
      <ControlTheme x:Key=""{x:Type RadioButton}"" TargetType=""RadioButton"">
        <Setter Property=""Foreground"" Value=""" + (btnText) + @"""/>
        <Setter Property=""Background"" Value=""Transparent""/>
        <Setter Property=""Padding"" Value=""4,0,0,0""/>
        <Setter Property=""HorizontalContentAlignment"" Value=""Left""/>
        <Setter Property=""VerticalContentAlignment"" Value=""Center""/>
        <Setter Property=""Template"">
          <ControlTemplate>
            <Border Background=""{TemplateBinding Background}"">
              <Grid ColumnDefinitions=""Auto,*"">
                <n:ThemePart Kind=""RadioButton"" HorizontalAlignment=""Left"" VerticalAlignment=""Center""/>
                <ContentPresenter Name=""PART_ContentPresenter"" Grid.Column=""1""
                                  Content=""{TemplateBinding Content}""
                                  ContentTemplate=""{TemplateBinding ContentTemplate}""
                                  Foreground=""{TemplateBinding Foreground}""
                                  Padding=""{TemplateBinding Padding}""
                                  HorizontalContentAlignment=""{TemplateBinding HorizontalContentAlignment}""
                                  VerticalContentAlignment=""{TemplateBinding VerticalContentAlignment}""
                                  VerticalAlignment=""Center""
                                  RecognizesAccessKey=""True""/>
              </Grid>
            </Border>
          </ControlTemplate>
        </Setter>
        <Style Selector=""^:disabled"">
          <Setter Property=""Foreground"" Value=""" + (gray) + @"""/>
        </Style>
      </ControlTheme>

      <!-- ===================== TextBox ===================== -->
      <ControlTheme x:Key=""{x:Type TextBox}"" TargetType=""TextBox"">
        <Setter Property=""Foreground"" Value=""" + (windowText) + @"""/>
        <Setter Property=""Background"" Value=""" + (window) + @"""/>
        <Setter Property=""CaretBrush"" Value=""" + (windowText) + @"""/>
        <Setter Property=""SelectionBrush"" Value=""" + (highlight) + @"""/>
        <Setter Property=""SelectionForegroundBrush"" Value=""" + (highlightText) + @"""/>
        <Setter Property=""Padding"" Value=""1,1""/>
        <Setter Property=""MinHeight"" Value=""21""/>
        <Setter Property=""Cursor"" Value=""IBeam""/>
        <Setter Property=""Template"">
          <ControlTemplate>
            <Panel>
              <Border Background=""{TemplateBinding Background}""/>
              <n:ThemePart Kind=""EditBorder""/>
              <Grid Margin=""2"">
                <ScrollViewer Name=""PART_ScrollViewer""
                              HorizontalScrollBarVisibility=""{TemplateBinding (ScrollViewer.HorizontalScrollBarVisibility)}""
                              VerticalScrollBarVisibility=""{TemplateBinding (ScrollViewer.VerticalScrollBarVisibility)}"">
                  <Panel Margin=""{TemplateBinding Padding}"">
                    <TextBlock Name=""PART_Watermark"" Opacity=""0.5""
                               Text=""{TemplateBinding Watermark}""
                               TextAlignment=""{TemplateBinding TextAlignment}""
                               TextWrapping=""{TemplateBinding TextWrapping}""
                               IsVisible=""{TemplateBinding Text, Converter={x:Static StringConverters.IsNullOrEmpty}}""
                               HorizontalAlignment=""Left"" VerticalAlignment=""Center""/>
                    <TextPresenter Name=""PART_TextPresenter""
                                   Text=""{TemplateBinding Text, Mode=TwoWay}""
                                   CaretIndex=""{TemplateBinding CaretIndex}""
                                   SelectionStart=""{TemplateBinding SelectionStart}""
                                   SelectionEnd=""{TemplateBinding SelectionEnd}""
                                   TextAlignment=""{TemplateBinding TextAlignment}""
                                   TextWrapping=""{TemplateBinding TextWrapping}""
                                   PasswordChar=""{TemplateBinding PasswordChar}""
                                   RevealPassword=""{TemplateBinding RevealPassword}""
                                   SelectionBrush=""{TemplateBinding SelectionBrush}""
                                   SelectionForegroundBrush=""{TemplateBinding SelectionForegroundBrush}""
                                   CaretBrush=""{TemplateBinding CaretBrush}""
                                   VerticalAlignment=""Center""/>
                  </Panel>
                </ScrollViewer>
              </Grid>
            </Panel>
          </ControlTemplate>
        </Setter>
        <Style Selector=""^:disabled"">
          <Setter Property=""Foreground"" Value=""" + (gray) + @"""/>
        </Style>
      </ControlTheme>

      <!-- ===================== ProgressBar ===================== -->
      <ControlTheme x:Key=""{x:Type ProgressBar}"" TargetType=""ProgressBar"">
        <Setter Property=""Background"" Value=""Transparent""/>
        <Setter Property=""Template"">
          <ControlTemplate>
            <Panel>
              <n:ThemePart Kind=""ProgressTrack""/>
              <Border Name=""PART_Indicator"">
                <n:ThemePart Kind=""ProgressFill""/>
              </Border>
            </Panel>
          </ControlTemplate>
        </Setter>
        <Style Selector=""^:horizontal"">
          <Setter Property=""MinHeight"" Value=""15""/>
          <Setter Property=""Height"" Value=""15""/>
        </Style>
        <Style Selector=""^:vertical"">
          <Setter Property=""MinWidth"" Value=""15""/>
          <Setter Property=""Width"" Value=""15""/>
        </Style>
        <Style Selector=""^:horizontal /template/ Border#PART_Indicator"">
          <Setter Property=""HorizontalAlignment"" Value=""Left""/>
          <Setter Property=""VerticalAlignment"" Value=""Stretch""/>
        </Style>
        <Style Selector=""^:vertical /template/ Border#PART_Indicator"">
          <Setter Property=""HorizontalAlignment"" Value=""Stretch""/>
          <Setter Property=""VerticalAlignment"" Value=""Bottom""/>
        </Style>
      </ControlTheme>

      <!-- ===================== ScrollBar ===================== -->
      <ControlTheme x:Key=""{x:Type ScrollBar}"" TargetType=""ScrollBar"">
        <Setter Property=""Cursor"" Value=""Arrow""/>
        <Style Selector=""^:vertical"">
          <Setter Property=""Width"" Value=""" + (N(vW)) + @"""/>
          <Setter Property=""MinWidth"" Value=""" + (N(vW)) + @"""/>
          <Setter Property=""Template"">
            <ControlTemplate>
              <Grid RowDefinitions=""Auto,*,Auto"">
                " + (Part("PART_LineUpButton", "ScrollArrowUp", $"Grid.Row=\"0\" Height=\"{N(vArrowH)}\"")) + @"
                <Track Name=""PART_Track"" Grid.Row=""1"" IsDirectionReversed=""True""
                       Minimum=""{TemplateBinding Minimum}"" Maximum=""{TemplateBinding Maximum}""
                       Value=""{TemplateBinding Value, Mode=TwoWay}""
                       ViewportSize=""{TemplateBinding ViewportSize}""
                       Orientation=""{TemplateBinding Orientation}"">
                  <Track.DecreaseButton>
                    " + (Part("PART_PageUpButton", "ScrollTrackLowerV")) + @"
                  </Track.DecreaseButton>
                  <Track.IncreaseButton>
                    " + (Part("PART_PageDownButton", "ScrollTrackUpperV")) + @"
                  </Track.IncreaseButton>
                  <Thumb Name=""thumb"" MinHeight=""" + (N(vThumbMin)) + @""">
                    <Thumb.Template>
                      <ControlTemplate><n:ThemePart Kind=""ScrollThumbV""/></ControlTemplate>
                    </Thumb.Template>
                  </Thumb>
                </Track>
                " + (Part("PART_LineDownButton", "ScrollArrowDown", $"Grid.Row=\"2\" Height=\"{N(vArrowH)}\"")) + @"
              </Grid>
            </ControlTemplate>
          </Setter>
        </Style>
        <Style Selector=""^:horizontal"">
          <Setter Property=""Height"" Value=""" + (N(hH)) + @"""/>
          <Setter Property=""MinHeight"" Value=""" + (N(hH)) + @"""/>
          <Setter Property=""Template"">
            <ControlTemplate>
              <Grid ColumnDefinitions=""Auto,*,Auto"">
                " + (Part("PART_LineLeftButton", "ScrollArrowLeft", $"Grid.Column=\"0\" Width=\"{N(hArrowW)}\"")) + @"
                <Track Name=""PART_Track"" Grid.Column=""1""
                       Minimum=""{TemplateBinding Minimum}"" Maximum=""{TemplateBinding Maximum}""
                       Value=""{TemplateBinding Value, Mode=TwoWay}""
                       ViewportSize=""{TemplateBinding ViewportSize}""
                       Orientation=""{TemplateBinding Orientation}"">
                  <Track.DecreaseButton>
                    " + (Part("PART_PageLeftButton", "ScrollTrackLowerH")) + @"
                  </Track.DecreaseButton>
                  <Track.IncreaseButton>
                    " + (Part("PART_PageRightButton", "ScrollTrackUpperH")) + @"
                  </Track.IncreaseButton>
                  <Thumb Name=""thumb"" MinWidth=""" + (N(hThumbMin)) + @""">
                    <Thumb.Template>
                      <ControlTemplate><n:ThemePart Kind=""ScrollThumbH""/></ControlTemplate>
                    </Thumb.Template>
                  </Thumb>
                </Track>
                " + (Part("PART_LineRightButton", "ScrollArrowRight", $"Grid.Column=\"2\" Width=\"{N(hArrowW)}\"")) + @"
              </Grid>
            </ControlTemplate>
          </Setter>
        </Style>
      </ControlTheme>

      <!-- ===================== ComboBox ===================== -->
      <ControlTheme x:Key=""{x:Type ComboBox}"" TargetType=""ComboBox"">
        <Setter Property=""Foreground"" Value=""" + (windowText) + @"""/>
        <Setter Property=""Background"" Value=""" + (window) + @"""/>
        <Setter Property=""Padding"" Value=""4,1,0,1""/>
        <Setter Property=""MinHeight"" Value=""21""/>
        <Setter Property=""MaxDropDownHeight"" Value=""200""/>
        <Setter Property=""HorizontalContentAlignment"" Value=""Left""/>
        <Setter Property=""VerticalContentAlignment"" Value=""Center""/>
        <Setter Property=""ItemsPanel"">
          <ItemsPanelTemplate><VirtualizingStackPanel/></ItemsPanelTemplate>
        </Setter>
        <Setter Property=""Template"">
          <ControlTemplate>
            <Panel>
              <n:ThemePart Kind=""ComboReadOnly""/>
              <Grid ColumnDefinitions=""*,Auto"">
                <ContentControl Grid.Column=""0""
                                Content=""{TemplateBinding SelectionBoxItem}""
                                ContentTemplate=""{TemplateBinding ItemTemplate}""
                                Foreground=""{TemplateBinding Foreground}""
                                Margin=""{TemplateBinding Padding}""
                                HorizontalAlignment=""{TemplateBinding HorizontalContentAlignment}""
                                VerticalAlignment=""{TemplateBinding VerticalContentAlignment}""/>
                <n:ThemePart Grid.Column=""1"" Kind=""ComboDropButton"" Width=""" + (N(comboBtnW)) + @"""/>
              </Grid>
              <Popup Name=""PART_Popup""
                     IsOpen=""{TemplateBinding IsDropDownOpen, Mode=TwoWay}""
                     MinWidth=""{Binding Bounds.Width, RelativeSource={RelativeSource TemplatedParent}}""
                     MaxHeight=""{TemplateBinding MaxDropDownHeight}""
                     IsLightDismissEnabled=""True"">
                <Border Background=""" + (window) + @""" BorderBrush=""" + (frame) + @""" BorderThickness=""1"">
                  <ScrollViewer HorizontalScrollBarVisibility=""Disabled"">
                    <ItemsPresenter Name=""PART_ItemsPresenter"" ItemsPanel=""{TemplateBinding ItemsPanel}""/>
                  </ScrollViewer>
                </Border>
              </Popup>
            </Panel>
          </ControlTemplate>
        </Setter>
        <Style Selector=""^:disabled"">
          <Setter Property=""Foreground"" Value=""" + (gray) + @"""/>
        </Style>
      </ControlTheme>

      <ControlTheme x:Key=""{x:Type ComboBoxItem}"" TargetType=""ComboBoxItem"">
        <Setter Property=""Foreground"" Value=""" + (windowText) + @"""/>
        <Setter Property=""Background"" Value=""Transparent""/>
        <Setter Property=""Padding"" Value=""3,2""/>
        <Setter Property=""HorizontalContentAlignment"" Value=""Stretch""/>
        <Setter Property=""Template"">
          <ControlTemplate>
            <ContentPresenter Name=""PART_ContentPresenter""
                              Background=""{TemplateBinding Background}""
                              Foreground=""{TemplateBinding Foreground}""
                              Content=""{TemplateBinding Content}""
                              ContentTemplate=""{TemplateBinding ContentTemplate}""
                              Padding=""{TemplateBinding Padding}""
                              HorizontalContentAlignment=""{TemplateBinding HorizontalContentAlignment}""
                              VerticalContentAlignment=""{TemplateBinding VerticalContentAlignment}""/>
          </ControlTemplate>
        </Setter>
        <Style Selector=""^:pointerover /template/ ContentPresenter#PART_ContentPresenter"">
          <Setter Property=""Background"" Value=""" + (highlight) + @"""/>
          <Setter Property=""Foreground"" Value=""" + (highlightText) + @"""/>
        </Style>
        <Style Selector=""^:selected /template/ ContentPresenter#PART_ContentPresenter"">
          <Setter Property=""Background"" Value=""" + (highlight) + @"""/>
          <Setter Property=""Foreground"" Value=""" + (highlightText) + @"""/>
        </Style>
        <Style Selector=""^:disabled"">
          <Setter Property=""Foreground"" Value=""" + (gray) + @"""/>
        </Style>
      </ControlTheme>

      <!-- ===================== TabControl (top placement only) ===================== -->
      <ControlTheme x:Key=""{x:Type TabControl}"" TargetType=""TabControl"">
        <Setter Property=""Background"" Value=""Transparent""/>
        <Setter Property=""Padding"" Value=""6""/>
        <Setter Property=""ItemsPanel"">
          <ItemsPanelTemplate><WrapPanel/></ItemsPanelTemplate>
        </Setter>
        <Setter Property=""Template"">
          <ControlTemplate>
            <Grid RowDefinitions=""Auto,*"">
              <Panel Grid.Row=""1"">
                <n:ThemePart Kind=""TabPane""/>
                <ContentPresenter Name=""PART_SelectedContentHost""
                                  Margin=""{TemplateBinding Padding}""
                                  Content=""{TemplateBinding SelectedContent}""
                                  ContentTemplate=""{TemplateBinding SelectedContentTemplate}""/>
              </Panel>
              <ItemsPresenter Name=""PART_ItemsPresenter"" Grid.Row=""0"" Margin=""0,0,0,-2""
                              ItemsPanel=""{TemplateBinding ItemsPanel}""/>
            </Grid>
          </ControlTemplate>
        </Setter>
      </ControlTheme>

      <ControlTheme x:Key=""{x:Type TabItem}"" TargetType=""TabItem"">
        <Setter Property=""Foreground"" Value=""" + (btnText) + @"""/>
        <Setter Property=""Padding"" Value=""6,0""/>
        <Setter Property=""MinHeight"" Value=""19""/>
        <Setter Property=""Margin"" Value=""0,2,0,0""/>
        <Setter Property=""Template"">
          <ControlTemplate>
            <Panel>
              <n:ThemePart Kind=""TabItem""/>
              <ContentPresenter Name=""PART_ContentPresenter""
                                Content=""{TemplateBinding Header}""
                                ContentTemplate=""{TemplateBinding HeaderTemplate}""
                                Foreground=""{TemplateBinding Foreground}""
                                Padding=""{TemplateBinding Padding}""
                                HorizontalAlignment=""Center"" VerticalAlignment=""Center""
                                RecognizesAccessKey=""True""/>
            </Panel>
          </ControlTemplate>
        </Setter>
        <Style Selector=""^:selected"">
          <Setter Property=""Margin"" Value=""0""/>
          <Setter Property=""MinHeight"" Value=""21""/>
        </Style>
        <Style Selector=""^:disabled"">
          <Setter Property=""Foreground"" Value=""" + (gray) + @"""/>
        </Style>
      </ControlTheme>

      <!-- ===================== Slider ===================== -->
      <ControlTheme x:Key=""{x:Type Slider}"" TargetType=""Slider"">
        <Setter Property=""Background"" Value=""Transparent""/>
        <Style Selector=""^:horizontal"">
          <Setter Property=""MinHeight"" Value=""" + (N((int)Math.Round(sliderThumbH.Height))) + @"""/>
          <Setter Property=""Template"">
            <ControlTemplate>
              <Panel Background=""Transparent"">
                <n:ThemePart Kind=""SliderTrackH"" Height=""4"" VerticalAlignment=""Center""/>
                <Track Name=""PART_Track"" Orientation=""Horizontal""
                       IsDirectionReversed=""{TemplateBinding IsDirectionReversed}""
                       Minimum=""{TemplateBinding Minimum}"" Maximum=""{TemplateBinding Maximum}""
                       Value=""{TemplateBinding Value, Mode=TwoWay}"">
                  <Track.DecreaseButton>
                    <RepeatButton Name=""PART_DecreaseButton"" Focusable=""False"">
                      <RepeatButton.Template><ControlTemplate><Border Background=""Transparent""/></ControlTemplate></RepeatButton.Template>
                    </RepeatButton>
                  </Track.DecreaseButton>
                  <Track.IncreaseButton>
                    <RepeatButton Name=""PART_IncreaseButton"" Focusable=""False"">
                      <RepeatButton.Template><ControlTemplate><Border Background=""Transparent""/></ControlTemplate></RepeatButton.Template>
                    </RepeatButton>
                  </Track.IncreaseButton>
                  <Thumb Name=""thumb"" Width=""" + (N((int)Math.Round(sliderThumbH.Width))) + @""" Height=""" + (N((int)Math.Round(sliderThumbH.Height))) + @""">
                    <Thumb.Template>
                      <ControlTemplate><n:ThemePart Kind=""SliderThumbH""/></ControlTemplate>
                    </Thumb.Template>
                  </Thumb>
                </Track>
              </Panel>
            </ControlTemplate>
          </Setter>
        </Style>
        <Style Selector=""^:vertical"">
          <Setter Property=""MinWidth"" Value=""" + (N((int)Math.Round(sliderThumbV.Width))) + @"""/>
          <Setter Property=""Template"">
            <ControlTemplate>
              <Panel Background=""Transparent"">
                <n:ThemePart Kind=""SliderTrackV"" Width=""4"" HorizontalAlignment=""Center""/>
                <Track Name=""PART_Track"" Orientation=""Vertical""
                       IsDirectionReversed=""{TemplateBinding IsDirectionReversed}""
                       Minimum=""{TemplateBinding Minimum}"" Maximum=""{TemplateBinding Maximum}""
                       Value=""{TemplateBinding Value, Mode=TwoWay}"">
                  <Track.DecreaseButton>
                    <RepeatButton Name=""PART_DecreaseButton"" Focusable=""False"">
                      <RepeatButton.Template><ControlTemplate><Border Background=""Transparent""/></ControlTemplate></RepeatButton.Template>
                    </RepeatButton>
                  </Track.DecreaseButton>
                  <Track.IncreaseButton>
                    <RepeatButton Name=""PART_IncreaseButton"" Focusable=""False"">
                      <RepeatButton.Template><ControlTemplate><Border Background=""Transparent""/></ControlTemplate></RepeatButton.Template>
                    </RepeatButton>
                  </Track.IncreaseButton>
                  <Thumb Name=""thumb"" Width=""" + (N((int)Math.Round(sliderThumbV.Width))) + @""" Height=""" + (N((int)Math.Round(sliderThumbV.Height))) + @""">
                    <Thumb.Template>
                      <ControlTemplate><n:ThemePart Kind=""SliderThumbV""/></ControlTemplate>
                    </Thumb.Template>
                  </Thumb>
                </Track>
              </Panel>
            </ControlTemplate>
          </Setter>
        </Style>
      </ControlTheme>

      <!-- ===================== Menu (bar) ===================== -->
      <ControlTheme x:Key=""{x:Type Menu}"" TargetType=""Menu"">
        <Setter Property=""Foreground"" Value=""" + (menuText) + @"""/>
        <Setter Property=""FontFamily"" Value=""" + (menuFont) + @"""/>
        <Setter Property=""FontSize"" Value=""" + (menuFontSize) + @"""/>
        <Setter Property=""FontWeight"" Value=""" + (menuFontWeight) + @"""/>
        <Setter Property=""MinHeight"" Value=""" + (N(menuBarH)) + @"""/>
        <Setter Property=""ItemsPanel"">
          <ItemsPanelTemplate><StackPanel Orientation=""Horizontal""/></ItemsPanelTemplate>
        </Setter>
        <Setter Property=""Template"">
          <ControlTemplate>
            <Panel>
              <n:ThemePart Kind=""MenuBarBackground"" Margin=""0,0,0,1""/>
              <Border VerticalAlignment=""Bottom"" Height=""1"" Background=""" + (highlight3d) + @"""/>
              <ItemsPresenter Name=""PART_ItemsPresenter"" ItemsPanel=""{TemplateBinding ItemsPanel}""
                              Margin=""0,0,0,1""
                              KeyboardNavigation.TabNavigation=""Continue""/>
            </Panel>
          </ControlTemplate>
        </Setter>
      </ControlTheme>

      <!-- ===================== MenuItem (bar items and submenu items) ===================== -->
      <ControlTheme x:Key=""{x:Type MenuItem}"" TargetType=""MenuItem"">
        <Setter Property=""Foreground"" Value=""" + (menuText) + @"""/>
        <Setter Property=""FontFamily"" Value=""" + (menuFont) + @"""/>
        <Setter Property=""FontSize"" Value=""" + (menuFontSize) + @"""/>
        <Setter Property=""FontWeight"" Value=""" + (menuFontWeight) + @"""/>
        <Setter Property=""Background"" Value=""Transparent""/>
        <Setter Property=""Padding"" Value=""" + (barPadding) + @"""/>
        <Setter Property=""MinHeight"" Value=""0""/>
        <Setter Property=""ItemsPanel"">
          <ItemsPanelTemplate><StackPanel/></ItemsPanelTemplate>
        </Setter>
        <Setter Property=""Template"">
          <ControlTemplate>
            <Panel Name=""PART_LayoutRoot"" Background=""Transparent""
                   MinHeight=""{Binding RelativeSource={RelativeSource TemplatedParent}, Converter={x:Static n:NativeMenuConverters.ItemMinHeight}}"">
              <Panel Name=""PART_Bg"">
                <n:ThemePart Kind=""MenuBarItem""
                             IsVisible=""{Binding RelativeSource={RelativeSource TemplatedParent}, Converter={x:Static n:NativeMenuConverters.IsTopLevel}}""/>
                <n:ThemePart Kind=""MenuPopupItem""
                             IsVisible=""{Binding RelativeSource={RelativeSource TemplatedParent}, Converter={x:Static n:NativeMenuConverters.IsSubItem}}""/>
              </Panel>
              <Border Name=""PART_SeparatorHost"" IsVisible=""False"">
                <n:ThemePart Kind=""MenuPopupSeparator"" Height=""" + (N(mm.SeparatorHeight)) + @""" VerticalAlignment=""Center"" Margin=""" + (N(gutterW + mm.GutterLineWidth)) + @",0,0,0""/>
              </Border>
              <Grid Name=""PART_Content"">
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width=""Auto""/>
                  <ColumnDefinition Width=""*""/>
                  <ColumnDefinition Width=""Auto"" SharedSizeGroup=""NativeMenuGesture""/>
                  <ColumnDefinition Width=""Auto"" SharedSizeGroup=""NativeMenuArrow""/>
                </Grid.ColumnDefinitions>
                <Panel Grid.Column=""0"" Width=""" + (N(gutterW)) + @"""
                       IsVisible=""{Binding RelativeSource={RelativeSource TemplatedParent}, Converter={x:Static n:NativeMenuConverters.IsSubItem}}"">
                  <Border Name=""PART_CheckHost"" Width=""" + (N(mm.CheckBoxW)) + @""" Height=""" + (N(mm.CheckBoxH)) + @""" IsVisible=""False"">
                    <n:ThemePart Kind=""MenuCheck""/>
                  </Border>
                  <ContentControl Name=""PART_IconPresenter"" Content=""{TemplateBinding Icon}""
                                  Width=""" + (N(mm.IconSize)) + @""" Height=""" + (N(mm.IconSize)) + @""" HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
                </Panel>
                <ContentPresenter Name=""PART_HeaderPresenter"" Grid.Column=""1""
                                  Content=""{TemplateBinding Header}""
                                  ContentTemplate=""{TemplateBinding HeaderTemplate}""
                                  Foreground=""{TemplateBinding Foreground}""
                                  Margin=""{Binding RelativeSource={RelativeSource TemplatedParent}, Converter={x:Static n:NativeMenuConverters.HeaderMargin}}""
                                  RecognizesAccessKey=""True""
                                  HorizontalAlignment=""Left"" VerticalAlignment=""Center""/>
                <TextBlock Name=""PART_InputGestureText"" Grid.Column=""2""
                           Text=""{Binding InputGesture, RelativeSource={RelativeSource TemplatedParent}}""
                           Foreground=""{TemplateBinding Foreground}""
                           Margin=""" + (N(mm.AccelGap)) + @",0,0,0"" VerticalAlignment=""Center""
                           IsVisible=""{Binding RelativeSource={RelativeSource TemplatedParent}, Converter={x:Static n:NativeMenuConverters.HasGesture}}""/>
                <Panel Grid.Column=""3"" Width=""" + (N(mm.ArrowColumn)) + @"""
                       IsVisible=""{Binding RelativeSource={RelativeSource TemplatedParent}, Converter={x:Static n:NativeMenuConverters.IsSubItem}}"">
                  <n:ThemePart Kind=""MenuSubmenuArrow"" Width=""" + (N(mm.ArrowW)) + @""" Height=""" + (N(mm.ArrowH)) + @""" HorizontalAlignment=""Center"" VerticalAlignment=""Center""
                               IsVisible=""{Binding RelativeSource={RelativeSource TemplatedParent}, Converter={x:Static n:NativeMenuConverters.HasSubItems}}""/>
                </Panel>
              </Grid>
              <Popup Name=""PART_Popup""
                     IsLightDismissEnabled=""True""
                     IsOpen=""{TemplateBinding IsSubMenuOpen, Mode=TwoWay}""
                     Placement=""{Binding RelativeSource={RelativeSource TemplatedParent}, Converter={x:Static n:NativeMenuConverters.Placement}}""
                     OverlayInputPassThroughElement=""{Binding $parent[Menu]}"">
                <Panel MinWidth=""80"">
                  <n:ThemePart Kind=""MenuPopupBackground""/>
                  
                  <n:ThemePart Kind=""MenuPopupBorders""/>
                  <ScrollViewer Margin=""" + (popupPad) + @""">
                    <ItemsPresenter Name=""PART_ItemsPresenter"" ItemsPanel=""{TemplateBinding ItemsPanel}""
                                    Grid.IsSharedSizeScope=""True""/>
                  </ScrollViewer>
                                   <n:ThemePart Kind=""MenuPopupGutter"" IsHitTestVisible=""False"" Width=""" + (N(mm.GutterLineWidth)) + @""" HorizontalAlignment=""Left"" Margin=""" + (N(gutterW + mm.PopupPadding.Left)) + @",2,0,2""/>
                </Panel>
              </Popup>
            </Panel>
          </ControlTemplate>
        </Setter>
        <Style Selector=""^:checked /template/ Border#PART_CheckHost"">
          <Setter Property=""IsVisible"" Value=""True""/>
        </Style>
        <Style Selector=""^:separator"">
          <Setter Property=""MinHeight"" Value=""0""/>
          <Setter Property=""Height"" Value=""" + (N(mm.SeparatorHeight)) + @"""/>
          <Setter Property=""Focusable"" Value=""False""/>
          <Setter Property=""IsHitTestVisible"" Value=""False""/>
        </Style>
        <Style Selector=""^:separator /template/ Panel#PART_LayoutRoot"">
          <Setter Property=""MinHeight"" Value=""0""/>
        </Style>
        <Style Selector=""^:separator /template/ Panel#PART_Bg"">
          <Setter Property=""IsVisible"" Value=""False""/>
        </Style>
        <Style Selector=""^:separator /template/ Grid#PART_Content"">
          <Setter Property=""IsVisible"" Value=""False""/>
        </Style>
        <Style Selector=""^:separator /template/ Border#PART_SeparatorHost"">
          <Setter Property=""IsVisible"" Value=""True""/>
        </Style>
        <Style Selector=""^:disabled"">
          <Setter Property=""Foreground"" Value=""" + (gray) + @"""/>
        </Style>
      </ControlTheme>

      <!-- ===================== ContextMenu ===================== -->
      <ControlTheme x:Key=""{x:Type ContextMenu}"" TargetType=""ContextMenu"">
        <Setter Property=""Foreground"" Value=""" + (menuText) + @"""/>
        <Setter Property=""FontFamily"" Value=""" + (menuFont) + @"""/>
        <Setter Property=""FontSize"" Value=""" + (menuFontSize) + @"""/>
        <Setter Property=""FontWeight"" Value=""" + (menuFontWeight) + @"""/>
        <Setter Property=""ItemsPanel"">
          <ItemsPanelTemplate><StackPanel/></ItemsPanelTemplate>
        </Setter>
        <Setter Property=""Template"">
          <ControlTemplate>
            <Panel MinWidth=""80"">
              <n:ThemePart Kind=""MenuPopupBackground""/>
              
              <n:ThemePart Kind=""MenuPopupBorders""/>
              <ScrollViewer Margin=""" + (popupPad) + @""">
                <ItemsPresenter Name=""PART_ItemsPresenter"" ItemsPanel=""{TemplateBinding ItemsPanel}""
                                Grid.IsSharedSizeScope=""True"" KeyboardNavigation.TabNavigation=""Continue""/>
              </ScrollViewer>
                                <n:ThemePart Kind=""MenuPopupGutter"" IsHitTestVisible=""False"" Width=""" + (N(mm.GutterLineWidth)) + @""" HorizontalAlignment=""Left"" Margin=""" + (N(gutterW + mm.PopupPadding.Left)) + @",2,0,2""/>
            </Panel>
          </ControlTemplate>
        </Setter>
      </ControlTheme>

      <!-- ===================== Separator (menu look, used between menu items) ===================== -->
      <ControlTheme x:Key=""{x:Type Separator}"" TargetType=""Separator"">
        <Setter Property=""Height"" Value=""" + (N(mm.SeparatorHeight)) + @"""/>
        <Setter Property=""Focusable"" Value=""False""/>
        <Setter Property=""Template"">
          <ControlTemplate>
            <n:ThemePart Kind=""MenuPopupSeparator"" Margin=""" + (N(gutterW + mm.GutterLineWidth)) + @",0,0,0""/>
          </ControlTemplate>
        </Setter>
      </ControlTheme>

    </ResourceDictionary>
  </Styles.Resources>
</Styles>";
        }

        #endregion
    }

    #region Menu metrics

    public class MenuMetrics
    {
        // holders for the actual metrics
        public double GutterWidth, GutterLineWidth, TextBorder, ItemMinHeight;
        public double CheckBoxW, CheckBoxH, IconSize;
        public double ArrowW, ArrowH, ArrowColumn, SeparatorHeight;
        public double AccelGap = 20, BarHeight;
        public Thickness PopupPadding = new Thickness(2);
        public Thickness BarItemPadding = new Thickness(6, 0, 6, 0);
        public bool DropRight;
        public string Report = "";
    }

    public static class NativeMenuConverters
    {
        static bool Top(object? v) => v is MenuItem m && m.Parent is Menu;

        public static readonly IValueConverter IsTopLevel = new FuncValueConverter<object?, bool>(v => Top(v));
        public static readonly IValueConverter IsSubItem = new FuncValueConverter<object?, bool>(v => v is MenuItem && !Top(v));
        public static readonly IValueConverter HasSubItems = new FuncValueConverter<object?, bool>(v => v is MenuItem m && !Top(v) && m.ItemCount > 0);
        public static readonly IValueConverter HasGesture = new FuncValueConverter<object?, bool>(v => v is MenuItem m && !Top(v) && m.InputGesture != null);

        public static MenuMetrics Current = null;

        public static readonly IValueConverter HeaderMargin = new FuncValueConverter<object?, Thickness>(v =>
            v is MenuItem m && Top(v)
                ? new Thickness(m.Padding.Left, m.Padding.Top, m.Padding.Right, 1)
                : new Thickness(Current.TextBorder, 0, 0, 0));

        public static readonly IValueConverter ItemMinHeight = new FuncValueConverter<object?, double>(v =>
            Top(v) ? Current.BarHeight - 1 : Current.ItemMinHeight);

        // Israel text mode
        public static readonly IValueConverter Placement = new FuncValueConverter<object?, PlacementMode>(v =>
            Top(v) ? (Current.DropRight ? PlacementMode.BottomEdgeAlignedRight : PlacementMode.BottomEdgeAlignedLeft)
                   : PlacementMode.RightEdgeAlignedTop);
    }

    #endregion

    #region Rendering

    /// <summary>Paints one UxTheme part AND state follows the templated parent's pseudo-classes , very pik for code reusing .</summary>
    public class ThemePart : Control
    {
        public static readonly StyledProperty<NativePartKind> KindProperty =
            AvaloniaProperty.Register<ThemePart, NativePartKind>(nameof(Kind));

        public NativePartKind Kind
        {
            get => GetValue(KindProperty);
            set => SetValue(KindProperty, value);
        }

        static ThemePart()
        {
            AffectsRender<ThemePart>(KindProperty);
            AffectsMeasure<ThemePart>(KindProperty);
        }

        Control? _owner;

        int _target = -1;
        int _from = -1;
        bool _animating;
        long _animStart;
        double _animMs;
        DispatcherTimer? _timer;

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            _owner = TemplatedParent as Control;
            if (_owner != null)
                _owner.Classes.CollectionChanged += OnOwnerClasses;
            NativeTheme.Changed += OnThemeChanged;
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnDetachedFromVisualTree(e);
            if (_owner != null)
                _owner.Classes.CollectionChanged -= OnOwnerClasses;
            _owner = null;
            NativeTheme.Changed -= OnThemeChanged;
            StopAnimation();
            _target = -1;
        }

        void OnOwnerClasses(object? sender, NotifyCollectionChangedEventArgs e) => InvalidateVisual();

        void OnThemeChanged()
        {
            StopAnimation();
            _target = -1;
            InvalidateMeasure();
            InvalidateVisual();
        }

        bool Has(string pseudo) => _owner?.Classes.Contains(pseudo) ?? false;

        double Scale => TopLevel.GetTopLevel(this)?.RenderScaling ?? 1.0;
        uint Dpi => (uint)Math.Max(48, Math.Round(96.0 * Scale));

        NativePartFlags PartFlags()
        {
            var f = NativePartFlags.None;
            if (Has(":disabled")) f |= NativePartFlags.Disabled;
            if (Has(":pressed")) f |= NativePartFlags.Pressed;
            if (Has(":pointerover")) f |= NativePartFlags.Hot;
            if (Has(":focus")) f |= NativePartFlags.Focus;
            if (Has(":focus-visible")) f |= NativePartFlags.FocusVisible;
            if (Has(":checked")) f |= NativePartFlags.Checked;
            if (Has(":indeterminate")) f |= NativePartFlags.Indeterminate;
            if (Has(":selected")) f |= NativePartFlags.Selected;
            if (Has(":open")) f |= NativePartFlags.Open;
            if (Has(":dropdownopen")) f |= NativePartFlags.DropDownOpen;
            return f;
        }

        int State() => NativeTheme.Backend!.ResolveState(Kind, PartFlags());

        bool Vertical => Has(":vertical");

        protected override Size MeasureOverride(Size availableSize)
        {
            if (Kind is NativePartKind.CheckBox or NativePartKind.RadioButton)
            {
                var size = NativeTheme.Backend!.PartSize(Kind, Vertical, State(), Dpi);
                double scale = Scale;
                return new Size(size.Width / scale, size.Height / scale);
            }
            return default; // fills whatever the parent gives it . For glitches .
        }

        public override void Render(DrawingContext context)
        {
            double scale = Scale;
            int pw = (int)Math.Round(Bounds.Width * scale);
            int ph = (int)Math.Round(Bounds.Height * scale);
            if (pw <= 0 || ph <= 0)
                return;

            var dest = new Rect(0, 0, pw / scale, ph / scale);
            var src = new Rect(0, 0, pw, ph);
            context.DrawRectangle(Brushes.Transparent, null, dest);

            int cur = State();
            if (_target < 0) _target = cur;
            else if (cur != _target) StartTransition(cur);

            double t = Progress();
            if (_animating && t >= 1)
                StopAnimation();

            if (_animating)
            {
                var from = NativeTheme.GetPartBitmap(Kind, Vertical, _from, pw, ph, Dpi);
                var to = NativeTheme.GetPartBitmap(Kind, Vertical, _target, pw, ph, Dpi);

                if (from != null) context.DrawImage(from, src, dest);
                if (to != null)
                {
                    using (context.PushOpacity(t))
                        context.DrawImage(to, src, dest);
                }
                EnsureTimer();
            }
            else
            {
                var bmp = NativeTheme.GetPartBitmap(Kind, Vertical, _target, pw, ph, Dpi);
                if (bmp != null)
                    context.DrawImage(bmp, src, dest);
            }
        }

        void StartTransition(int to)
        {
            double ms = NativeTheme.Backend!.TransitionMs(Kind, Vertical, _target, to, Dpi);
            if (ms <= 0)
            {
                StopAnimation();
                _target = to;
                return;
            }

            double t = Progress();
            if (_animating && to == _from)
            {

                (_from, _target) = (_target, to);
                _animStart = Stopwatch.GetTimestamp() - (long)((1 - t) * ms * Stopwatch.Frequency / 1000.0);
            }
            else
            {

                _from = _target;
                _target = to;
                _animStart = Stopwatch.GetTimestamp();
            }
            _animMs = ms;
            _animating = true;
        }

        double Progress()
        {
            if (!_animating) return 1;
            double elapsed = (Stopwatch.GetTimestamp() - _animStart) * 1000.0 / Stopwatch.Frequency;
            return Math.Clamp(elapsed / _animMs, 0, 1);
        }

        void EnsureTimer()
        {
            _timer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render,
                                           (_, _) => InvalidateVisual());
            if (!_timer.IsEnabled)
                _timer.Start();
        }

        void StopAnimation()
        {
            _animating = false;
            _timer?.Stop();
        }
    }

    #endregion
}