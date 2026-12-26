// TouchTab v1 —— 触控板 → 平板模式（合成指针触摸）/ 笔模式（合成笔悬停 + 落笔）
// 读 PTP 报文 → 按 Tip Switch / 标志位判定接触 → 注入原生触摸；或把接触映射成笔悬停、
// clickpad 的 Button 1 映射成落笔。系统不允许创建合成笔设备时自动回退到鼠标兼容模式。
// 编译：csc /target:winexe /platform:x64 /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace TouchTab
{
    // ---------------------------------------------------------------- Win32
    internal static class Time
    {
        private static readonly Stopwatch Watch = Stopwatch.StartNew();
        public static long Now { get { return Watch.ElapsedMilliseconds; } }
    }

    internal static class N
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct RAWINPUTDEVICE
        {
            public ushort UsagePage;
            public ushort Usage;
            public uint Flags;
            public IntPtr Target;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct RAWINPUTHEADER
        {
            public uint Type;
            public uint Size;
            public IntPtr Device;
            public IntPtr WParam;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct RAWINPUTDEVICELIST
        {
            public IntPtr Device;
            public uint Type;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct POINTER_INFO
        {
            public uint pointerType;
            public uint pointerId;
            public uint frameId;
            public uint pointerFlags;
            public IntPtr sourceDevice;
            public IntPtr hwndTarget;
            public POINT ptPixelLocation;
            public POINT ptHimetricLocation;
            public POINT ptPixelLocationRaw;
            public POINT ptHimetricLocationRaw;
            public uint dwTime;
            public uint historyCount;
            public int InputState;
            public uint dwKeyStates;
            public ulong PerformanceCount;
            public int ButtonChangeType;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct POINTER_TOUCH_INFO
        {
            public POINTER_INFO pointerInfo;
            public uint touchFlags;
            public uint touchMask;
            public RECT rcContact;
            public RECT rcContactRaw;
            public uint orientation;
            public uint pressure;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct POINTER_PEN_INFO
        {
            public POINTER_INFO pointerInfo;
            public uint penFlags;
            public uint penMask;
            public uint pressure;
            public uint rotation;
            public int tiltX;
            public int tiltY;
        }

        [StructLayout(LayoutKind.Explicit, Size = 152)]
        internal struct POINTER_TYPE_INFO
        {
            [FieldOffset(0)] public uint Type;
            [FieldOffset(8)] public POINTER_TOUCH_INFO Touch;
            [FieldOffset(8)] public POINTER_PEN_INFO Pen;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct INPUT
        {
            public uint type;
            public MOUSEINPUT mi;
        }

        internal const int WM_INPUT = 0x00FF;
        internal const int WM_HOTKEY = 0x0312;
        internal const int VK_ESCAPE = 0x1B;

        internal const uint RID_INPUT = 0x10000003;
        internal const uint RIDI_PREPARSEDDATA = 0x20000005;
        internal const uint RIDI_DEVICENAME = 0x20000007;
        internal const uint RIDI_DEVICEINFO = 0x2000000B;
        internal const uint RIDEV_INPUTSINK = 0x00000100;
        internal const int RIM_TYPEHID = 2;

        internal const uint MOD_ALT = 0x0001;
        internal const uint MOD_CONTROL = 0x0002;
        internal const uint MOD_SHIFT = 0x0004;
        internal const uint MOD_WIN = 0x0008;
        internal const uint MOD_NOREPEAT = 0x4000;

        internal const int SM_XVIRTUALSCREEN = 76;
        internal const int SM_YVIRTUALSCREEN = 77;
        internal const int SM_CXVIRTUALSCREEN = 78;
        internal const int SM_CYVIRTUALSCREEN = 79;

        internal const uint PT_TOUCH = 2;
        internal const uint PT_PEN = 3;
        internal const uint POINTER_FLAG_NEW = 0x00000001;
        internal const uint POINTER_FLAG_INRANGE = 0x00000002;
        internal const uint POINTER_FLAG_INCONTACT = 0x00000004;
        internal const uint POINTER_FLAG_DOWN = 0x00010000;
        internal const uint POINTER_FLAG_UPDATE = 0x00020000;
        internal const uint POINTER_FLAG_UP = 0x00040000;
        internal const uint TOUCH_MASK_CONTACTAREA = 0x00000001;
        internal const uint TOUCH_MASK_ORIENTATION = 0x00000002;
        internal const uint TOUCH_MASK_PRESSURE = 0x00000004;
        internal const uint TOUCH_FEEDBACK_DEFAULT = 0x1;
        internal const uint PEN_MASK_PRESSURE = 0x00000001;
        internal const uint INPUT_MOUSE = 0;
        internal const uint MOUSEEVENTF_MOVE = 0x0001;
        internal const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        internal const uint MOUSEEVENTF_LEFTUP = 0x0004;
        internal const uint MOUSEEVENTF_ABSOLUTE = 0x8000;
        internal const uint MOUSEEVENTF_VIRTUALDESK = 0x4000;

        internal const int WH_MOUSE_LL = 14;
        internal const uint LLMHF_INJECTED = 0x00000001;
        internal const uint LLMHF_LOWER_IL_INJECTED = 0x00000002;

        internal const int HidP_Input = 0;

        [DllImport("user32.dll")]
        internal static extern bool SetProcessDPIAware();

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] devices, uint count, uint size);

        [DllImport("user32.dll")]
        internal static extern uint GetRawInputData(IntPtr raw, uint command, IntPtr data, ref uint size, uint headerSize);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern uint GetRawInputDeviceInfoW(IntPtr device, uint command, IntPtr data, ref uint size);

        [DllImport("user32.dll")]
        internal static extern uint GetRawInputDeviceList(IntPtr list, ref uint count, uint size);

        [DllImport("user32.dll")]
        internal static extern int GetSystemMetrics(int index);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint vk);

        [DllImport("user32.dll")]
        internal static extern bool UnregisterHotKey(IntPtr hwnd, int id);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern IntPtr CreateSyntheticPointerDevice(uint pointerType, uint maxCount, uint mode);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool InjectSyntheticPointerInput(IntPtr device, POINTER_TYPE_INFO[] info, uint count);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool DestroySyntheticPointerDevice(IntPtr device);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool InitializeTouchInjection(uint maxCount, uint mode);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool InjectTouchInput(uint count, POINTER_TOUCH_INFO[] contacts);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern IntPtr SetWindowsHookEx(int hook, LowLevelMouseProc proc, IntPtr module, uint threadId);

        [DllImport("user32.dll")]
        internal static extern bool UnhookWindowsHookEx(IntPtr hook);

        [DllImport("user32.dll")]
        internal static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        internal static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

        [DllImport("user32.dll")]
        internal static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

        [DllImport("winmm.dll")]
        internal static extern uint timeBeginPeriod(uint period);

        [DllImport("winmm.dll")]
        internal static extern uint timeEndPeriod(uint period);

        [DllImport("hid.dll")]
        internal static extern int HidP_GetCaps(IntPtr preparsed, IntPtr caps);

        [DllImport("hid.dll")]
        internal static extern int HidP_GetValueCaps(int reportType, IntPtr valueCaps, ref ushort length, IntPtr preparsed);

        [DllImport("hid.dll")]
        internal static extern int HidP_GetButtonCaps(int reportType, IntPtr buttonCaps, ref ushort length, IntPtr preparsed);

        [DllImport("hid.dll")]
        internal static extern int HidP_GetLinkCollectionNodes(IntPtr nodes, ref uint length, IntPtr preparsed);

        [DllImport("hid.dll")]
        internal static extern int HidP_GetUsageValue(int reportType, ushort usagePage, ushort linkCollection,
            ushort usage, out uint value, IntPtr preparsed, IntPtr report, uint reportLength);

        [DllImport("hid.dll")]
        internal static extern int HidP_GetUsages(int reportType, ushort usagePage, ushort linkCollection,
            ushort[] usageList, ref uint usageLength, IntPtr preparsed, IntPtr report, uint reportLength);

        internal delegate IntPtr LowLevelMouseProc(int code, IntPtr wParam, IntPtr lParam);
    }

    // ---------------------------------------------------------------- 设备
    internal sealed class Pad
    {
        public IntPtr Handle;
        public string Name = "";
        public IntPtr Preparsed = IntPtr.Zero;
        public int MinX, MaxX, MinY, MaxY;
        public bool HasXFlag, HasYFlag;
        public bool HasButton;          // 是否报告 Button 1（触控板按压 / clickpad）
        public bool[] ContactLink;

        public string ShortName
        {
            get
            {
                if (Name == null || Name.Length == 0) return "(未知设备)";
                int i = Name.IndexOf("VID_", StringComparison.OrdinalIgnoreCase);
                if (i >= 0 && Name.Length > i + 17) return Name.Substring(i, 17);
                return Name.Length > 48 ? Name.Substring(0, 48) : Name;
            }
        }
    }

    internal static class Ptp
    {
        // 报文副本：0~1 报文头 + Contact Count，2~3 Scan Time，
        // 4~28 五个触点（每个 5 字节：标志/ID、X 低高、Y 低高），29 起厂商私有
        private static readonly byte[] Raw = new byte[256];

        public static string GetName(IntPtr device)
        {
            uint size = 0;
            N.GetRawInputDeviceInfoW(device, N.RIDI_DEVICENAME, IntPtr.Zero, ref size);
            if (size == 0) return "";
            IntPtr buf = Marshal.AllocHGlobal((int)(size * 2 + 4));
            try
            {
                if (N.GetRawInputDeviceInfoW(device, N.RIDI_DEVICENAME, buf, ref size) == 0xFFFFFFFFu) return "";
                return Marshal.PtrToStringUni(buf) ?? "";
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }

        public static Pad Parse(IntPtr device)
        {
            Pad pad = new Pad();
            pad.Handle = device;
            pad.Name = GetName(device);

            uint size = 0;
            N.GetRawInputDeviceInfoW(device, N.RIDI_PREPARSEDDATA, IntPtr.Zero, ref size);
            if (size == 0) return null;

            IntPtr prep = Marshal.AllocHGlobal((int)size);
            uint got = N.GetRawInputDeviceInfoW(device, N.RIDI_PREPARSEDDATA, prep, ref size);
            if (got == 0 || got == 0xFFFFFFFFu)
            {
                Marshal.FreeHGlobal(prep);
                return null;
            }

            IntPtr caps = Marshal.AllocHGlobal(64);
            try
            {
                if (N.HidP_GetCaps(prep, caps) < 0) return Fail(prep);

                int linkCount = (ushort)Marshal.ReadInt16(caps, 44);
                int buttonCount = (ushort)Marshal.ReadInt16(caps, 46);
                int valueCount = (ushort)Marshal.ReadInt16(caps, 48);
                if (valueCount <= 0) return Fail(prep);

                // 哪个链接集合是触点集合，直接看描述符里谁带了 X/Y。比猜节点 usage 通用：
                // 标准 PTP 的每个手指是 Digitizer/Finger (0x0D/0x22)，不是 0x51。
                bool[] contactLinks = new bool[Math.Max(1, linkCount)];
                int maxContactLc = 0;
                IntPtr vc = Marshal.AllocHGlobal(72 * valueCount);
                try
                {
                    ushort len = (ushort)valueCount;
                    if (N.HidP_GetValueCaps(N.HidP_Input, vc, ref len, prep) >= 0)
                    {
                        for (int i = 0; i < len; i++)
                        {
                            IntPtr p = new IntPtr(vc.ToInt64() + i * 72);
                            ushort page = (ushort)Marshal.ReadInt16(p, 0);
                            ushort vlc = (ushort)Marshal.ReadInt16(p, 6);
                            bool isRange = Marshal.ReadByte(p, 12) != 0;
                            int logMin = Marshal.ReadInt32(p, 40);
                            int logMax = Marshal.ReadInt32(p, 44);
                            ushort u0 = (ushort)Marshal.ReadInt16(p, 56);
                            ushort u1 = (ushort)Marshal.ReadInt16(p, 58);

                            if (page != 0x01) continue;

                            // 有些描述符把 X/Y 写成一段 usage 区间，两种写法都要认
                            if (isRange)
                            {
                                if (u0 <= 0x30 && u1 >= 0x30)
                                {
                                    if (!pad.HasXFlag) { pad.MinX = logMin; pad.MaxX = logMax; pad.HasXFlag = true; }
                                    MarkContactLink(contactLinks, vlc, ref maxContactLc);
                                }
                                if (u0 <= 0x31 && u1 >= 0x31)
                                {
                                    if (!pad.HasYFlag) { pad.MinY = logMin; pad.MaxY = logMax; pad.HasYFlag = true; }
                                    MarkContactLink(contactLinks, vlc, ref maxContactLc);
                                }
                                continue;
                            }

                            if (u0 == 0x30)
                            {
                                if (!pad.HasXFlag) { pad.MinX = logMin; pad.MaxX = logMax; pad.HasXFlag = true; }
                                MarkContactLink(contactLinks, vlc, ref maxContactLc);
                            }
                            else if (u0 == 0x31)
                            {
                                if (!pad.HasYFlag) { pad.MinY = logMin; pad.MaxY = logMax; pad.HasYFlag = true; }
                                MarkContactLink(contactLinks, vlc, ref maxContactLc);
                            }
                        }
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(vc);
                }

                if (!pad.HasXFlag || !pad.HasYFlag) return Fail(prep);
                if (pad.MaxX <= pad.MinX) pad.MaxX = pad.MinX + 1;
                if (pad.MaxY <= pad.MinY) pad.MaxY = pad.MinY + 1;

                if (contactLinks.Length <= maxContactLc)
                {
                    bool[] grown = new bool[maxContactLc + 1];
                    Array.Copy(contactLinks, grown, contactLinks.Length);
                    contactLinks = grown;
                }
                int contactCount = 0;
                for (int i = 0; i < contactLinks.Length; i++) if (contactLinks[i]) contactCount++;
                if (contactCount == 0)
                {
                    // 描述符没把 X/Y 标进手指集合（少见）：退回把所有集合都当触点集合试一遍
                    for (int i = 0; i < contactLinks.Length; i++) contactLinks[i] = true;
                }
                pad.ContactLink = contactLinks;

                // 是否报告 Button 1（Keyboard/Button 页 0x09 usage 0x01，位于 TLC）：
                // PTP 规范要求 clickpad 用这个位表示“按压到位”，不一定有单独的 in-range 字节。
                if (buttonCount > 0)
                {
                    IntPtr bc = Marshal.AllocHGlobal(72 * buttonCount);
                    try
                    {
                        ushort blen = (ushort)buttonCount;
                        if (N.HidP_GetButtonCaps(N.HidP_Input, bc, ref blen, prep) >= 0)
                        {
                            for (int i = 0; i < blen; i++)
                            {
                                IntPtr p = new IntPtr(bc.ToInt64() + i * 72);
                                ushort page = (ushort)Marshal.ReadInt16(p, 0);
                                if (page != 0x09) continue;
                                ushort lc = (ushort)Marshal.ReadInt16(p, 6);
                                if (lc != 0) continue;
                                bool isRange = Marshal.ReadByte(p, 12) != 0;
                                ushort u0 = (ushort)Marshal.ReadInt16(p, 56);
                                ushort u1 = (ushort)Marshal.ReadInt16(p, 58);
                                if (isRange ? (u0 <= 1 && u1 >= 1) : u0 == 1) { pad.HasButton = true; break; }
                            }
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(bc);
                    }
                }

                if (linkCount > 0)
                {
                    int nodeSize = IntPtr.Size == 8 ? 24 : 20;
                    IntPtr nodes = Marshal.AllocHGlobal(nodeSize * linkCount);
                    try
                    {
                        uint nodeLen = (uint)linkCount;
                        if (N.HidP_GetLinkCollectionNodes(nodes, ref nodeLen, prep) >= 0 && nodeLen > 0)
                        {
                            bool[] oldLinks = pad.ContactLink;
                            pad.ContactLink = new bool[nodeLen];
                            int found = 0;
                            for (int i = 0; i < nodeLen; i++)
                            {
                                IntPtr n = new IntPtr(nodes.ToInt64() + i * nodeSize);
                                ushort usage = (ushort)Marshal.ReadInt16(n, 0);
                                ushort page = (ushort)Marshal.ReadInt16(n, 2);
                                bool isContact = (page == 0x0D && usage == 0x51);
                                pad.ContactLink[i] = isContact;
                                if (isContact) found++;
                            }
                            // 节点 usage 认不出触点集合时，用前面按 X/Y 推出来的结果（更通用）
                            if (found == 0)
                            {
                                for (int i = 0; i < nodeLen && i < oldLinks.Length; i++) pad.ContactLink[i] = oldLinks[i];
                            }
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(nodes);
                    }
                }

                pad.Preparsed = prep;
                return pad;
            }
            finally
            {
                Marshal.FreeHGlobal(caps);
            }
        }

        private static Pad Fail(IntPtr prep)
        {
            Marshal.FreeHGlobal(prep);
            return null;
        }

        private static void MarkContactLink(bool[] links, int lc, ref int maxLc)
        {
            if (lc >= 0 && lc < links.Length) links[lc] = true;
            if (lc > maxLc) maxLc = lc;
        }

        private static readonly ushort[] UsageBuf = new ushort[16];

        /// <summary>某个触点集合当前是否接触（读 Tip Switch button usage，任何 PTP 设备都有）。</summary>
        private static bool? TipSwitchDown(Pad pad, IntPtr report, uint len, int lc)
        {
            uint n = (uint)UsageBuf.Length;
            int hr = N.HidP_GetUsages(N.HidP_Input, 0x0D, (ushort)lc, UsageBuf, ref n, pad.Preparsed, report, len);
            if (hr < 0) return null;
            bool tip = false;
            for (int i = 0; i < n && i < UsageBuf.Length; i++)
                if (UsageBuf[i] == 0x42) { tip = true; break; }
            return tip;
        }

        /// <summary>读 clickpad 的 Button 1：1=按下，0=松开，-1=本帧里没有这个字段。</summary>
        public static int ReadButton(Pad pad, IntPtr report, uint len)
        {
            if (pad == null || !pad.HasButton) return -1;
            uint n = (uint)UsageBuf.Length;
            int hr = N.HidP_GetUsages(N.HidP_Input, 0x09, 0, UsageBuf, ref n, pad.Preparsed, report, len);
            if (hr >= 0)
            {
                for (int i = 0; i < n && i < UsageBuf.Length; i++)
                    if (UsageBuf[i] == 1) return 1;
                return 0;
            }
            uint v;
            if (N.HidP_GetUsageValue(N.HidP_Input, 0x09, 0, 0x01, out v, pad.Preparsed, report, len) >= 0)
                return v != 0 ? 1 : 0;
            return -1;
        }

        /// <summary>取本帧所有"仍在接触"的触点；空槽位、重复上报、已抬起的都会被过滤掉。</summary>
        public static int ReadContacts(Pad pad, IntPtr report, uint len,
            int[] lcs, int[] ids, int[] xs, int[] ys, int max)
        {
            if (pad.ContactLink == null) return 0;

            int copy = (int)Math.Min(len, (uint)Raw.Length);
            Marshal.Copy(report, Raw, 0, copy);

            int n = 0;
            for (int lc = 0; lc < pad.ContactLink.Length && n < max; lc++)
            {
                if (!pad.ContactLink[lc]) continue;

                uint vx, vy;
                if (N.HidP_GetUsageValue(N.HidP_Input, 0x01, (ushort)lc, 0x30, out vx, pad.Preparsed, report, len) < 0) continue;
                if (N.HidP_GetUsageValue(N.HidP_Input, 0x01, (ushort)lc, 0x31, out vy, pad.Preparsed, report, len) < 0) continue;

                // 空闲槽位补零，原点不是真实触点
                if ((int)vx == pad.MinX && (int)vy == pad.MinY) continue;

                // 同一组坐标被重复放进多个集合是同一根手指，只收一份
                bool dup = false;
                for (int k = 0; k < n; k++)
                {
                    if (xs[k] == (int)vx && ys[k] == (int)vy) { dup = true; break; }
                }
                if (dup) continue;

                // 优先按描述符读每根手指的 Tip Switch（0x0D/0x42），不依赖私有报文布局。
                // Apple 等 16 位 Contact ID 的设备每槽不是 5 字节，旧的 FindFlag 会失效。
                bool? tip = TipSwitchDown(pad, report, len, lc);
                if (tip.HasValue)
                {
                    if (!tip.Value) continue;
                }
                else
                {
                    // 读不到 button usage 时，退回原来的标志字节：bit0 = in range，bit1 = in contact。
                    int flag = FindFlag(copy, (int)vx, (int)vy);
                    if (flag >= 0 && (flag & 0x02) == 0) continue;
                }

                int cidVal = -1;
                uint cid;
                if (N.HidP_GetUsageValue(N.HidP_Input, 0x0D, (ushort)lc, 0x51, out cid, pad.Preparsed, report, len) >= 0)
                    cidVal = (int)cid;

                lcs[n] = lc;
                ids[n] = cidVal;
                xs[n] = (int)vx;
                ys[n] = (int)vy;
                n++;
            }
            return n;
        }

        private static int FindFlag(int length, int x, int y)
        {
            for (int k = 0; k < 5; k++)
            {
                int off = 4 + 5 * k;
                if (off + 4 >= length) break;
                int bx = Raw[off + 1] | (Raw[off + 2] << 8);
                int by = Raw[off + 3] | (Raw[off + 4] << 8);
                if (bx == x && by == y) return Raw[off];
            }
            return -1;
        }
    }

    // ---------------------------------------------------------------- 触摸注入
    internal sealed class Injector
    {
        public const int Max = 10;

        private const int WatchdogMs = 300;   // 设备彻底不再上报时的最后保险
        private const int KeepAliveMs = 800;  // 静止按住时续命间隔
        public bool DeadZoneOn = true;   // 按下初期抖动死区
        public int DeadZoneMs = 120;     // 时间窗
        public int DeadZoneDist = 12;    // 位移阈值（原始单位，36 ≈ 1mm）
        private const int JumpDist2 = 40000;  // 200 原始单位的平方
        private const double JumpSpeed = 30000.0;

        private IntPtr _device = IntPtr.Zero;
        private bool _synthetic;
        private volatile bool _stop;

        public bool Ready;
        public string LastError = "";
        public string Engine = "";

        private readonly int[] _lc = new int[Max];
        private readonly int[] _cid = new int[Max];
        private readonly int[] _pid = new int[Max];
        private readonly int[] _rx = new int[Max];   // 触控板原始坐标
        private readonly int[] _ry = new int[Max];
        private readonly int[] _x = new int[Max];    // 屏幕像素坐标
        private readonly int[] _y = new int[Max];
        private readonly uint[] _flags = new uint[Max];
        private readonly long[] _seenAt = new long[Max];
        private readonly long[] _bornAt = new long[Max];
        private readonly long[] _seenFrame = new long[Max];
        private int _count;
        private long _frame;
        private long _lastReportAt;
        private int _pidSeed;

        private readonly N.POINTER_TYPE_INFO[] _batch = new N.POINTER_TYPE_INFO[Max];
        private readonly N.POINTER_TOUCH_INFO[] _legacy = new N.POINTER_TOUCH_INFO[Max];
        private readonly object _lock = new object();
        private Thread _loop;

        public bool Init()
        {
            Shutdown();
            uint mode = N.TOUCH_FEEDBACK_DEFAULT;

            _device = N.CreateSyntheticPointerDevice(N.PT_TOUCH, Max, mode);
            if (_device != IntPtr.Zero)
            {
                _synthetic = true;
                Engine = "合成指针设备";
            }
            else
            {
                int err = Marshal.GetLastWin32Error();
                if (!N.InitializeTouchInjection(Max, mode))
                {
                    Ready = false;
                    Engine = "";
                    LastError = "合成指针 err=" + err + " / InjectTouchInput err=" + Marshal.GetLastWin32Error();
                    return false;
                }
                _synthetic = false;
                Engine = "InjectTouchInput";
            }

            Ready = true;
            _count = 0;
            _lastReportAt = Time.Now;
            _stop = false;
            _loop = new Thread(Loop);
            _loop.IsBackground = true;
            _loop.Start();
            return true;
        }

        public void Shutdown()
        {
            _stop = true;
            Thread t = _loop;
            _loop = null;
            if (t != null)
            {
                try { t.Join(300); }
                catch { }
            }
            lock (_lock)
            {
                _count = 0;
            }
            if (_device != IntPtr.Zero)
            {
                N.DestroySyntheticPointerDevice(_device);
                _device = IntPtr.Zero;
            }
            Ready = false;
        }

        public void MarkReport()
        {
            _lastReportAt = Time.Now;
        }

        public int ActiveCount
        {
            get { return _count; }
        }

        private int NextPid()
        {
            _pidSeed++;
            if (_pidSeed > 60000) _pidSeed = 2;
            return _pidSeed + 1;
        }

        private static void Fill(ref N.POINTER_TOUCH_INFO t, int pid, int x, int y, uint flags)
        {
            t.pointerInfo.pointerType = N.PT_TOUCH;
            t.pointerInfo.pointerId = (uint)pid;
            t.pointerInfo.pointerFlags = flags;
            t.pointerInfo.ptPixelLocation.X = x;
            t.pointerInfo.ptPixelLocation.Y = y;
            t.pointerInfo.ptPixelLocationRaw = t.pointerInfo.ptPixelLocation;
            t.touchMask = N.TOUCH_MASK_CONTACTAREA | N.TOUCH_MASK_ORIENTATION | N.TOUCH_MASK_PRESSURE;
            t.rcContact.Left = x - 8;
            t.rcContact.Right = x + 8;
            t.rcContact.Top = y - 8;
            t.rcContact.Bottom = y + 8;
            t.rcContactRaw = t.rcContact;
            t.pressure = 512;
        }

        private void Send(int n)
        {
            if (n <= 0) return;
            _frame++;
            if (_synthetic)
            {
                for (int s = 0; s < n; s++)
                {
                    N.POINTER_TYPE_INFO info = new N.POINTER_TYPE_INFO();
                    info.Type = N.PT_TOUCH;
                    N.POINTER_TOUCH_INFO ti = new N.POINTER_TOUCH_INFO();
                    Fill(ref ti, _pid[s], _x[s], _y[s], _flags[s]);
                    ti.pointerInfo.frameId = (uint)_frame;
                    info.Touch = ti;
                    _batch[s] = info;
                }
                if (!N.InjectSyntheticPointerInput(_device, _batch, (uint)n))
                    LastError = "InjectSyntheticPointerInput err=" + Marshal.GetLastWin32Error();
            }
            else
            {
                for (int s = 0; s < n; s++)
                {
                    N.POINTER_TOUCH_INFO ti = new N.POINTER_TOUCH_INFO();
                    Fill(ref ti, _pid[s], _x[s], _y[s], _flags[s]);
                    ti.pointerInfo.frameId = (uint)_frame;
                    _legacy[s] = ti;
                }
                if (!N.InjectTouchInput((uint)n, _legacy))
                    LastError = "InjectTouchInput err=" + Marshal.GetLastWin32Error();
            }
        }

        private int FindByLc(int lc)
        {
            for (int i = 0; i < _count; i++) if (_lc[i] == lc) return i;
            return -1;
        }

        private void Compact()
        {
            int w = 0;
            for (int r = 0; r < _count; r++)
            {
                if ((_flags[r] & N.POINTER_FLAG_UP) != 0) continue;
                if (w != r)
                {
                    _lc[w] = _lc[r];
                    _cid[w] = _cid[r];
                    _pid[w] = _pid[r];
                    _rx[w] = _rx[r];
                    _ry[w] = _ry[r];
                    _x[w] = _x[r];
                    _y[w] = _y[r];
                    _seenAt[w] = _seenAt[r];
                    _bornAt[w] = _bornAt[r];
                    _seenFrame[w] = _seenFrame[r];
                }
                _flags[w] = N.POINTER_FLAG_UPDATE | N.POINTER_FLAG_INRANGE | N.POINTER_FLAG_INCONTACT;
                w++;
            }
            for (int i = w; i < _count; i++)
            {
                _lc[i] = -1;
                _cid[i] = -1;
                _pid[i] = 0;
            }
            _count = w;
        }

        /// <summary>
        /// 一帧触点数据。rx/ry 是触控板原始坐标（速度与抖动判断用它，阈值就是按原始单位标定的），
        /// px/py 是屏幕像素坐标（注入用它）。槽位身份由链接集合决定，抬手由标志字节给出。
        /// </summary>
        public void Frame(int n, int[] lcs, int[] ids, int[] rx, int[] ry, int[] px, int[] py)
        {
            if (!Ready || n <= 0) return;
            lock (_lock)
            {
                long now = Time.Now;

                // 快连点：抬手与再按下可以只差几毫秒，时间上分不开，但位移速度分得开。
                // 超过 200 原始单位且速度 > 3 万单位/秒（约 1 米/秒）时判为一次全新的按下。
                // 只在触点数不减少时判断：触点数下降时设备会重新编号，坐标大跳是正常的。
                if (n >= _count)
                {
                    for (int i = 0; i < n; i++)
                    {
                        int slot = FindByLc(lcs[i]);
                        if (slot < 0) continue;
                        int dx = rx[i] - _rx[slot];
                        int dy = ry[i] - _ry[slot];
                        int d2 = dx * dx + dy * dy;
                        if (d2 < JumpDist2) continue;
                        long dt = now - _seenAt[slot];
                        if (dt < 1) dt = 1;
                        if (Math.Sqrt(d2) * 1000.0 / dt < JumpSpeed) continue;
                        ReleaseLocked();
                        break;
                    }
                }

                long frame = ++_frameDone;

                for (int i = 0; i < n; i++)
                {
                    int lc = lcs[i];
                    if (lc < 0) continue;
                    int slot = FindByLc(lc);

                    if (slot >= 0)
                    {
                        // 按下初期忽略微小抖动，否则单击/长按会被识别成拖拽
                        int dx = rx[i] - _rx[slot];
                        int dy = ry[i] - _ry[slot];
                        int dz = DeadZoneDist;
                        bool moved = !DeadZoneOn || (dx * dx + dy * dy) > (dz * dz);
                        if (moved || (now - _bornAt[slot]) >= DeadZoneMs)
                        {
                            _rx[slot] = rx[i];
                            _ry[slot] = ry[i];
                            _x[slot] = px[i];
                            _y[slot] = py[i];
                            _cid[slot] = ids[i];
                        }
                        _seenAt[slot] = now;
                        _seenFrame[slot] = frame;
                        _flags[slot] = N.POINTER_FLAG_UPDATE | N.POINTER_FLAG_INRANGE | N.POINTER_FLAG_INCONTACT;
                    }
                    else if (_count < Max)
                    {
                        slot = _count++;
                        _lc[slot] = lc;
                        _cid[slot] = ids[i];
                        _pid[slot] = NextPid();
                        _rx[slot] = rx[i];
                        _ry[slot] = ry[i];
                        _x[slot] = px[i];
                        _y[slot] = py[i];
                        _seenAt[slot] = now;
                        _bornAt[slot] = now;
                        _seenFrame[slot] = frame;
                        _flags[slot] = N.POINTER_FLAG_DOWN | N.POINTER_FLAG_INRANGE | N.POINTER_FLAG_INCONTACT | N.POINTER_FLAG_NEW;
                    }
                }

                // 这块板子每帧都带全部活动触点：本帧没出现的槽位就是已经抬起来的那根手指
                bool gone = false;
                for (int s = 0; s < _count; s++)
                {
                    if (_seenFrame[s] == frame) continue;
                    _flags[s] = N.POINTER_FLAG_UP;
                    gone = true;
                }
                if (_count > 0) Send(_count);
                if (gone) Compact();
            }
        }

        private long _frameDone;

        private void ReleaseLocked()
        {
            if (_count <= 0) return;
            for (int s = 0; s < _count; s++) _flags[s] = N.POINTER_FLAG_UP;
            Send(_count);
            _count = 0;
        }

        public void ReleaseAll()
        {
            if (!Ready) return;
            lock (_lock) ReleaseLocked();
        }

        private void Loop()
        {
            while (!_stop)
            {
                Thread.Sleep(50);
                if (_stop || !Ready) continue;
                lock (_lock)
                {
                    if (_count <= 0) continue;
                    long now = Time.Now;

                    // 设备完全不再上报（拔掉、驱动重载）时不能让触点挂在屏幕上
                    if (now - _lastReportAt > WatchdogMs)
                    {
                        ReleaseLocked();
                        continue;
                    }

                    bool any = false;
                    for (int s = 0; s < _count; s++)
                    {
                        if (now - _seenAt[s] < KeepAliveMs) continue;
                        _flags[s] = N.POINTER_FLAG_UPDATE | N.POINTER_FLAG_INRANGE | N.POINTER_FLAG_INCONTACT;
                        _seenAt[s] = now;
                        any = true;
                    }
                    if (any) Send(_count);
                }
            }
        }
    }

    // ---------------------------------------------------------------- 模拟笔注入
    //
    // 和触摸不同，笔有三种状态：
    //   悬停  INRANGE + UPDATE（没有 INCONTACT，pressure=0）—— 系统里看到笔在屏幕上方移动
    //   落笔  DOWN | INRANGE | INCONTACT，移动时 UPDATE | INRANGE | INCONTACT，pressure>0
    //   离开  先 UP，再发一帧不带 INRANGE 的 UPDATE
    // PT_PEN 只能注入 1 支笔；合成笔的悬停/落笔状态需要约每 50ms 重发一次，否则会被系统超时取消。
    internal sealed class PenInjector
    {
        private const int WatchdogMs = 600;   // 触控板彻底不再上报时的最后保险
        private const int KeepAliveMs = 50;   // 悬停/落笔状态续命间隔（约 50ms 重发一次）

        private IntPtr _device = IntPtr.Zero;
        private volatile bool _stop;
        private bool _mouse;          // true = 系统不允许合成笔，退回 SendInput 鼠标模拟（悬停=移动，落笔=左键按下）
        private bool _inRange;
        private bool _down;
        private bool _new;
        private int _x, _y;
        private long _lastReportAt;
        private long _lastSentAt;
        private uint _frame;
        private readonly object _lock = new object();
        private Thread _loop;
        private readonly N.POINTER_TYPE_INFO[] _batch = new N.POINTER_TYPE_INFO[1];

        public bool Ready;
        public string LastError = "";
        public string Engine = "";
        public bool Fallback
        {
            get { return _mouse; }
        }
        public int Pressure = 512;   // 按下时固定 50% 压力（0..1024），触控板没有可用的压感就只报这个常量

        public bool Init()
        {
            Shutdown();
            _device = N.CreateSyntheticPointerDevice(N.PT_PEN, 1, N.TOUCH_FEEDBACK_DEFAULT);
            if (_device == IntPtr.Zero)
            {
                // 有些系统（例如 Windows Server / 精简版）不允许创建合成笔设备，返回 ERROR_ACCESS_DENIED。
                // 笔的核心手感是「摸着=悬停，按压=落笔」，用绝对坐标鼠标 + 左键也能做到，只是应用看到的是鼠标。
                int err = Marshal.GetLastWin32Error();
                _mouse = true;
                Engine = "鼠标兼容（合成笔不可用 err=" + err + "）";
                LastError = "CreateSyntheticPointerDevice(PT_PEN) err=" + err + "，已回退鼠标模拟";
            }
            else
            {
                _mouse = false;
                Engine = "合成笔设备";
                LastError = "";
            }
            lock (_lock) { _inRange = false; _down = false; _new = true; _x = 0; _y = 0; _frame = 0; }
            _lastReportAt = Time.Now;
            _lastSentAt = 0;
            _stop = false;
            _loop = new Thread(Loop);
            _loop.IsBackground = true;
            _loop.Start();
            Ready = true;
            return true;
        }

        public void Shutdown()
        {
            try { Leave(); } catch { }
            _stop = true;
            Thread t = _loop;
            _loop = null;
            if (t != null)
            {
                try { t.Join(300); }
                catch { }
            }
            lock (_lock) { _inRange = false; _down = false; }
            if (_device != IntPtr.Zero)
            {
                N.DestroySyntheticPointerDevice(_device);
                _device = IntPtr.Zero;
            }
            Ready = false;
        }

        public void MarkReport()
        {
            _lastReportAt = Time.Now;
        }

        public bool IsDown
        {
            get { lock (_lock) return _down; }
        }

        public bool InRange
        {
            get { lock (_lock) return _inRange; }
        }

        private void SendLocked(uint flags)
        {
            if (_mouse) { SendMouseLocked(flags); return; }
            if (_device == IntPtr.Zero) return;
            _frame++;
            N.POINTER_TYPE_INFO info = new N.POINTER_TYPE_INFO();
            info.Type = N.PT_PEN;
            N.POINTER_PEN_INFO pen = new N.POINTER_PEN_INFO();
            pen.pointerInfo.pointerType = N.PT_PEN;
            pen.pointerInfo.pointerId = 0;
            pen.pointerInfo.frameId = _frame;
            pen.pointerInfo.pointerFlags = flags;
            pen.pointerInfo.ptPixelLocation.X = _x;
            pen.pointerInfo.ptPixelLocation.Y = _y;
            pen.pointerInfo.ptPixelLocationRaw = pen.pointerInfo.ptPixelLocation;
            pen.penFlags = 0;
            pen.penMask = N.PEN_MASK_PRESSURE;
            pen.pressure = _down ? (uint)Math.Max(0, Math.Min(1024, Pressure)) : 0;
            info.Pen = pen;
            _batch[0] = info;
            if (!N.InjectSyntheticPointerInput(_device, _batch, 1))
                LastError = "InjectSyntheticPointerInput(pen) err=" + Marshal.GetLastWin32Error();
            _lastSentAt = Time.Now;
        }

        // 鼠标兼容回退：悬停 = 绝对坐标移动；落笔 = 左键按下；抬笔 = 左键松开。
        // 应用看到的是鼠标而不是笔：没有压感/倾斜，但「触摸悬停、按压落笔」的手感一致。
        private void SendMouseLocked(uint flags)
        {
            bool down = (flags & N.POINTER_FLAG_DOWN) != 0;
            bool up = (flags & N.POINTER_FLAG_UP) != 0;
            bool inRange = (flags & N.POINTER_FLAG_INRANGE) != 0;

            uint mf = N.MOUSEEVENTF_ABSOLUTE | N.MOUSEEVENTF_VIRTUALDESK;
            if (down) mf |= N.MOUSEEVENTF_MOVE | N.MOUSEEVENTF_LEFTDOWN;
            else if (up) mf |= N.MOUSEEVENTF_LEFTUP;
            else if (inRange) mf |= N.MOUSEEVENTF_MOVE;
            else { _lastSentAt = Time.Now; return; }   // 鼠标没有“离开悬停范围”的状态

            int vx = N.GetSystemMetrics(N.SM_XVIRTUALSCREEN);
            int vy = N.GetSystemMetrics(N.SM_YVIRTUALSCREEN);
            int vw = Math.Max(1, N.GetSystemMetrics(N.SM_CXVIRTUALSCREEN));
            int vh = Math.Max(1, N.GetSystemMetrics(N.SM_CYVIRTUALSCREEN));
            int nx = (int)Math.Round((_x - vx) * 65535.0 / Math.Max(1, vw - 1));
            int ny = (int)Math.Round((_y - vy) * 65535.0 / Math.Max(1, vh - 1));
            if (nx < 0) nx = 0; else if (nx > 65535) nx = 65535;
            if (ny < 0) ny = 0; else if (ny > 65535) ny = 65535;

            N.INPUT[] batch = new N.INPUT[1];
            batch[0].type = N.INPUT_MOUSE;
            batch[0].mi.dx = nx;
            batch[0].mi.dy = ny;
            batch[0].mi.dwFlags = mf;
            batch[0].mi.dwExtraInfo = IntPtr.Zero;
            uint sent = N.SendInput(1, batch, Marshal.SizeOf(typeof(N.INPUT)));
            if (sent != 1) LastError = "SendInput(mouse) err=" + Marshal.GetLastWin32Error();
            _lastSentAt = Time.Now;
        }

        // 笔在屏幕上方悬停 / 悬停中移动；如果上一帧还是落笔状态，这一帧就是抬笔后回到悬停。
        private void HoverLocked(int x, int y)
        {
            if (!_inRange)
            {
                _inRange = true;
                _down = false;
                _x = x;
                _y = y;
                uint f = N.POINTER_FLAG_INRANGE | N.POINTER_FLAG_UPDATE;
                if (_new) { f |= N.POINTER_FLAG_NEW; _new = false; }
                SendLocked(f);
                return;
            }
            if (_down)
            {
                _down = false;
                _x = x;
                _y = y;
                SendLocked(N.POINTER_FLAG_UP);
                SendLocked(N.POINTER_FLAG_INRANGE | N.POINTER_FLAG_UPDATE);
                return;
            }
            if (x != _x || y != _y)
            {
                _x = x;
                _y = y;
                SendLocked(N.POINTER_FLAG_INRANGE | N.POINTER_FLAG_UPDATE);
            }
        }

        public void Hover(int x, int y)
        {
            lock (_lock)
            {
                if (!Ready) return;
                HoverLocked(x, y);
            }
        }

        public void Press(int x, int y)
        {
            lock (_lock)
            {
                if (!Ready) return;
                if (!_inRange) HoverLocked(x, y);   // 先入范围悬停，再落笔
                if (!_down)
                {
                    _down = true;
                    _x = x;
                    _y = y;
                    SendLocked(N.POINTER_FLAG_DOWN | N.POINTER_FLAG_INRANGE | N.POINTER_FLAG_INCONTACT);
                }
                else if (x != _x || y != _y)
                {
                    _x = x;
                    _y = y;
                    SendLocked(N.POINTER_FLAG_UPDATE | N.POINTER_FLAG_INRANGE | N.POINTER_FLAG_INCONTACT);
                }
            }
        }

        /// <summary>按压保持，但本帧没有触点坐标（button-only 报文）：在最后位置继续落笔。</summary>
        public void PressAtLast()
        {
            lock (_lock)
            {
                if (!Ready || !_inRange || _down) return;
                _down = true;
                SendLocked(N.POINTER_FLAG_DOWN | N.POINTER_FLAG_INRANGE | N.POINTER_FLAG_INCONTACT);
            }
        }

        public void Leave()
        {
            lock (_lock)
            {
                if (!Ready) return;
                LeaveLocked();
            }
        }

        private void LeaveLocked()
        {
            if (!_inRange && !_down) return;
            if (_down)
            {
                _down = false;
                SendLocked(N.POINTER_FLAG_UP);
            }
            if (_inRange)
            {
                _inRange = false;
                SendLocked(N.POINTER_FLAG_UPDATE);   // 不带 INRANGE：离开悬停范围
            }
        }

        public void ReleaseAll()
        {
            Leave();
        }

        private void Loop()
        {
            while (!_stop)
            {
                Thread.Sleep(20);
                if (_stop || !Ready) continue;
                lock (_lock)
                {
                    if (!_inRange && !_down) continue;
                    long now = Time.Now;
                    if (now - _lastReportAt > WatchdogMs)
                    {
                        LeaveLocked();
                        continue;
                    }
                    if (_mouse) continue;   // 鼠标不需要周期性续命；watchdog 仍然保留
                    if (now - _lastSentAt < KeepAliveMs) continue;
                    if (_down) SendLocked(N.POINTER_FLAG_UPDATE | N.POINTER_FLAG_INRANGE | N.POINTER_FLAG_INCONTACT);
                    else SendLocked(N.POINTER_FLAG_INRANGE | N.POINTER_FLAG_UPDATE);
                }
            }
        }
    }

    // ---------------------------------------------------------------- 屏蔽其他指针
    internal static class Blocker
    {
        private static readonly N.LowLevelMouseProc _proc = Callback;
        private static IntPtr _hook = IntPtr.Zero;
        private static volatile bool _active;

        /// <summary>需要时才装钩子，关闭立即卸掉；常驻会让每次鼠标事件都绕行本进程。</summary>
        public static bool Active
        {
            get { return _active; }
            set
            {
                if (value == _active) return;
                if (value)
                {
                    if (_hook == IntPtr.Zero) _hook = N.SetWindowsHookEx(N.WH_MOUSE_LL, _proc, IntPtr.Zero, 0);
                    _active = _hook != IntPtr.Zero;
                }
                else
                {
                    _active = false;
                    if (_hook != IntPtr.Zero)
                    {
                        N.UnhookWindowsHookEx(_hook);
                        _hook = IntPtr.Zero;
                    }
                }
            }
        }

        private static IntPtr Callback(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0 && _active)
            {
                int flags = Marshal.ReadInt32(lParam, 12);
                bool injected = (flags & (int)(N.LLMHF_INJECTED | N.LLMHF_LOWER_IL_INJECTED)) != 0;
                if (!injected) return new IntPtr(1);   // 吞掉真实鼠标，只放过自己注入的
            }
            return N.CallNextHookEx(_hook, code, wParam, lParam);
        }
    }

    // ---------------------------------------------------------------- 配置
    internal sealed class Config
    {
        public string Path = "";
        public string Hotkey = "Ctrl+Alt+F9";
        public bool BlockOthers = true;
        public int ScreenIndex = 0;
        public double AreaWidth = 100.0;    // 横向有效区域占触控板的百分比
        public double AreaHeight = 100.0;   // 纵向有效区域占触控板的百分比
        public bool ShowDots = false;           // 触控小白点总开关
        public bool HideDotsFullscreen = true;  // 全屏时不画小白点
        public bool PenMode = false;            // 主窗口当前选的模式：false=平板触摸，true=模拟笔（触摸悬停/按压落笔）
        // 笔模式落笔方式：0 = 按住才落笔（松开抬笔）；1 = 按一下锁定落笔、再按一下抬笔；
        // 2 = 连点两下后按住不放，识别为落笔（抬手即抬笔，不用按压，适合按压力度大的触控板）
        public int PenClickMode = 0;

        public static Config Load(string path)
        {
            Config c = new Config();
            c.Path = path;
            bool legacyLatch = false;
            bool hasClickMode = false;
            int clickMode = 0;
            try
            {
                if (!File.Exists(path)) return c;
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string s = line.Trim();
                    if (s.Length == 0 || s[0] == '#') continue;
                    int eq = s.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = s.Substring(0, eq).Trim();
                    string v = s.Substring(eq + 1).Trim();
                    if (string.Equals(k, "Hotkey", StringComparison.OrdinalIgnoreCase)) c.Hotkey = v;
                    else if (string.Equals(k, "BlockOthers", StringComparison.OrdinalIgnoreCase))
                        c.BlockOthers = v == "1" || string.Equals(v, "True", StringComparison.OrdinalIgnoreCase);
                    else if (string.Equals(k, "ScreenIndex", StringComparison.OrdinalIgnoreCase)) c.ScreenIndex = ToInt(v, c.ScreenIndex);
                    else if (string.Equals(k, "AreaWidth", StringComparison.OrdinalIgnoreCase)) c.AreaWidth = ToDouble(v, c.AreaWidth);
                    else if (string.Equals(k, "AreaHeight", StringComparison.OrdinalIgnoreCase)) c.AreaHeight = ToDouble(v, c.AreaHeight);
                    else if (string.Equals(k, "ShowDots", StringComparison.OrdinalIgnoreCase))
                        c.ShowDots = v == "1" || string.Equals(v, "True", StringComparison.OrdinalIgnoreCase);
                    else if (string.Equals(k, "HideDotsFullscreen", StringComparison.OrdinalIgnoreCase))
                        c.HideDotsFullscreen = v == "1" || string.Equals(v, "True", StringComparison.OrdinalIgnoreCase);
                    else if (string.Equals(k, "PenMode", StringComparison.OrdinalIgnoreCase))
                        c.PenMode = v == "1" || string.Equals(v, "True", StringComparison.OrdinalIgnoreCase);
                    else if (string.Equals(k, "PenLatch", StringComparison.OrdinalIgnoreCase))
                        legacyLatch = v == "1" || string.Equals(v, "True", StringComparison.OrdinalIgnoreCase);
                    else if (string.Equals(k, "PenClickMode", StringComparison.OrdinalIgnoreCase))
                    {
                        int m;
                        if (int.TryParse(v, out m)) { clickMode = m; hasClickMode = true; }
                    }
                }
            }
            catch { }
            if (hasClickMode) c.PenClickMode = Math.Max(0, Math.Min(2, clickMode));
            else if (legacyLatch) c.PenClickMode = 1;
            return c;
        }

        public void CopyFrom(Config s)
        {
            Hotkey = s.Hotkey;
            BlockOthers = s.BlockOthers;
            ScreenIndex = s.ScreenIndex;
            AreaWidth = s.AreaWidth;
            AreaHeight = s.AreaHeight;
            ShowDots = s.ShowDots;
            HideDotsFullscreen = s.HideDotsFullscreen;
            PenMode = s.PenMode;
            PenClickMode = s.PenClickMode;
        }

        private static int ToInt(string s, int fallback)
        {
            int n;
            if (int.TryParse(s, out n)) return n;
            return fallback;
        }

        private static double ToDouble(string s, double fallback)
        {
            double d;
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return d;
            return fallback;
        }

        public void Save()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("# TouchTab 配置");
                sb.AppendLine("Hotkey=" + Hotkey);
                sb.AppendLine("BlockOthers=" + (BlockOthers ? "True" : "False"));
                sb.AppendLine("ScreenIndex=" + ScreenIndex);
                sb.AppendLine("AreaWidth=" + AreaWidth.ToString("0.0", CultureInfo.InvariantCulture));
                sb.AppendLine("AreaHeight=" + AreaHeight.ToString("0.0", CultureInfo.InvariantCulture));
                sb.AppendLine("ShowDots=" + (ShowDots ? "True" : "False"));
                sb.AppendLine("HideDotsFullscreen=" + (HideDotsFullscreen ? "True" : "False"));
                sb.AppendLine("PenMode=" + (PenMode ? "True" : "False"));
                sb.AppendLine("PenLatch=" + (PenClickMode == 1 ? "True" : "False"));
                sb.AppendLine("PenClickMode=" + PenClickMode);
                File.WriteAllText(Path, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }
    }

    internal static class Hotkey
    {
        public static bool TryParse(string text, out uint mods, out uint vk)
        {
            mods = 0;
            vk = 0;
            if (string.IsNullOrEmpty(text)) return false;
            string[] parts = text.Split(new char[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return false;
            for (int i = 0; i < parts.Length; i++)
            {
                string t = parts[i].Trim();
                if (t.Length == 0) return false;
                if (i < parts.Length - 1)
                {
                    switch (t.ToLowerInvariant())
                    {
                        case "ctrl":
                        case "control": mods |= N.MOD_CONTROL; break;
                        case "alt": mods |= N.MOD_ALT; break;
                        case "shift": mods |= N.MOD_SHIFT; break;
                        case "win": mods |= N.MOD_WIN; break;
                        default: return false;
                    }
                }
                else
                {
                    if (t.Length == 1 && char.IsDigit(t[0]))
                    {
                        vk = (uint)(0x30 + (t[0] - '0'));
                        continue;
                    }
                    Keys k;
                    if (!Enum.TryParse<Keys>(t, true, out k)) return false;
                    vk = (uint)k;
                }
            }
            return vk != 0 && mods != 0;
        }
    }

    // ---------------------------------------------------------------- 热键输入框
    internal sealed class HotkeyBox : Control
    {
        public string Value = "Ctrl+F9";
        public event EventHandler Changed;
        public event EventHandler CaptureStart;   // 开始录入：先把已注册的热键挂起
        public event EventHandler CaptureEnd;

        private bool _capturing;
        private string _preview = "";

        public HotkeyBox()
        {
            SetStyle(ControlStyles.Selectable | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            Font = new Font(FontFamily.GenericSansSerif, 10f);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return true;
        }

        protected override void OnEnter(EventArgs e)
        {
            base.OnEnter(e);
            _capturing = true;
            _preview = "";
            if (CaptureStart != null) CaptureStart(this, EventArgs.Empty);
            Invalidate();
        }

        protected override void OnLeave(EventArgs e)
        {
            base.OnLeave(e);
            _capturing = false;
            _preview = "";
            if (CaptureEnd != null) CaptureEnd(this, EventArgs.Empty);
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            base.OnMouseDown(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            e.Handled = true;
            e.SuppressKeyPress = true;

            Keys k = e.KeyCode;

            // 只按了修饰键：先不提交，只显示预览，等真正的键
            if (k == Keys.ControlKey || k == Keys.ShiftKey || k == Keys.Menu
                || k == Keys.LWin || k == Keys.RWin)
            {
                _preview = ModPrefix(e.Modifiers);
                Invalidate();
                return;
            }

            // 必须带 Ctrl 或 Alt，否则会把普通按键抢走
            if ((e.Modifiers & (Keys.Control | Keys.Alt)) == 0) return;

            string name = k.ToString();
            if (name.Length == 2 && name[0] == 'D' && char.IsDigit(name[1])) name = name.Substring(1);

            Value = ModPrefix(e.Modifiers) + name;
            _preview = "";
            Invalidate();
            if (Changed != null) Changed(this, EventArgs.Empty);

            // 录完立刻失焦：否则一直显示"按下组合键"的输入态，看不到刚改成的键
            _capturing = false;
            Form owner = FindForm();
            if (owner != null) owner.ActiveControl = null;
            Invalidate();
        }

        private static string ModPrefix(Keys mods)
        {
            StringBuilder sb = new StringBuilder();
            if ((mods & Keys.Control) != 0) sb.Append("Ctrl+");
            if ((mods & Keys.Alt) != 0) sb.Append("Alt+");
            if ((mods & Keys.Shift) != 0) sb.Append("Shift+");
            return sb.ToString();
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
            if (!_capturing) return;
            _preview = ModPrefix(Control.ModifierKeys);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Color.White);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (Pen p = new Pen(ContainsFocus ? Color.FromArgb(0, 120, 215) : Color.FromArgb(190, 190, 195), 1f))
                g.DrawRectangle(p, r);

            string text = (_capturing && _preview.Length > 0) ? (_preview + "…") : Value;
            Color color = _capturing ? Color.FromArgb(0, 110, 200) : Color.FromArgb(32, 32, 36);
            using (SolidBrush b = new SolidBrush(color))
            using (StringFormat f = new StringFormat())
            {
                f.LineAlignment = StringAlignment.Center;
                f.Alignment = StringAlignment.Center;
                g.DrawString(text, Font, b, new RectangleF(0, 0, Width, Height), f);
            }
        }
    }

// ---------------------------------------------------------------- 触控小白点
    internal sealed class DotOverlay : Form
    {
        private readonly List<Point> _pts = new List<Point>();
        private readonly object _lock = new object();
        private readonly System.Windows.Forms.Timer _timer;

        public DotOverlay()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.Fuchsia;
            TransparencyKey = Color.Fuchsia;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);

            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 30;
            _timer.Tick += delegate { if (_pts.Count > 0) Invalidate(); };
            _timer.Start();
        }

        public static Rectangle Virtual()
        {
            int x = N.GetSystemMetrics(N.SM_XVIRTUALSCREEN);
            int y = N.GetSystemMetrics(N.SM_YVIRTUALSCREEN);
            int w = Math.Max(2, N.GetSystemMetrics(N.SM_CXVIRTUALSCREEN));
            int h = Math.Max(2, N.GetSystemMetrics(N.SM_CYVIRTUALSCREEN));
            return new Rectangle(x, y, w, h);
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00000020;   // WS_EX_TRANSPARENT
                cp.ExStyle |= 0x00080000;   // WS_EX_LAYERED
                cp.ExStyle |= 0x08000000;   // WS_EX_NOACTIVATE
                cp.ExStyle |= 0x00000080;   // WS_EX_TOOLWINDOW
                return cp;
            }
        }

        public void SetPoints(Point[] pts, int count)
        {
            lock (_lock)
            {
                _pts.Clear();
                for (int i = 0; i < count; i++) _pts.Add(new Point(pts[i].X - Bounds.X, pts[i].Y - Bounds.Y));
            }
        }

        public void ClearPoints()
        {
            lock (_lock)
            {
                _pts.Clear();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
            lock (_lock)
            {
                using (SolidBrush ring = new SolidBrush(Color.FromArgb(255, 245, 245, 248)))
                using (SolidBrush core = new SolidBrush(Color.FromArgb(255, 40, 110, 210)))
                {
                    for (int i = 0; i < _pts.Count; i++)
                    {
                        const int r = 12;
                        e.Graphics.FillEllipse(ring, _pts[i].X - r, _pts[i].Y - r, r * 2, r * 2);
                        e.Graphics.FillEllipse(core, _pts[i].X - (r - 4), _pts[i].Y - (r - 4), (r - 4) * 2, (r - 4) * 2);
                    }
                }
            }
        }
    }

    // ---------------------------------------------------------------- 主窗口
    internal sealed class MainForm : Form
    {
        private const int HotkeyId = 0x501;
        private const int TestHotkeyId = 0x502;
        // 连点两下后按住 = 落笔（轻点或快速点击都算“点”，不用一直按着）
        private const int TapMaxMs = 350;     // 单次“点”最长按住时间
        private const int TapGapMs = 700;     // 两次“点”之间允许的最长间隔
        private const int TapEngageMs = 160;  // 点完后按住多久算“按住不放”
        private const int TapSlopPx = 80;     // 一次“点”允许的小位移（屏幕像素）

        private readonly Config _cfg;
        private readonly Injector _inj = new Injector();
        private readonly PenInjector _pen = new PenInjector();
        private Pad _pad;
        private int _mode;   // 0 关闭 / 1 平板模式（触摸）/ 2 笔模式
        private bool _penButtonDown;
        private bool _lastPenDown;
        private bool _penLatched;      // 兼容模式：按压锁笔状态（true=保持落笔，直到下一次按压才抬起）
        private long _penLatchAt;      // 上次锁笔切换时间，用来防按键抖动
        private bool _penTapDown;      // 连点两下后按住：当前是否处于“按住不放 = 落笔”状态
        private int _tapCount;         // 已经完成的连续轻点次数
        private long _lastTapAt;       // 上一次“点”结束的时间
        private bool _lastTapWasButton; // 上一次“点”是快速按压（Button 1）还是轻点接触
        private bool _tapDownByTap;    // 当前落笔是由“点够两下后松指/按住”触发的（用于快速抬起时保留连点计数）
        private long _tapDownAt;       // 由“点”触发落笔的时间
        private long _holdStartAt;     // 从什么时候开始“按住不放”（接触开始/点结束/按键松开）
        private bool _touchWasActive;  // 上一帧是否有手指接触（用于识别轻点的开始/结束）
        private long _touchStartAt;    // 本次接触开始时间
        private int _touchStartX, _touchStartY;   // 本次接触开始时的屏幕坐标
        private bool _touchMoved;      // 本次接触是否已经移动超过轻点容差
        private bool _contactHadButton; // 本次接触期间有没有按过 Button 1
        private bool _btnPrev;         // 上一帧的 Button 1 状态
        private long _btnDownAt;       // Button 1 按下的时间
        private int _btnDownX, _btnDownY;  // Button 1 按下时的位置
        private bool _btnMoved;        // Button 1 按住期间是否移动超过容差

        private IntPtr _rawBuf = IntPtr.Zero;
        private int _rawBufSize;

        private readonly int[] _lcs = new int[Injector.Max];
        private readonly int[] _ids = new int[Injector.Max];
        private readonly int[] _xs = new int[Injector.Max];
        private readonly int[] _ys = new int[Injector.Max];
        private readonly int[] _pxs = new int[Injector.Max];
        private readonly int[] _pys = new int[Injector.Max];
        private readonly Point[] _dots = new Point[Injector.Max];

        private float _k = 1f;
        private ToolTip _tip;
        private Label _status;
        private Button _toggle;
        private HotkeyBox _hk;
        private Label _hint;
        private Label _device;
        private Label _note;
        private ComboBox _modeBox;
        private bool _uiSync;
        private NotifyIcon _tray;
        private ToolStripMenuItem _menuMode;
        private System.Windows.Forms.Timer _watch;
        private DotOverlay _overlay;
        private bool _testDots;
        private bool _exiting;
        private bool _balloonShown;

        public MainForm(Config cfg)
        {
            _cfg = cfg;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) _k = Math.Max(1f, g.DpiX / 96f);

            AutoScaleMode = AutoScaleMode.None;
            Text = "触控板平板 / 笔模式";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(248, 248, 250);
            ClientSize = new Size(S(420), S(332));

            _tip = new ToolTip();
            _tip.InitialDelay = 600;
            _tip.AutoPopDelay = 20000;
            _tip.ReshowDelay = 100;
            _tip.ShowAlways = true;

            Label title = AddLabel(16, 14, 360, 26, "触控板 → 平板 / 笔模式", 11.5f, FontStyle.Bold);
            title.ForeColor = Color.FromArgb(28, 28, 32);

            _status = AddLabel(16, 46, 320, 24, "已关闭", 9.5f, FontStyle.Bold);
            _status.ForeColor = Color.FromArgb(120, 120, 126);

            AddLabel(16, 82, 40, 24, "模式", 9f, FontStyle.Regular);
            _modeBox = new ComboBox();
            _modeBox.DropDownStyle = ComboBoxStyle.DropDownList;
            _modeBox.Bounds = new Rectangle(S(60), S(78), S(160), S(26));
            _modeBox.Font = new Font(FontFamily.GenericSansSerif, 9f);
            _modeBox.Items.Add("平板模式（触摸）");
            _modeBox.Items.Add("笔模式（悬停 / 落笔）");
            _modeBox.SelectedIndex = _cfg.PenMode ? 1 : 0;
            _modeBox.SelectedIndexChanged += delegate
            {
                if (_uiSync) return;
                _cfg.PenMode = _modeBox.SelectedIndex == 1;
                _cfg.Save();
                if (_mode != 0) SetMode(_cfg.PenMode ? 2 : 1);
                else UpdateUi();
            };
            Controls.Add(_modeBox);
            Label modeHint = AddLabel(228, 82, 176, 24, "笔：触摸=悬停，按压=落笔", 8.5f, FontStyle.Regular);
            modeHint.ForeColor = Color.Gray;

            _toggle = new Button();
            _toggle.Bounds = new Rectangle(S(16), S(114), S(388), S(46));
            _toggle.Text = "开启平板模式";
            _toggle.Font = new Font(FontFamily.GenericSansSerif, 10.5f, FontStyle.Bold);
            _toggle.Click += delegate { ToggleMode(); };
            Controls.Add(_toggle);

            AddLabel(16, 174, 44, 24, "热键", 9f, FontStyle.Regular);

            _hk = new HotkeyBox();
            _hk.Value = _cfg.Hotkey;
            _hk.Bounds = new Rectangle(S(62), S(172), S(150), S(28));
            _hk.Font = new Font(FontFamily.GenericSansSerif, 10f);
            _hk.Changed += delegate { ApplyHotkey(_hk.Value); };
            // 录入期间先注销热键，否则按下旧组合会先把模式切了
            _hk.CaptureStart += delegate { N.UnregisterHotKey(Handle, HotkeyId); };
            _hk.CaptureEnd += delegate { ApplyHotkey(_cfg.Hotkey); };
            Controls.Add(_hk);

            _hint = AddLabel(218, 174, 186, 24, "点框后按组合键", 8.5f, FontStyle.Regular);
            _hint.ForeColor = Color.Gray;

            AddButton(16, 212, 110, 32, "设置…", delegate { OpenSettings(); });

            _device = AddLabel(16, 252, 388, 22, "设备：检测中…", 8.5f, FontStyle.Regular);
            _device.ForeColor = Color.FromArgb(120, 120, 126);

            _note = AddLabel(16, 278, 388, 22, "", 8.5f, FontStyle.Regular);
            _note.ForeColor = Color.FromArgb(120, 120, 126);

            _tip.SetToolTip(_status, "热键或按钮切换。平板模式：触控板上的手指变成系统原生的触摸输入。\r\n笔模式：手指摸着触控板就是笔悬停，按下去（clickpad 按压）就是落笔。");
            _tip.SetToolTip(_modeBox, "平板模式：触摸输入（原来的行为）。\r\n笔模式：向系统注入合成笔——手指摸着触控板时笔悬停移动，按压触控板时落笔，松开回到悬停。");
            _tip.SetToolTip(_toggle, "开启当前选的模式。再次按下（或按热键）退出。");
            _tip.SetToolTip(_hk, "点一下输入框，然后直接按下新的组合键。必须带 Ctrl 或 Alt。");

            BuildTray();

            _watch = new System.Windows.Forms.Timer();
            _watch.Interval = 250;
            _watch.Tick += delegate { UpdateDots(); };
            _watch.Start();
        }

        private void BuildTray()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("显示窗口", null, delegate { ShowFromTray(); });
            menu.Items.Add(new ToolStripSeparator());
            _menuMode = new ToolStripMenuItem("开启平板模式", null, delegate { ToggleMode(); });
            menu.Items.Add(_menuMode);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出", null, delegate { ExitApp(); });

            _tray = new NotifyIcon();
            _tray.Icon = SystemIcons.Application;
            _tray.Text = "触控板平板 / 笔模式";
            _tray.ContextMenuStrip = menu;
            _tray.Visible = true;
            _tray.DoubleClick += delegate { ShowFromTray(); };
        }

        private void ShowFromTray()
        {
            Show();
            ShowInTaskbar = true;
            WindowState = FormWindowState.Normal;
            Activate();
        }

        private void HideToTray()
        {
            Hide();
            ShowInTaskbar = false;
            if (!_balloonShown)
            {
                _balloonShown = true;
                try
                {
                    _tray.ShowBalloonTip(1500, "触控板平板 / 笔模式",
                        "已缩到托盘，按 " + _cfg.Hotkey + " 仍可切换。", ToolTipIcon.Info);
                }
                catch { }
            }
        }

        private void ExitApp()
        {
            _exiting = true;
            Close();
        }

        private int S(int v)
        {
            return (int)Math.Round(v * _k);
        }

        private Label AddLabel(int x, int y, int w, int h, string text, float size, FontStyle style)
        {
            Label l = new Label();
            l.Bounds = new Rectangle(S(x), S(y), S(w), S(h));
            l.Text = text;
            l.AutoSize = false;
            l.Font = new Font(FontFamily.GenericSansSerif, size, style);
            l.ForeColor = Color.FromArgb(48, 48, 52);
            Controls.Add(l);
            return l;
        }

        private Button AddButton(int x, int y, int w, int h, string text, EventHandler onClick)
        {
            Button b = new Button();
            b.Bounds = new Rectangle(S(x), S(y), S(w), S(h));
            b.Text = text;
            b.Font = new Font(FontFamily.GenericSansSerif, 9f, FontStyle.Regular);
            b.Click += onClick;
            Controls.Add(b);
            return b;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            RegisterRawInput();
            ApplyHotkey(_cfg.Hotkey);
            _pad = FindPad();
            ApplyConfig();
        }

        private void RegisterRawInput()
        {
            N.RAWINPUTDEVICE[] devs = new N.RAWINPUTDEVICE[1];
            devs[0].UsagePage = 0x0D;
            devs[0].Usage = 0x05;
            devs[0].Flags = N.RIDEV_INPUTSINK;
            devs[0].Target = Handle;
            N.RegisterRawInputDevices(devs, 1, (uint)Marshal.SizeOf(typeof(N.RAWINPUTDEVICE)));
        }

        private Pad FindPad()
        {
            uint count = 0;
            uint itemSize = (uint)Marshal.SizeOf(typeof(N.RAWINPUTDEVICELIST));
            if (N.GetRawInputDeviceList(IntPtr.Zero, ref count, itemSize) != 0 || count == 0) return null;

            IntPtr list = Marshal.AllocHGlobal((int)(count * itemSize));
            try
            {
                uint got = N.GetRawInputDeviceList(list, ref count, itemSize);
                if (got == 0xFFFFFFFFu) return null;
                for (uint i = 0; i < got; i++)
                {
                    IntPtr entry = new IntPtr(list.ToInt64() + i * itemSize);
                    IntPtr handle = Marshal.ReadIntPtr(entry, 0);
                    uint type = (uint)Marshal.ReadInt32(entry, IntPtr.Size);
                    if (type != N.RIM_TYPEHID) continue;

                    IntPtr info = Marshal.AllocHGlobal(32);
                    try
                    {
                        Marshal.WriteInt32(info, 0, 32);
                        uint size = 32;
                        if (N.GetRawInputDeviceInfoW(handle, N.RIDI_DEVICEINFO, info, ref size) == 0xFFFFFFFFu) continue;
                        ushort page = (ushort)Marshal.ReadInt16(info, 20);
                        ushort usage = (ushort)Marshal.ReadInt16(info, 22);
                        if (page != 0x0D || usage != 0x05) continue;
                        Pad p = Ptp.Parse(handle);
                        if (p != null) return p;
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(info);
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(list);
            }
            return null;
        }

        private void ApplyHotkey(string text)
        {
            uint mods, vk;
            if (!Hotkey.TryParse(text, out mods, out vk))
            {
                _hint.Text = "热键无效：需要 Ctrl 或 Alt + 键";
                _hint.ForeColor = Color.Firebrick;
                return;
            }
            N.UnregisterHotKey(Handle, HotkeyId);
            if (!N.RegisterHotKey(Handle, HotkeyId, mods | N.MOD_NOREPEAT, vk))
            {
                _hint.Text = "热键被占用（err=" + Marshal.GetLastWin32Error() + "）";
                _hint.ForeColor = Color.Firebrick;
                return;
            }
            _cfg.Hotkey = text;
            _cfg.Save();
            _hk.Value = text;
            _hint.Text = "点框后按组合键";
            _hint.ForeColor = Color.Gray;
            UpdateUi();
        }

        public void ApplyConfig()
        {
            if (!_testDots) Blocker.Active = (_mode != 0) && (_cfg.BlockOthers || _mode == 2);
            UpdateUi();
            UpdateDots();
        }

        public bool TestDots
        {
            get { return _testDots; }
        }

        public void SetTestDots(bool on)
        {
            if (on == _testDots) { UpdateDots(); return; }

            if (on)
            {
                if (_mode == 1) _inj.ReleaseAll();     // 先把按着的手/笔松开，免得卡住
                else if (_mode == 2) _pen.ReleaseAll();
                ResetPenGesture();
                _testDots = true;

                // 测试期间屏蔽真实鼠标，唯一出口是全局 ESC
                bool esc = N.RegisterHotKey(Handle, TestHotkeyId, N.MOD_NOREPEAT, N.VK_ESCAPE);
                if (esc) Blocker.Active = true;
                UpdateDots();

                if (esc) Notify("测试死区", "手指放板上看落点。按 ESC 结束测试（鼠标已屏蔽）。");
                else Notify("测试死区", "ESC 被别的程序占用了，没法屏蔽鼠标。点“停止测试”结束。");
            }
            else
            {
                N.UnregisterHotKey(Handle, TestHotkeyId);
                _testDots = false;
                Blocker.Active = (_mode != 0) && (_cfg.BlockOthers || _mode == 2);
                UpdateDots();
            }
        }

        private void Notify(string title, string text)
        {
            if (_tray == null) return;
            try { _tray.ShowBalloonTip(4000, title, text, ToolTipIcon.Info); }
            catch { }
        }

        private void OpenSettings()
        {
            using (SettingsForm f = new SettingsForm(_cfg, this))
            {
                DialogResult r = f.ShowDialog(this);
                SetTestDots(false);
                if (r == DialogResult.OK)
                {
                    _cfg.Save();
                }
                else
                {
                    // 取消：把界面里改过的值退回磁盘上的版本
                    Config disk = Config.Load(_cfg.Path);
                    _cfg.CopyFrom(disk);
                }
                ApplyConfig();
            }
        }

        private void UpdateDots()
        {
            // 测试死区不经过小白点总开关：测试时只显示落点，不注入触摸
            bool want = _testDots || (_cfg.ShowDots && _mode != 0);
            if (want && _cfg.HideDotsFullscreen && ForegroundIsFullscreen()) want = false;

            if (want)
            {
                if (_overlay == null) _overlay = new DotOverlay();
                Rectangle v = DotOverlay.Virtual();
                if (_overlay.Bounds != v) _overlay.Bounds = v;
                if (!_overlay.Visible) _overlay.Show();
            }
            else if (_overlay != null && _overlay.Visible)
            {
                _overlay.ClearPoints();
                _overlay.Hide();
            }
        }

        private static bool ForegroundIsFullscreen()
        {
            IntPtr h = N.GetForegroundWindow();
            if (h == IntPtr.Zero) return false;
            N.RECT r;
            if (!N.GetWindowRect(h, out r)) return false;
            Screen s = Screen.FromHandle(h);
            if (s == null) return false;
            Rectangle b = s.Bounds;
            return r.Left <= b.Left && r.Top <= b.Top && r.Right >= b.Right && r.Bottom >= b.Bottom;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == N.WM_INPUT)
            {
                HandleRawInput(m.LParam);
                return;
            }
            if (m.Msg == N.WM_HOTKEY && m.WParam.ToInt32() == HotkeyId)
            {
                ToggleMode();
                return;
            }
            if (m.Msg == N.WM_HOTKEY && m.WParam.ToInt32() == TestHotkeyId)
            {
                SetTestDots(false);
                return;
            }
            base.WndProc(ref m);
        }

        private void HandleRawInput(IntPtr lParam)
        {
            uint header = (uint)Marshal.SizeOf(typeof(N.RAWINPUTHEADER));
            uint size = 0;
            N.GetRawInputData(lParam, N.RID_INPUT, IntPtr.Zero, ref size, header);
            if (size == 0) return;

            if (_rawBuf == IntPtr.Zero || _rawBufSize < (int)size)
            {
                if (_rawBuf != IntPtr.Zero) Marshal.FreeHGlobal(_rawBuf);
                _rawBuf = Marshal.AllocHGlobal((int)size);
                _rawBufSize = (int)size;
            }

            uint got = N.GetRawInputData(lParam, N.RID_INPUT, _rawBuf, ref size, header);
            if (got == 0 || got == 0xFFFFFFFFu) return;

            N.RAWINPUTHEADER h = (N.RAWINPUTHEADER)Marshal.PtrToStructure(_rawBuf, typeof(N.RAWINPUTHEADER));
            if (h.Type != N.RIM_TYPEHID) return;

            int off = Marshal.SizeOf(typeof(N.RAWINPUTHEADER));
            uint reportSize = (uint)Marshal.ReadInt32(_rawBuf, off);
            uint reportCount = (uint)Marshal.ReadInt32(_rawBuf, off + 4);
            if (reportSize == 0 || reportCount == 0) return;

            long start = _rawBuf.ToInt64() + off + 8;
            for (uint i = 0; i < reportCount; i++)
            {
                Process(h.Device, new IntPtr(start + i * reportSize), reportSize);
            }
        }

        private void Process(IntPtr device, IntPtr report, uint len)
        {
            if (_pad == null || _pad.Handle != device)
            {
                Pad p = Ptp.Parse(device);
                if (p == null) return;
                _pad = p;
                try { BeginInvoke((MethodInvoker)UpdateUi); }
                catch { }
            }

            _inj.MarkReport();
            _pen.MarkReport();

            int n = Ptp.ReadContacts(_pad, report, len, _lcs, _ids, _xs, _ys, Injector.Max);

            if (_mode == 2)
            {
                // 笔模式：触摸板上的接触 = 悬停；clickpad 的 Button 1 按下 = 落笔。
                // PenClickMode 决定落笔方式：0 按住才落笔 / 1 按一下锁定再按一下抬笔 / 2 连点两下后按住 = 落笔。
                int btn = Ptp.ReadButton(_pad, report, len);
                if (btn >= 0)
                {
                    bool nowDown = btn == 1;
                    if (_cfg.PenClickMode == 1)
                    {
                        long now = Time.Now;
                        if (nowDown && !_penButtonDown && now - _penLatchAt > 80)
                        {
                            _penLatched = !_penLatched;
                            _penLatchAt = now;
                        }
                    }
                    else
                    {
                        _penLatched = false;
                    }
                    _penButtonDown = nowDown;
                }

                if (n > 0)
                {
                    for (int i = 0; i < n; i++) Map(_xs[i], _ys[i], out _pxs[i], out _pys[i]);
                    if (_overlay != null && _overlay.Visible)
                    {
                        for (int i = 0; i < n; i++)
                        {
                            _dots[i].X = _pxs[i];
                            _dots[i].Y = _pys[i];
                        }
                        _overlay.SetPoints(_dots, n);
                    }
                }
                else if (_overlay != null && _overlay.Visible)
                {
                    _overlay.ClearPoints();
                }

                // 测试死区期间只画点，不注入笔
                if (_testDots) return;

                // 连点两下后按住 = 落笔（只看轻点/接触，不需要按压）
                if (_cfg.PenClickMode == 2) UpdateTapDrag(n > 0, Time.Now);
                else { _penTapDown = false; _tapDownByTap = false; _tapCount = 0; _touchWasActive = false; _btnPrev = _penButtonDown; }

                bool down;
                if (_cfg.PenClickMode == 1) down = _penLatched;
                else if (_cfg.PenClickMode == 2) down = _penTapDown || _penButtonDown;
                else down = _penButtonDown;

                if (n > 0)
                {
                    if (down) _pen.Press(_pxs[0], _pys[0]);
                    else _pen.Hover(_pxs[0], _pys[0]);
                }
                else
                {
                    // 没有触点：可能是 button-only 报文（按压时电容面没触点），也可能是手指离开了
                    if (down && _penButtonDown)
                    {
                        _pen.PressAtLast();
                    }
                    else
                    {
                        _pen.Leave();
                        if (_cfg.PenClickMode == 1) _penLatched = false;
                        if (_cfg.PenClickMode == 2) _penTapDown = false;
                    }
                }

                bool downNow = _pen.IsDown;
                if (downNow != _lastPenDown)
                {
                    _lastPenDown = downNow;
                    UpdateUi();
                }
                return;
            }

            if (n == 0)
            {
                // 这一帧一个接触中的触点都没有：立即全松，绝不能让下一次触摸续上上一次
                if (_mode == 1) _inj.ReleaseAll();
                if (_overlay != null && _overlay.Visible) _overlay.ClearPoints();
                return;
            }

            for (int i = 0; i < n; i++) Map(_xs[i], _ys[i], out _pxs[i], out _pys[i]);

            if (_overlay != null && _overlay.Visible)
            {
                for (int i = 0; i < n; i++)
                {
                    _dots[i].X = _pxs[i];
                    _dots[i].Y = _pys[i];
                }
                _overlay.SetPoints(_dots, n);
            }

            // 测试死区期间只画点，绝不真的注入触摸
            if (_mode != 1 || _testDots) return;

            _inj.Frame(n, _lcs, _ids, _xs, _ys, _pxs, _pys);
        }

        // 「连点两下后按住不放 = 落笔」的状态机（PenClickMode=2）。
        // “点”有两种，混着算也可以：
        //   · 轻点：手指快速接触一下触控板（<= TapMaxMs）、位移 <= TapSlopPx，没有按压 Button 1；
        //   · 快点：快速按压 Button 1 一下（<= TapMaxMs）、位移 <= TapSlopPx。
        // 点够两下之后再接触并按住 = 立刻落笔（马上移动也能画）；只点了一下后再按住不放，
        // 按住 >= TapEngageMs 也算落笔（按 Button 1 那一下除外，要够两下）。手指抬起即抬笔。
        // Button 1 按住仍然照常落笔，不受这个状态机影响。
        private void UpdateTapDrag(bool touching, long now)
        {
            bool btn = _penButtonDown;
            bool prevBtn = _btnPrev;

            // 1) Button 1 的按下/松开沿：快速点一下也算一次“点”
            if (btn && !prevBtn)
            {
                _btnDownAt = now;
                _btnMoved = false;
                if (touching) { _btnDownX = _pxs[0]; _btnDownY = _pys[0]; }
                else { _btnMoved = true; }   // 没有触点的 button-only 按压不算“点”
                _contactHadButton = true;
            }
            if (btn && touching && !_btnMoved)
            {
                int dx = _pxs[0] - _btnDownX;
                int dy = _pys[0] - _btnDownY;
                if (dx * dx + dy * dy > TapSlopPx * TapSlopPx) _btnMoved = true;
            }
            if (!btn && prevBtn)
            {
                if (!_btnMoved && now - _btnDownAt <= TapMaxMs) RegisterTap(now, touching, true);
                _holdStartAt = now;
            }
            _btnPrev = btn;

            // 2) 手指接触的起止：短促的轻点也记一次“点”
            if (touching && !_touchWasActive)
            {
                if (now - _lastTapAt > TapGapMs) _tapCount = 0;
                _touchStartAt = now;
                _touchStartX = _pxs[0];
                _touchStartY = _pys[0];
                _touchMoved = false;
                _contactHadButton = btn;
                _touchWasActive = true;
                _holdStartAt = now;
                // 已经点够两下：这一次手指一按住就立刻落笔，马上移动也能画
                if (_tapCount >= 2) { _penTapDown = true; _tapDownByTap = false; }
            }

            if (touching)
            {
                if (!_touchMoved)
                {
                    int dx = _pxs[0] - _touchStartX;
                    int dy = _pys[0] - _touchStartY;
                    if (dx * dx + dy * dy > TapSlopPx * TapSlopPx) _touchMoved = true;
                }
                // 点了一下之后按住不放：从“点结束 / 手指落下 / 按键松开”起算，按住 >= TapEngageMs 就落笔
                if (!_penTapDown && !btn && _tapCount >= 1
                    && (!_lastTapWasButton || _tapCount >= 2)
                    && now - _holdStartAt >= TapEngageMs)
                {
                    _penTapDown = true;
                    _tapDownByTap = false;
                }
            }
            else if (_touchWasActive)
            {
                // 手指抬起：短促、没怎么动、也没按过 Button 1 的接触算一次轻点
                if (!_penTapDown && !_contactHadButton && !_touchMoved && now - _touchStartAt <= TapMaxMs)
                    RegisterTap(now, false, false);
                else if (!_penTapDown && !_contactHadButton)
                    _tapCount = 0;
                if (_penTapDown)
                {
                    // 连点两下后刚松手就快速抬起（还没来得及“按住”）：保留“已点够两下”，下一次接触直接落笔
                    bool keepArmed = _tapDownByTap && _tapCount >= 2 && now - _tapDownAt <= TapMaxMs;
                    _penTapDown = false;
                    _tapDownByTap = false;
                    if (!keepArmed) _tapCount = 0;
                }
                _touchWasActive = false;
            }
        }

        private void RegisterTap(long now, bool touching, bool wasButton)
        {
            if (now - _lastTapAt > TapGapMs) _tapCount = 0;
            _tapCount++;
            if (_tapCount > 2) _tapCount = 2;
            _lastTapAt = now;
            _lastTapWasButton = wasButton;
            _holdStartAt = now;
            // 第二下是快速按压、松开时手指还按在板上：直接保持落笔（不用等 TapEngageMs），
            // 若马上抬指则上面的 keepArmed 会保留连点计数，下一次按住直接落笔。
            if (touching && _tapCount >= 2)
            {
                _penTapDown = true;
                _tapDownByTap = true;
                _tapDownAt = now;
            }
        }

        private Rectangle Target
        {
            get
            {
                Screen[] all = Screen.AllScreens;
                int i = _cfg.ScreenIndex;
                if (i < 0 || i >= all.Length) i = 0;
                return all[i].Bounds;
            }
        }

        private void Map(int rawX, int rawY, out int px, out int py)
        {
            Rectangle b = Target;
            if (_pad == null) { px = b.Left; py = b.Top; return; }

            double nx = (rawX - _pad.MinX) / (double)(_pad.MaxX - _pad.MinX);
            double ny = (rawY - _pad.MinY) / (double)(_pad.MaxY - _pad.MinY);
            if (nx < 0) nx = 0;
            if (nx > 1) nx = 1;
            if (ny < 0) ny = 0;
            if (ny > 1) ny = 1;

            // 活动区域：只取中间一块（默认整块）线性对应到屏幕，区域外的坐标贴到屏幕边缘。
            // 例如高度 90% 时，上下各 5% 被压到屏幕上、下边缘线上。
            nx = Shrink(nx, _cfg.AreaWidth);
            ny = Shrink(ny, _cfg.AreaHeight);

            px = b.Left + (int)Math.Round(nx * (b.Width - 1));
            py = b.Top + (int)Math.Round(ny * (b.Height - 1));
        }

        private static double Shrink(double n, double percent)
        {
            if (percent >= 100) return n;
            if (percent < 20) percent = 20;
            double w = percent / 100.0;
            double half = (1 - w) / 2;
            n = (n - half) / w;
            if (n < 0) return 0;
            if (n > 1) return 1;
            return n;
        }

        private int SelectedMode
        {
            get { return _cfg.PenMode ? 2 : 1; }
        }

        private void ResetPenGesture()
        {
            _penLatched = false;
            _penTapDown = false;
            _tapCount = 0;
            _lastTapAt = 0;
            _lastTapWasButton = false;
            _tapDownByTap = false;
            _tapDownAt = 0;
            _holdStartAt = 0;
            _touchWasActive = false;
            _touchMoved = false;
            _contactHadButton = false;
            _btnPrev = false;
            _btnDownAt = 0;
            _btnMoved = false;
            _penButtonDown = false;
            _lastPenDown = false;
        }

        private void ToggleMode()
        {
            SetMode(_mode == 0 ? SelectedMode : 0);
        }

        // mode: 0 关闭 / 1 平板模式（触摸）/ 2 笔模式（悬停 + 落笔）
        private void SetMode(int mode)
        {
            if (mode == _mode) return;

            // 先干净地退出当前模式
            if (_mode == 1)
            {
                _inj.ReleaseAll();
                _inj.Shutdown();
            }
            else if (_mode == 2)
            {
                _pen.ReleaseAll();
                _pen.Shutdown();
            }
            Blocker.Active = false;
            _mode = 0;
            ResetPenGesture();

            if (mode != 0)
            {
                // 顺序固定：先屏蔽其他指针，等系统装好钩子，再初始化注入
                // 笔模式始终屏蔽其他指针：否则触控板自带的鼠标会跟模拟笔/鼠标抢指针。
                if (_cfg.BlockOthers || mode == 2)
                {
                    Blocker.Active = true;
                    Thread.Sleep(30);
                }

                bool ok = mode == 1 ? _inj.Init() : _pen.Init();
                if (!ok)
                {
                    Blocker.Active = false;
                    string err = mode == 1 ? _inj.LastError : _pen.LastError;
                    UpdateUi();
                    _status.Text = (mode == 1 ? "触摸注入初始化失败：" : "笔注入初始化失败：") + err;
                    _status.ForeColor = Color.Firebrick;
                    return;
                }
                _mode = mode;
            }
            UpdateUi();
            UpdateDots();
        }

        private void UpdateUi()
        {
            _uiSync = true;
            if (_modeBox != null) _modeBox.SelectedIndex = _cfg.PenMode ? 1 : 0;
            _uiSync = false;

            if (_pad != null)
            {
                int contactCount = 0;
                if (_pad.ContactLink != null)
                    for (int i = 0; i < _pad.ContactLink.Length; i++) if (_pad.ContactLink[i]) contactCount++;
                _device.Text = "设备：" + _pad.ShortName + "　" + (_pad.MaxX - _pad.MinX + 1) + "×" + (_pad.MaxY - _pad.MinY + 1)
                    + "　触点 " + contactCount + "　按压 " + (_pad.HasButton ? "支持" : "不支持");
                _tip.SetToolTip(_device, "坐标范围 X " + _pad.MinX + "~" + _pad.MaxX
                    + "\r\n坐标范围 Y " + _pad.MinY + "~" + _pad.MaxY
                    + "\r\n按压（clickpad Button 1）：" + (_pad.HasButton ? "已报告，笔模式可以落笔" : "没报告，笔模式无法落笔")
                    + "\r\n设备路径：" + _pad.Name);
            }
            else
            {
                _device.Text = "设备：没找到精确式触控板";
                _tip.SetToolTip(_device, "系统里没有报告 Precision Touchpad（0x0D/0x05）的 HID 设备。");
            }

            Screen[] all = Screen.AllScreens;
            int si = _cfg.ScreenIndex;
            if (si < 0 || si >= all.Length) si = 0;
            Rectangle b = all[si].Bounds;
            string screenName = all[si].Primary ? "主显示器" : "显示器 " + (si + 1);
            _note.Text = "映射：" + screenName + " " + b.Width + "×" + b.Height
                + "　活动区域 " + _cfg.AreaWidth.ToString("0.#") + "% × " + _cfg.AreaHeight.ToString("0.#") + "%";
            _tip.SetToolTip(_note, "映射目标和活动区域都在「设置…」里改。\r\n映射：触控板线性对应所选屏幕，屏幕四边都能摸到。"
                + "\r\n活动区域：只取触控板中间这一块来对应整块屏幕，区域外的部分贴到屏幕边缘。");

            if (_mode == 1)
            {
                _status.Text = "平板模式 已开启";
                _status.ForeColor = Color.FromArgb(0, 140, 90);
                _toggle.Text = "关闭平板模式";
                Text = "触控板平板模式 — 运行中";
                if (_menuMode != null) _menuMode.Text = "关闭平板模式";
                if (_tray != null) _tray.Text = "触控板平板模式 · 运行中";
                _tip.SetToolTip(_status, "热键或按钮切换。平板模式：触控板上的手指变成系统原生的触摸输入。\r\n笔模式：手指摸着触控板就是笔悬停，按下去（clickpad 按压）就是落笔。");
            }
            else if (_mode == 2)
            {
                string tag = "";
                if (_cfg.PenClickMode == 1 && _penLatched) tag = "（锁定）";
                else if (_cfg.PenClickMode == 2 && _penTapDown && !_penButtonDown) tag = "（点按）";
                string clickModeText = _cfg.PenClickMode == 0 ? "按住才落笔，松开抬笔"
                    : _cfg.PenClickMode == 1 ? "按一下锁定落笔，再按一下抬笔"
                    : "连点两下后按住不放 = 落笔，抬手即抬笔（轻点，不用按压）";
                _status.Text = "笔模式 已开启 · " + (_pen.IsDown ? "落笔" : "悬停") + tag + (_pen.Fallback ? " · 鼠标兼容" : " · 合成笔");
                _status.ForeColor = Color.FromArgb(0, 140, 90);
                _toggle.Text = "关闭笔模式";
                Text = "触控板笔模式 — 运行中";
                if (_menuMode != null) _menuMode.Text = "关闭笔模式";
                if (_tray != null) _tray.Text = "触控板笔模式 · " + (_pen.IsDown ? "落笔" : "悬停");
                _tip.SetToolTip(_status, "笔模式：手指摸着触控板 = 笔悬停移动；按压触控板（clickpad）= 落笔；松开按压 = 抬笔回到悬停；手指离开 = 笔离开。"
                    + "\r\n落笔方式：" + clickModeText
                    + "\r\n当前引擎：" + _pen.Engine
                    + (_pen.Fallback ? "\r\n系统不允许创建合成笔设备，已用鼠标事件模拟（悬停=移动，落笔=左键）：应用看到的仍是鼠标，没有压感/倾斜。" : "\r\n原生合成笔：应用收到的是笔指针（PT_PEN），悬停/落笔/压感字段均可用。"));
            }
            else
            {
                string name = _cfg.PenMode ? "笔模式" : "平板模式";
                _status.Text = "已关闭";
                _status.ForeColor = Color.FromArgb(120, 120, 126);
                _toggle.Text = "开启" + name;
                Text = "触控板平板 / 笔模式";
                if (_menuMode != null) _menuMode.Text = "开启" + name;
                if (_tray != null) _tray.Text = "触控板平板 / 笔模式";
                _tip.SetToolTip(_status, "热键或按钮切换。平板模式：触控板上的手指变成系统原生的触摸输入。\r\n笔模式：手指摸着触控板就是笔悬停，按下去（clickpad 按压）就是落笔。");
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }

            if (_watch != null) _watch.Stop();
            N.UnregisterHotKey(Handle, HotkeyId);
            if (_mode == 1)
            {
                _inj.ReleaseAll();
                _inj.Shutdown();
            }
            else if (_mode == 2)
            {
                _pen.ReleaseAll();
                _pen.Shutdown();
            }
            Blocker.Active = false;
            if (_overlay != null)
            {
                _overlay.Hide();
                _overlay.Dispose();
                _overlay = null;
            }
            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
                _tray = null;
            }
            base.OnFormClosing(e);
        }
    }

    // ---------------------------------------------------------------- 设置窗口
    internal sealed class SettingsForm : Form
    {
        private readonly Config _cfg;
        private readonly MainForm _owner;
        private float _k = 1f;
        private ToolTip _tip;
        private ComboBox _screen;
        private NumericUpDown _areaW;
        private NumericUpDown _areaH;
        private CheckBox _dots;
        private CheckBox _dotsFull;
        private CheckBox _block;
        private ComboBox _penClickMode;
        private Button _test;
        private Label _testNote;
        private System.Windows.Forms.Timer _poll;
        private System.Windows.Forms.Timer _repeat;
        private bool _lastTest;
        private Keys _heldKey = Keys.None;

        public SettingsForm(Config cfg, MainForm owner)
        {
            _cfg = cfg;
            _owner = owner;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) _k = Math.Max(1f, g.DpiX / 96f);

            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;
            Text = "设置";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(248, 248, 250);
            ClientSize = new Size(S(440), S(650));

            _tip = new ToolTip();
            _tip.InitialDelay = 600;
            _tip.AutoPopDelay = 20000;
            _tip.ReshowDelay = 100;
            _tip.ShowAlways = true;

            // 映射
            GroupBox gm = AddGroup(12, 10, 416, 106, "映射");
            AddLabel(gm, 14, 32, 72, 22, "目标显示器", 9f);
            _screen = new ComboBox();
            _screen.DropDownStyle = ComboBoxStyle.DropDownList;
            _screen.Bounds = new Rectangle(S(92), S(28), S(308), S(26));
            _screen.Font = new Font(FontFamily.GenericSansSerif, 9f);
            Screen[] all = Screen.AllScreens;
            for (int i = 0; i < all.Length; i++)
            {
                Rectangle b = all[i].Bounds;
                _screen.Items.Add((all[i].Primary ? "主显示器  " : "显示器 " + (i + 1) + "  ") + b.Width + "×" + b.Height);
            }
            if (_screen.Items.Count > 0)
            {
                int si = _cfg.ScreenIndex;
                if (si < 0 || si >= _screen.Items.Count) si = 0;
                _screen.SelectedIndex = si;
                _screen.Enabled = _screen.Items.Count > 1;
            }
            _screen.SelectedIndexChanged += delegate { Live(); };
            gm.Controls.Add(_screen);

            Label mapNote = AddLabel(gm, 14, 62, 388, 22, "触控板的活动区域线性映射到该屏幕", 8.5f);
            mapNote.ForeColor = Color.Gray;

            _tip.SetToolTip(_screen, "触控板上任意位置的相对位置，直接对应所选屏幕上的同位置像素。\r\n"
                + "屏幕四边都能摸到。设置立即生效，不用重启模式。");
            _tip.SetToolTip(mapNote, "映射方式：X、Y 各自线性拉伸到屏幕宽高，不做等比留边，因此触控板的形状比例和屏幕不同也能满屏到达。");

            // 活动区域
            GroupBox ga = AddGroup(12, 124, 416, 196, "活动区域");
            AddLabel(ga, 14, 28, 44, 22, "宽度", 9f);
            _areaW = MakeNum(ga, 60, 26, _cfg.AreaWidth);
            Label wNote = AddLabel(ga, 150, 28, 250, 22, "%　横向，默认 100", 8.5f);
            wNote.ForeColor = Color.Gray;

            AddLabel(ga, 14, 64, 44, 22, "高度", 9f);
            _areaH = MakeNum(ga, 60, 62, _cfg.AreaHeight);
            Label hNote = AddLabel(ga, 150, 64, 250, 22, "%　纵向，默认 100", 8.5f);
            hNote.ForeColor = Color.Gray;

            Label areaNote = AddLabel(ga, 14, 96, 388, 20, "中间这块区域映射到整块屏幕，区域外的部分贴到屏幕边缘", 8.5f);
            areaNote.ForeColor = Color.Gray;

            _test = new Button();
            _test.Bounds = new Rectangle(S(14), S(126), S(110), S(30));
            _test.Text = "测试死区";
            _test.Font = new Font(FontFamily.GenericSansSerif, 9f);
            _test.Click += delegate { ToggleTest(); };
            ga.Controls.Add(_test);

            _testNote = AddLabel(ga, 132, 130, 270, 22, "", 8.5f);
            _testNote.ForeColor = Color.Gray;

            _tip.SetToolTip(_areaW, "横向有效宽度，占整块触控板的百分比。默认 100%。\r\n"
                + "设成 80：只取中间 80% 的宽度去对应整个屏幕宽度，左右各 10% 被压到屏幕左右边缘线上。\r\n可以输入小数。");
            _tip.SetToolTip(_areaH, "纵向有效高度，占整块触控板的百分比。默认 100%。\r\n"
                + "设成 90：只取中间 90% 的高度去对应整个屏幕高度，上下各 5% 被压到屏幕上、下边缘线上。\r\n可以输入小数。");
            _tip.SetToolTip(areaNote, "区域是居中的：设 90% 就是上下各裁 5%，不是只裁一边。\r\n"
                + "区域外的坐标不做缩放，直接钉在对应的屏幕边缘线上，所以手滑出区域外时指针贴着边不动，和摸到触控板边缘的手感一样。");
            _tip.SetToolTip(_test, "把手指放在板上就能看到它落在屏幕哪个位置，按当前宽度/高度换算。\r\n"
                + "一边调一边看，调完再关掉。\r\n测试期间不会真的去点屏幕，并且会屏蔽鼠标，只留 ESC 退出。");

            // 笔模式
            GroupBox gpb = AddGroup(12, 328, 416, 88, "笔模式");
            AddLabel(gpb, 14, 26, 64, 22, "落笔方式", 9f);
            _penClickMode = new ComboBox();
            _penClickMode.DropDownStyle = ComboBoxStyle.DropDownList;
            _penClickMode.Bounds = new Rectangle(S(82), S(22), S(320), S(26));
            _penClickMode.Font = new Font(FontFamily.GenericSansSerif, 9f);
            _penClickMode.Items.Add("按住才落笔，松开抬笔（常规）");
            _penClickMode.Items.Add("按一下锁定落笔，再按一下抬笔");
            _penClickMode.Items.Add("连点两下后按住不放，识别为落笔");
            _penClickMode.SelectedIndex = Math.Max(0, Math.Min(2, _cfg.PenClickMode));
            _penClickMode.SelectedIndexChanged += delegate { _cfg.PenClickMode = _penClickMode.SelectedIndex; Live(); };
            gpb.Controls.Add(_penClickMode);
            Label clickNote = AddLabel(gpb, 14, 56, 388, 22, "轻点两下后按住 = 落笔，抬手抬笔；不用按压，适合按压费劲的触控板", 8f);
            clickNote.ForeColor = Color.Gray;
            _tip.SetToolTip(_penClickMode, "笔模式下怎么算落笔：\r\n"
                + "1. 按住才落笔：按住触控板（Button 1）才画，松开就抬笔（常规）。\r\n"
                + "2. 按一下锁定：第一次按压开始落笔并保持，松手后继续画；下一次按压才抬笔。\r\n"
                + "3. 连点两下后按住不放：轻点两下（或快速双击两下）触控板，然后把手指按住（不动或移动）= 落笔；手指抬起 = 抬笔。\r\n"
                + "   判定很宽松：一次点 ≤0.35 秒、位移 80px 内、两下间隔 ≤0.7 秒都算；点够两下后一按住就落笔，只点一下后按住约 0.16 秒也会落笔。\r\n"
                + "前两种适合按压力度大的触控板；第三种不用一直按压。");
            _tip.SetToolTip(clickNote, "锁笔时主窗口状态栏显示「落笔（锁定）」，连点按住时显示「落笔（点按）」。\r\n只影响笔模式；平板模式不受影响。");

            // 小白点
            GroupBox gd = AddGroup(12, 424, 416, 86, "触控小白点");
            _dots = new CheckBox();
            _dots.Bounds = new Rectangle(S(14), S(22), S(388), S(24));
            _dots.Text = "显示触控小白点";
            _dots.Font = new Font(FontFamily.GenericSansSerif, 9f);
            _dots.Checked = _cfg.ShowDots;
            _dots.CheckedChanged += delegate { SyncControls(); Live(); };
            gd.Controls.Add(_dots);

            _dotsFull = new CheckBox();
            _dotsFull.Bounds = new Rectangle(S(28), S(50), S(374), S(24));
            _dotsFull.Text = "全屏时不显示（全屏游戏/视频里不画）";
            _dotsFull.Font = new Font(FontFamily.GenericSansSerif, 9f);
            _dotsFull.Checked = _cfg.HideDotsFullscreen;
            _dotsFull.CheckedChanged += delegate { _cfg.HideDotsFullscreen = _dotsFull.Checked; Live(); };
            gd.Controls.Add(_dotsFull);

            _tip.SetToolTip(_dots, "平板 / 笔模式下触摸时显示小白点。默认关。\r\n「测试死区」不受这个开关影响，测试时照样显示。");
            _tip.SetToolTip(_dotsFull, "前台窗口铺满整块屏幕时（全屏游戏、全屏视频）自动收起小白点。\r\n"
                + "浮动层会强制桌面窗口管理器做额外合成，全屏时可能掉帧。");

            // 指针
            GroupBox gp = AddGroup(12, 518, 416, 76, "指针");
            _block = new CheckBox();
            _block.Bounds = new Rectangle(S(14), S(24), S(388), S(24));
            _block.Text = "平板模式屏蔽其他指针（笔模式始终屏蔽）";
            _block.Font = new Font(FontFamily.GenericSansSerif, 9f);
            _block.Checked = _cfg.BlockOthers;
            _block.CheckedChanged += delegate { _cfg.BlockOthers = _block.Checked; Live(); };
            gp.Controls.Add(_block);

            _tip.SetToolTip(_block, "开启后，进入平板模式时会装一个底层鼠标钩子，把真实的鼠标移动、点击、"
                + "以及触控板自带的指针输入全部吞掉，只放过本程序注入的触摸 / 笔。\r\n"
                + "笔模式会始终开启屏蔽：否则触控板自带的鼠标会跟模拟笔（或鼠标兼容回退）抢指针。\r\n"
                + "平板模式下关闭后，鼠标和模拟触摸并存。");

            AddButton(12, 602, 110, 32, "保存", delegate { OnSave(); });
            AddButton(132, 602, 110, 32, "取消", delegate { DialogResult = DialogResult.Cancel; Close(); });

            _poll = new System.Windows.Forms.Timer();
            _poll.Interval = 200;
            _poll.Tick += delegate
            {
                bool now = _owner != null && _owner.TestDots;
                if (now != _lastTest)
                {
                    _lastTest = now;
                    if (!now && _owner == null) return;
                    UpdateTestNote();
                }
            };
            _poll.Start();

            SyncControls();
        }

        private NumericUpDown MakeNum(Control parent, int x, int y, double value)
        {
            NumericUpDown n = new NumericUpDown();
            n.Bounds = new Rectangle(S(x), S(y), S(80), S(26));
            n.Font = new Font(FontFamily.GenericSansSerif, 9f);
            n.DecimalPlaces = 1;
            n.Minimum = 20m;
            n.Maximum = 100m;
            n.Increment = 1m;
            n.Value = ClampD(value, 20, 100);
            n.ValueChanged += delegate { Live(); };
            parent.Controls.Add(n);
            return n;
        }

        private static bool IsArrow(Keys k)
        {
            return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            // 测试死区时鼠标被屏蔽，用方向键调活动区域
            if (_owner != null && _owner.TestDots && IsArrow(e.KeyCode))
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                if (_heldKey == e.KeyCode) return;   // 系统自动重复不管，自己控节奏
                _heldKey = e.KeyCode;
                StepArea(e.KeyCode, 1);

                if (_repeat == null)
                {
                    _repeat = new System.Windows.Forms.Timer();
                    _repeat.Tick += delegate
                    {
                        if (_heldKey == Keys.None) { _repeat.Stop(); return; }
                        StepArea(_heldKey, 1);
                    };
                }
                _repeat.Stop();
                _repeat.Interval = 400;   // 先等一下，再开始连发
                _repeat.Start();
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (e.KeyCode == _heldKey)
            {
                _heldKey = Keys.None;
                if (_repeat != null) { _repeat.Stop(); _repeat.Interval = 100; }
            }
            base.OnKeyUp(e);
        }

        private void StepArea(Keys key, decimal step)
        {
            if (_repeat != null && _repeat.Interval != 100) _repeat.Interval = 100;   // 连发节奏

            if (key == Keys.Up || key == Keys.Down)
            {
                decimal v = _areaH.Value + (key == Keys.Up ? step : -step);
                if (v < _areaH.Minimum) v = _areaH.Minimum;
                if (v > _areaH.Maximum) v = _areaH.Maximum;
                _areaH.Value = v;
            }
            else
            {
                decimal v = _areaW.Value + (key == Keys.Right ? step : -step);
                if (v < _areaW.Minimum) v = _areaW.Minimum;
                if (v > _areaW.Maximum) v = _areaW.Maximum;
                _areaW.Value = v;
            }
            Live();
        }

        private void SyncControls()
        {
            _cfg.ShowDots = _dots.Checked;
            _cfg.HideDotsFullscreen = _dotsFull.Checked;
            _dotsFull.Enabled = _dots.Checked;
            if (!_dots.Checked) _test.Enabled = true;   // 按钮仍可点，点了给提示
            UpdateTestNote();
        }

        private void ToggleTest()
        {
            if (_owner == null) return;
            _owner.SetTestDots(!_owner.TestDots);
            _lastTest = _owner.TestDots;
            UpdateTestNote();
            Activate();   // 焦点留在设置窗口里
        }

        private void UpdateTestNote()
        {
            if (_owner != null && _owner.TestDots)
            {
                _test.Text = "停止测试";
                _testNote.Text = "测试中：ESC 结束，↑↓ 高度 ←→ 宽度";
                _testNote.ForeColor = Color.FromArgb(0, 140, 90);
            }
            else
            {
                _test.Text = "测试死区";
                if (_testNote.ForeColor == Color.FromArgb(0, 140, 90))
                {
                    _testNote.Text = "";
                    _testNote.ForeColor = Color.Gray;
                }
            }
        }

        private void Live()
        {
            if (_areaW != null) _cfg.AreaWidth = (double)_areaW.Value;
            if (_areaH != null) _cfg.AreaHeight = (double)_areaH.Value;
            if (_screen != null && _screen.Items.Count > 0) _cfg.ScreenIndex = _screen.SelectedIndex;
            if (_dots != null) _cfg.ShowDots = _dots.Checked;
            if (_dotsFull != null) _cfg.HideDotsFullscreen = _dotsFull.Checked;
            if (_block != null) _cfg.BlockOthers = _block.Checked;
            if (_penClickMode != null) _cfg.PenClickMode = Math.Max(0, Math.Min(2, _penClickMode.SelectedIndex));
            if (_owner != null) _owner.ApplyConfig();
        }

        private static decimal ClampD(double v, int lo, int hi)
        {
            if (v < lo) v = lo;
            if (v > hi) v = hi;
            return (decimal)Math.Round(v, 1);
        }

        private int S(int v)
        {
            return (int)Math.Round(v * _k);
        }

        private GroupBox AddGroup(int x, int y, int w, int h, string text)
        {
            GroupBox g = new GroupBox();
            g.Bounds = new Rectangle(S(x), S(y), S(w), S(h));
            g.Text = text;
            g.Font = new Font(FontFamily.GenericSansSerif, 9f);
            g.ForeColor = Color.FromArgb(70, 70, 78);
            Controls.Add(g);
            return g;
        }

        private Label AddLabel(Control parent, int x, int y, int w, int h, string text, float size)
        {
            Label l = new Label();
            l.Bounds = new Rectangle(S(x), S(y), S(w), S(h));
            l.Text = text;
            l.AutoSize = false;
            l.Font = new Font(FontFamily.GenericSansSerif, size);
            l.ForeColor = Color.FromArgb(48, 48, 52);
            parent.Controls.Add(l);
            return l;
        }

        private Button AddButton(int x, int y, int w, int h, string text, EventHandler onClick)
        {
            Button b = new Button();
            b.Bounds = new Rectangle(S(x), S(y), S(w), S(h));
            b.Text = text;
            b.Font = new Font(FontFamily.GenericSansSerif, 9f);
            b.Click += onClick;
            Controls.Add(b);
            return b;
        }

        private void OnSave()
        {
            Live();
            if (_owner != null) _owner.SetTestDots(false);
            _cfg.Save();
            DialogResult = DialogResult.OK;
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_poll != null) { _poll.Stop(); _poll.Dispose(); _poll = null; }
            if (_repeat != null) { _repeat.Stop(); _repeat.Dispose(); _repeat = null; }
            if (_owner != null) _owner.SetTestDots(false);
            base.OnFormClosing(e);
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            N.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string dir = AppDomain.CurrentDomain.BaseDirectory;
            Config cfg = Config.Load(Path.Combine(dir, "TouchTab.ini"));

            bool openSettings = false;
            foreach (string a in Environment.GetCommandLineArgs())
                if (string.Equals(a, "--settings", StringComparison.OrdinalIgnoreCase)) openSettings = true;

            N.timeBeginPeriod(1);
            try
            {
                if (openSettings) Application.Run(new SettingsForm(cfg, null));
                else Application.Run(new MainForm(cfg));
            }
            finally
            {
                N.timeEndPeriod(1);
            }
        }
    }
}
