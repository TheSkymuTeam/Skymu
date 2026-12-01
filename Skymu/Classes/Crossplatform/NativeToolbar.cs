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

// TODO, ULTRA IMPORTANT LA
// MOVE THIS INTO THE NEW NATIVE THEME SYSTEM OR NO MACOS & LINOOX FOR YAH
// THIS IS A BIT OUTDATED AND I DON'T THINK MR STEVE TRAVAIL IS GIVING MONEYOS USERS KERNEL32.DLL BILL GATES EDDITION

using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Skymu.Crossplatform
{
    /// <summary>Native Win32 toolbar in Avalonia. Windows only.</summary>
    public sealed class NativeToolbar : NativeControlHost
    {
        public event Action<int> ButtonClicked;

        // square
        private const int ButtonSize = 24;
        private const int BarHeight = 24;

        private readonly int[] _buttonIds;
        private int _checkedId;

        private IntPtr _container;
        private IntPtr _toolbar;
        private IntPtr _bgBrush;

        public NativeToolbar(IEnumerable<int> buttonIds)
        {
            _buttonIds = new List<int>(buttonIds).ToArray();
        }

        /// <summary>Check a button, uncheck the others in its group.</summary>
        public void CheckButton(int id)
        {
            _checkedId = id;
            if (_toolbar != IntPtr.Zero)
                SendMessageW(_toolbar, TB_CHECKBUTTON, (IntPtr)id, (IntPtr)1);
        }

        protected override IPlatformHandle CreateNativeControlCore(IPlatformHandle parent)
        {
            RegisterContainerClass();

            _container = CreateWindowExW(
                0, ContainerClass, "", WS_CHILD | WS_VISIBLE | WS_CLIPCHILDREN | WS_CLIPSIBLINGS,
                0, 0, 170, BarHeight, parent.Handle, IntPtr.Zero, GetModuleHandleW(null), IntPtr.Zero);
            if (_container == IntPtr.Zero)
                throw new InvalidOperationException("CreateWindowEx(toolbar container) failed: " + Marshal.GetLastWin32Error());

            Instances[_container] = this;
            _bgBrush = CreateSolidBrush(0x00FFFFFF); // white

            INITCOMMONCONTROLSEX icc = new INITCOMMONCONTROLSEX { dwSize = (uint)Marshal.SizeOf<INITCOMMONCONTROLSEX>(), dwICC = ICC_BAR_CLASSES };
            InitCommonControlsEx(ref icc);

            _toolbar = CreateWindowExW(
                0, "ToolbarWindow32", "",
                WS_CHILD | WS_VISIBLE | TBSTYLE_FLAT | TBSTYLE_TRANSPARENT | TBSTYLE_TOOLTIPS |
                CCS_NODIVIDER | CCS_NORESIZE | CCS_NOPARENTALIGN,
                0, 0, 170, BarHeight, _container, IntPtr.Zero, GetModuleHandleW(null), IntPtr.Zero);
            if (_toolbar == IntPtr.Zero)
                throw new InvalidOperationException("CreateWindowEx(toolbar) failed: " + Marshal.GetLastWin32Error());

            SendMessageW(_toolbar, TB_BUTTONSTRUCTSIZE, (IntPtr)Marshal.SizeOf<TBBUTTON>(), IntPtr.Zero);
            SendMessageW(_toolbar, TB_SETBUTTONSIZE, IntPtr.Zero, (IntPtr)((ButtonSize << 16) | ButtonSize));
            SendMessageW(_toolbar, TB_SETIMAGELIST, IntPtr.Zero, CreateStubImageList());
            AddButtons();

            if (_checkedId != 0)
                CheckButton(_checkedId);

            return new PlatformHandle(_container, "HWND");
        }

        protected override void DestroyNativeControlCore(IPlatformHandle control)
        {
            if (_container != IntPtr.Zero)
            {
                Instances.Remove(_container);
                DestroyWindow(_container);
            }
            if (_bgBrush != IntPtr.Zero)
                DeleteObject(_bgBrush);
            _container = IntPtr.Zero;
            _toolbar = IntPtr.Zero;
            _bgBrush = IntPtr.Zero;
        }

        // 16x16 stub images
        private IntPtr CreateStubImageList()
        {
            IntPtr himl = ImageList_Create(16, 16, ILC_COLOR32, _buttonIds.Length, 0);
            byte[] pixels = new byte[16 * 16 * 4];
            for (int i = 0; i < pixels.Length; i += 4)
            {
                pixels[i] = 0xE3;     // B
                pixels[i + 1] = 0xD6; // G
                pixels[i + 2] = 0xC9; // R
                pixels[i + 3] = 0xFF; // A
            }
            for (int i = 0; i < _buttonIds.Length; i++)
            {
                IntPtr bmp = CreateBitmap(16, 16, 1, 32, pixels);
                ImageList_Add(himl, bmp, IntPtr.Zero);
                DeleteObject(bmp);
            }
            return himl;
        }

        private void AddButtons()
        {
            int size = Marshal.SizeOf<TBBUTTON>();
            var items = new TBBUTTON[_buttonIds.Length];
            for (int i = 0; i < _buttonIds.Length; i++)
            {
                items[i] = new TBBUTTON
                {
                    iBitmap = i,
                    idCommand = _buttonIds[i],
                    fsState = TBSTATE_ENABLED,
                    fsStyle = (byte)(BTNS_CHECKGROUP | BTNS_NOPREFIX),
                    iString = IntPtr.Zero,
                };
            }

            IntPtr array = Marshal.AllocHGlobal(size * items.Length);
            try
            {
                for (int i = 0; i < items.Length; i++)
                    Marshal.StructureToPtr(items[i], IntPtr.Add(array, i * size), false);
                SendMessageW(_toolbar, TB_ADDBUTTONSW, (IntPtr)items.Length, array);
            }
            finally
            {
                Marshal.FreeHGlobal(array);
            }
        }

        private const string ContainerClass = "SkymuNativeToolbarContainer";
        private static readonly Dictionary<IntPtr, NativeToolbar> Instances = new Dictionary<IntPtr, NativeToolbar>();
        private static readonly WndProcDelegate WndProcCallback = ContainerWndProc;
        private static bool _classRegistered;

        private static void RegisterContainerClass()
        {
            if (_classRegistered)
                return;

            WNDCLASS wc = new WNDCLASS
            {
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(WndProcCallback),
                hInstance = GetModuleHandleW(null),
                hCursor = LoadCursorW(IntPtr.Zero, (IntPtr)32512), // IDC_ARROW
                lpszClassName = ContainerClass,
            };
            if (RegisterClassW(ref wc) == 0)
                throw new InvalidOperationException("RegisterClassW(toolbar container) failed: " + Marshal.GetLastWin32Error());

            _classRegistered = true;
        }

        private static IntPtr ContainerWndProc(IntPtr hWnd, uint msg, IntPtr wp, IntPtr lp)
        {
            if (Instances.TryGetValue(hWnd, out NativeToolbar self))
            {
                switch (msg)
                {
                    case WM_COMMAND:
                        // clicks come in as WM_COMMAND
                        int notify = (int)((wp.ToInt64() >> 16) & 0xFFFF);
                        if (notify == 0 && lp == self._toolbar)
                            self.ButtonClicked?.Invoke((int)(wp.ToInt64() & 0xFFFF));
                        return IntPtr.Zero;

                    case WM_SIZE:
                        // keep the width in sync
                        int width = (int)(lp.ToInt64() & 0xFFFF);
                        MoveWindow(self._toolbar, 0, 0, width, BarHeight, true);
                        return IntPtr.Zero;

                    case WM_ERASEBKGND:
                        // white so the transparent toolbar looks clean
                        if (GetClientRect(hWnd, out RECT rc))
                            FillRect(wp, ref rc, self._bgBrush);
                        return (IntPtr)1;
                }
            }
            return DefWindowProcW(hWnd, msg, wp, lp);
        }

        private static uint ToColorRef(Color c) => (uint)(c.R | (c.G << 8) | (c.B << 16));

        private const uint WS_CHILD = 0x40000000;
        private const uint WS_VISIBLE = 0x10000000;
        private const uint WS_CLIPCHILDREN = 0x02000000;
        private const uint WS_CLIPSIBLINGS = 0x04000000;

        private const uint TBSTYLE_FLAT = 0x0800;
        private const uint TBSTYLE_TRANSPARENT = 0x8000;
        private const uint TBSTYLE_TOOLTIPS = 0x0100;
        private const uint CCS_NODIVIDER = 0x0040;
        private const uint CCS_NORESIZE = 0x0004;
        private const uint CCS_NOPARENTALIGN = 0x0008;

        private const byte BTNS_CHECKGROUP = 0x06; // TBSTYLE_GROUP | BTNS_CHECK
        private const byte BTNS_SHOWTEXT = 0x40;
        private const byte BTNS_AUTOSIZE = 0x10;
        private const byte BTNS_NOPREFIX = 0x20;
        private const byte TBSTATE_ENABLED = 0x04;
        private const int I_IMAGENONE = -2;

        private const uint ICC_BAR_CLASSES = 0x00000004;

        private const uint WM_COMMAND = 0x0111;
        private const uint WM_SIZE = 0x0005;
        private const uint WM_ERASEBKGND = 0x0014;

        private const uint WM_USER = 0x0400;
        private const uint TB_BUTTONSTRUCTSIZE = WM_USER + 30;
        private const uint TB_CHECKBUTTON = WM_USER + 2;
        private const uint TB_ADDBUTTONSW = WM_USER + 68;
        private const uint TB_ADDSTRINGW = WM_USER + 77;
        private const uint TB_SETBUTTONSIZE = WM_USER + 31;
        private const uint TB_SETIMAGELIST = WM_USER + 48;

        private const uint ILC_COLOR32 = 0x00000020;

        private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wp, IntPtr lp);

        [StructLayout(LayoutKind.Sequential)]
        private struct TBBUTTON
        {
            public int iBitmap;
            public int idCommand;
            public byte fsState;
            public byte fsStyle;
            public IntPtr dwData;
            public IntPtr iString;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WNDCLASS
        {
            public uint style;
            public IntPtr lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            public string lpszMenuName;
            public string lpszClassName;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct INITCOMMONCONTROLSEX
        {
            public uint dwSize;
            public uint dwICC;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int left, top, right, bottom;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWindowExW(uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle,
            int x, int y, int nWidth, int nHeight, IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern ushort RegisterClassW(ref WNDCLASS lpWndClass);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr DefWindowProcW(IntPtr hWnd, uint msg, IntPtr wp, IntPtr lp);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageW(IntPtr hWnd, uint msg, IntPtr wp, IntPtr lp);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyWindow(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MoveWindow(IntPtr hWnd, int x, int y, int nWidth, int nHeight, bool bRepaint);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern int FillRect(IntPtr hDC, ref RECT lprc, IntPtr hbr);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr LoadCursorW(IntPtr hInstance, IntPtr lpCursorName);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandleW(string lpModuleName);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateSolidBrush(uint color);

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("comctl32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool InitCommonControlsEx(ref INITCOMMONCONTROLSEX lpInitCtrls);

        [DllImport("comctl32.dll")]
        private static extern IntPtr ImageList_Create(int cx, int cy, uint flags, int initial, int grow);

        [DllImport("comctl32.dll")]
        private static extern int ImageList_Add(IntPtr himl, IntPtr hbmImage, IntPtr hbmMask);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateBitmap(int nWidth, int nHeight, uint cPlanes, uint cBitsPerPel, byte[] lpvBits);
    }
}
