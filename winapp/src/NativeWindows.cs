using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;

namespace FreefallWindows
{
    public struct DisplaySpec
    {
        public uint Id;
        public int X;
        public int Y;
        public int Width;
        public int Height;
        public bool IsPrimary;
    }

    public struct WindowSpec
    {
        public IntPtr Hwnd;
        public uint Pid;
        public ulong StartTime;
        public string Title;
        public string ExeName;
        public string ClassName;
        public Rectangle Bounds;
        public bool OnScreen;
        public IntPtr CoreHwnd;
    }

    public struct TargetBinding
    {
        public uint Pid;
        public ulong StartTime;
        public string Name;
    }

    public struct AxItem
    {
        public int N;
        public string Role;
        public string Title;
        public string Label;
        public string Placeholder;
        public string Id;
        public string Value;
        public bool Enabled;
        public string Help;
        public string Ancestor;
        public string Dialog;
        public int X, Y, W, H;
        public Rectangle ScreenRect;
        public AutomationElement Live;
    }

    public enum UserInputKind { MouseMove, MouseDown, MouseUp, Scroll, KeyDown, KeyUp }

    public struct RawUserEvent
    {
        public UserInputKind Kind;
        public bool IsEscape;
        public int Vk;
        public long Tag;
        public double Timestamp;
        public int X, Y;
    }

    public static class Win32Native
    {
        public const long EVENT_TAG = 0x05C7D1FEL;
        public static readonly IntPtr EXTRA_TAG = new IntPtr(0x05C7D1FE);

        public const int WH_KEYBOARD_LL = 13;
        public const int WH_MOUSE_LL = 14;

        public const int WM_KEYDOWN = 0x0100;
        public const int WM_KEYUP = 0x0101;
        public const int WM_CHAR = 0x0102;
        public const int WM_SYSKEYDOWN = 0x0104;
        public const int WM_SYSKEYUP = 0x0105;
        public const int WM_MOUSEMOVE = 0x0200;
        public const int WM_LBUTTONDOWN = 0x0201;
        public const int WM_LBUTTONUP = 0x0202;
        public const int WM_RBUTTONDOWN = 0x0204;
        public const int WM_RBUTTONUP = 0x0205;
        public const int WM_MBUTTONDOWN = 0x0207;
        public const int WM_MBUTTONUP = 0x0208;
        public const int WM_MOUSEWHEEL = 0x020A;
        public const int WM_XBUTTONDOWN = 0x020B;
        public const int WM_XBUTTONUP = 0x020C;
        public const int WM_MOUSEHWHEEL = 0x020E;
        public const int WM_HOTKEY = 0x0312;

        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_LAYERED = 0x00080000;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public const uint WDA_NONE = 0x00000000;
        public const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;

        public const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        public const int DWMWA_CLOAKED = 14;

        public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        public static extern bool SetProcessDpiAwarenessContext(IntPtr dpiContext);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        public static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern IntPtr WindowFromPoint(POINT Point);

        [DllImport("user32.dll")]
        public static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);

        [DllImport("user32.dll")]
        public static extern bool ScreenToClient(IntPtr hWnd, ref POINT lpPoint);

        [DllImport("user32.dll")]
        public static extern bool PostMessageW(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        public static extern uint MapVirtualKeyW(uint uCode, uint uMapType);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool EnumChildWindows(IntPtr hWndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowTextW(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassNameW(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        public static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

        [DllImport("user32.dll")]
        public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

        [DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

        [DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr OpenProcess(uint processAccess, bool bInheritHandle, uint processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetProcessTimes(IntPtr hProcess, out FILETIME lpCreationTime, out FILETIME lpExitTime, out FILETIME lpKernelTime, out FILETIME lpUserTime);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool QueryFullProcessImageNameW(IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref uint lpdwSize);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookExW(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr GetModuleHandleW(string lpModuleName);

        [DllImport("user32.dll")]
        public static extern int GetMessageW(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

        [DllImport("user32.dll")]
        public static extern bool TranslateMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        public static extern IntPtr DispatchMessageW(ref MSG lpMsg);

        [DllImport("user32.dll")]
        public static extern bool PostThreadMessageW(uint idThread, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll")]
        public static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        public static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO lpgui);

        public delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        public struct FILETIME { public uint dwLowDateTime; public uint dwHighDateTime; }

        [StructLayout(LayoutKind.Sequential)]
        public struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public POINT pt;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MSLLHOOKSTRUCT
        {
            public POINT pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct GUITHREADINFO
        {
            public int cbSize;
            public int flags;
            public IntPtr hwndActive;
            public IntPtr hwndFocus;
            public IntPtr hwndCapture;
            public IntPtr hwndMenuOwner;
            public IntPtr hwndMoveSize;
            public IntPtr hwndCaret;
            public RECT rcCaret;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT
        {
            public uint type;
            public InputUnion U;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        public static void EnsureDpiAware()
        {
            try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } // PER_MONITOR_AWARE_V2
            catch { try { SetProcessDPIAware(); } catch { } }
        }

        public static Point SafeCursorPosition()
        {
            POINT pt;
            if (GetCursorPos(out pt)) return new Point(pt.X, pt.Y);
            var primary = Screen.PrimaryScreen;
            if (primary != null)
                return new Point(primary.Bounds.Left + primary.Bounds.Width / 2, primary.Bounds.Top + primary.Bounds.Height / 2);
            return new Point(640, 360);
        }

        public static List<DisplaySpec> GetDisplays()
        {
            var screens = Screen.AllScreens;
            var list = new List<DisplaySpec>();
            var ordered = screens.OrderBy(s => !s.Primary).ThenBy(s => s.Bounds.Left).ThenBy(s => s.Bounds.Top).ToList();
            for (int i = 0; i < ordered.Count; i++)
            {
                var s = ordered[i];
                list.Add(new DisplaySpec
                {
                    Id = (uint)(i + 1),
                    X = s.Bounds.Left,
                    Y = s.Bounds.Top,
                    Width = s.Bounds.Width,
                    Height = s.Bounds.Height,
                    IsPrimary = s.Primary
                });
            }
            if (list.Count == 0)
            {
                list.Add(new DisplaySpec { Id = 1, X = 0, Y = 0, Width = 1920, Height = 1080, IsPrimary = true });
            }
            return list;
        }

        public static ulong? GetProcessStartTime(uint pid)
        {
            if (pid == 0) return null;
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                FILETIME c, e, k, u;
                if (!GetProcessTimes(h, out c, out e, out k, out u)) return null;
                return ((ulong)c.dwHighDateTime << 32) | c.dwLowDateTime;
            }
            finally
            {
                CloseHandle(h);
            }
        }

        public static string GetProcessImagePath(uint pid)
        {
            if (pid == 0) return null;
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                var sb = new StringBuilder(1024);
                uint sz = (uint)sb.Capacity;
                if (QueryFullProcessImageNameW(h, 0, sb, ref sz)) return sb.ToString();
                return null;
            }
            finally
            {
                CloseHandle(h);
            }
        }

        public static string GetWindowTitle(IntPtr hwnd)
        {
            var sb = new StringBuilder(512);
            GetWindowTextW(hwnd, sb, sb.Capacity);
            return sb.ToString();
        }

        public static string GetWindowClass(IntPtr hwnd)
        {
            var sb = new StringBuilder(256);
            GetClassNameW(hwnd, sb, sb.Capacity);
            return sb.ToString();
        }

        public static List<WindowSpec> EnumerateTopWindows()
        {
            uint ownPid = (uint)Process.GetCurrentProcess().Id;
            var list = new List<WindowSpec>();
            EnumWindows((hwnd, lparam) =>
            {
                if (!IsWindowVisible(hwnd)) return true;
                uint pid;
                GetWindowThreadProcessId(hwnd, out pid);
                if (pid == 0 || pid == ownPid) return true;

                int cloaked = 0;
                DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out cloaked, sizeof(int));
                bool iconic = IsIconic(hwnd);

                RECT r;
                if (DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out r, Marshal.SizeOf(typeof(RECT))) != 0)
                {
                    if (!GetWindowRect(hwnd, out r)) return true;
                }

                string cls = GetWindowClass(hwnd);
                string img = GetProcessImagePath(pid) ?? "";
                string exe = Path.GetFileNameWithoutExtension(img);
                IntPtr coreHwnd = hwnd;

                if (cls == "ApplicationFrameWindow" && string.Equals(exe, "ApplicationFrameHost", StringComparison.OrdinalIgnoreCase))
                {
                    uint childFoundPid = 0;
                    IntPtr childFoundHwnd = IntPtr.Zero;
                    EnumChildWindows(hwnd, (ch, _) =>
                    {
                        if (GetWindowClass(ch) == "Windows.UI.Core.CoreWindow")
                        {
                            uint cpid;
                            GetWindowThreadProcessId(ch, out cpid);
                            if (cpid != 0 && cpid != pid)
                            {
                                childFoundPid = cpid;
                                childFoundHwnd = ch;
                                return false;
                            }
                        }
                        return true;
                    }, IntPtr.Zero);
                    if (childFoundPid != 0)
                    {
                        pid = childFoundPid;
                        coreHwnd = childFoundHwnd;
                        img = GetProcessImagePath(pid) ?? "";
                        exe = Path.GetFileNameWithoutExtension(img);
                    }
                }

                ulong? st = GetProcessStartTime(pid);
                if (!st.HasValue) return true;

                var bounds = new Rectangle(r.Left, r.Top, Math.Max(0, r.Right - r.Left), Math.Max(0, r.Bottom - r.Top));
                bool onScreen = cloaked == 0 && !iconic && bounds.Width > 0 && bounds.Height > 0;

                list.Add(new WindowSpec
                {
                    Hwnd = hwnd,
                    CoreHwnd = coreHwnd,
                    Pid = pid,
                    StartTime = st.Value,
                    Title = GetWindowTitle(hwnd),
                    ExeName = exe,
                    ClassName = cls,
                    Bounds = bounds,
                    OnScreen = onScreen
                });
                return true;
            }, IntPtr.Zero);
            return list;
        }

        private static readonly HashSet<string> ShellClasses = new HashSet<string>(StringComparer.Ordinal)
        {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "#32769"
        };

        public static List<string> ListShareableApps()
        {
            var wins = EnumerateTopWindows();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var w in wins)
            {
                if (!w.OnScreen) continue;
                if (ShellClasses.Contains(w.ClassName)) continue;
                if (string.IsNullOrWhiteSpace(w.ExeName)) continue;
                if (string.Equals(w.ExeName, "WindowsTerminal", StringComparison.OrdinalIgnoreCase)) continue;
                if (string.Equals(w.ExeName, "ApplicationFrameHost", StringComparison.OrdinalIgnoreCase)) continue;
                names.Add(w.ExeName);
            }
            return names.OrderBy(s => s, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static TargetBinding? FindTargetApp(string appName, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(appName))
            {
                error = "Choose an app to share in Private mode.";
                return null;
            }
            string stem = Path.GetFileNameWithoutExtension(appName.Trim());
            if (string.Equals(stem, "WindowsTerminal", StringComparison.OrdinalIgnoreCase))
            {
                error = "Private mode cannot share Windows Terminal because its tabs can hold other programs. Start a shell in conhost.exe instead.";
                return null;
            }
            if (string.Equals(stem, "ApplicationFrameHost", StringComparison.OrdinalIgnoreCase))
            {
                error = "Private mode cannot share ApplicationFrameHost. Pick the Store app itself (e.g. Notepad or CalculatorApp).";
                return null;
            }
            var wins = EnumerateTopWindows();
            foreach (var w in wins)
            {
                if (w.OnScreen && string.Equals(w.ExeName, stem, StringComparison.OrdinalIgnoreCase))
                {
                    return new TargetBinding { Pid = w.Pid, StartTime = w.StartTime, Name = w.ExeName };
                }
            }
            error = string.Format("No visible window of \"{0}\" is on screen. Open it first.", appName);
            return null;
        }

        public static string FrontmostAppName(TargetBinding? privateTarget)
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero) return null;
            uint pid;
            GetWindowThreadProcessId(fg, out pid);
            if (pid == 0) return null;
            string cls = GetWindowClass(fg);
            string img = GetProcessImagePath(pid) ?? "";
            string exe = Path.GetFileNameWithoutExtension(img);
            if (cls == "ApplicationFrameWindow" && string.Equals(exe, "ApplicationFrameHost", StringComparison.OrdinalIgnoreCase))
            {
                EnumChildWindows(fg, (ch, _) =>
                {
                    if (GetWindowClass(ch) == "Windows.UI.Core.CoreWindow")
                    {
                        uint cpid;
                        GetWindowThreadProcessId(ch, out cpid);
                        if (cpid != 0 && cpid != pid) { pid = cpid; return false; }
                    }
                    return true;
                }, IntPtr.Zero);
                img = GetProcessImagePath(pid) ?? "";
                exe = Path.GetFileNameWithoutExtension(img);
            }
            if (privateTarget.HasValue)
            {
                var t = privateTarget.Value;
                var st = GetProcessStartTime(pid);
                if (pid != t.Pid || st != t.StartTime) return null;
            }
            return string.IsNullOrWhiteSpace(exe) ? null : exe;
        }
    }

    /// Secure credential storage using Windows DPAPI (CurrentUser scope), mirror of macOS KeychainStore.
    /// Keys are encrypted with the logged-in Windows user's DPAPI master key and never stored in plain text.
    public static class CredentialVault
    {
        private static string VaultPath
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Freefall");
                Directory.CreateDirectory(dir);
                return Path.Combine(dir, "keys.dpapi");
            }
        }

        private static readonly object Sync = new object();

        private static Dictionary<string, string> LoadMap()
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(VaultPath)) return dict;
                byte[] enc = File.ReadAllBytes(VaultPath);
                byte[] dec = ProtectedData.Unprotect(enc, Encoding.UTF8.GetBytes("ai.freefall.app.v1"), DataProtectionScope.CurrentUser);
                string raw = Encoding.UTF8.GetString(dec);
                foreach (var line in raw.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int idx = line.IndexOf('=');
                    if (idx > 0)
                    {
                        string k = line.Substring(0, idx).Trim();
                        string v = Encoding.UTF8.GetString(Convert.FromBase64String(line.Substring(idx + 1).Trim()));
                        if (!string.IsNullOrEmpty(v)) dict[k] = v;
                    }
                }
            }
            catch { }
            return dict;
        }

        private static bool SaveMap(Dictionary<string, string> dict)
        {
            try
            {
                var sb = new StringBuilder();
                foreach (var kv in dict)
                {
                    if (!string.IsNullOrWhiteSpace(kv.Value))
                    {
                        sb.Append(kv.Key).Append('=').Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(kv.Value))).Append('\n');
                    }
                }
                byte[] plain = Encoding.UTF8.GetBytes(sb.ToString());
                byte[] enc = ProtectedData.Protect(plain, Encoding.UTF8.GetBytes("ai.freefall.app.v1"), DataProtectionScope.CurrentUser);
                File.WriteAllBytes(VaultPath, enc);
                return true;
            }
            catch { return false; }
        }

        public static bool Has(string account)
        {
            if (string.IsNullOrWhiteSpace(account)) return false;
            lock (Sync)
            {
                var map = LoadMap();
                if (map.ContainsKey(account) && !string.IsNullOrWhiteSpace(map[account])) return true;
            }
            string env = Environment.GetEnvironmentVariable(account);
            return !string.IsNullOrWhiteSpace(env);
        }

        public static string Read(string account)
        {
            if (string.IsNullOrWhiteSpace(account)) return null;
            lock (Sync)
            {
                var map = LoadMap();
                string v;
                if (map.TryGetValue(account, out v) && !string.IsNullOrWhiteSpace(v)) return v;
            }
            string env = Environment.GetEnvironmentVariable(account);
            return string.IsNullOrWhiteSpace(env) ? null : env;
        }

        public static bool Save(string value, string account)
        {
            if (string.IsNullOrWhiteSpace(account) || string.IsNullOrWhiteSpace(value)) return false;
            lock (Sync)
            {
                var map = LoadMap();
                map[account.Trim()] = value.Trim();
                return SaveMap(map);
            }
        }

        public static List<string> Accounts()
        {
            lock (Sync)
            {
                return LoadMap().Keys.ToList();
            }
        }

        public static Dictionary<string, string> KeysFor(IEnumerable<string> accounts)
        {
            var res = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in accounts)
            {
                string v = Read(a);
                if (!string.IsNullOrWhiteSpace(v)) res[a] = v;
            }
            return res;
        }
    }

    /// Screen capture engine: full screen or Private-mode window compositing on black, downscaled to max 1920 edge, JPEG encoded, change-gated.
    public sealed class ScreenCaptureEngine
    {
        private byte[] _lastSmallGray;
        private byte[] _lastJpeg;
        private DateTime _lastSentAt = DateTime.MinValue;

        public struct CapturedShot
        {
            public byte[] Jpeg;
            public int Width;
            public int Height;
            public uint DisplayId;
            public Rectangle Region;
            public int WindowCount;
            public int[] ChangedRect;
        }

        public CapturedShot? Capture(bool privateMode, TargetBinding? target, uint preferredDisplayId, bool forceHeartbeat)
        {
            var displays = Win32Native.GetDisplays();
            DisplaySpec disp = displays[0];
            if (preferredDisplayId > 0)
            {
                var found = displays.FirstOrDefault(d => d.Id == preferredDisplayId);
                if (found.Width > 0) disp = found;
            }
            else if (!privateMode)
            {
                Point pt = Win32Native.SafeCursorPosition();
                foreach (var d in displays)
                {
                    if (pt.X >= d.X && pt.X < d.X + d.Width && pt.Y >= d.Y && pt.Y < d.Y + d.Height)
                    {
                        disp = d;
                        break;
                    }
                }
            }

            Rectangle region = new Rectangle(disp.X, disp.Y, disp.Width, disp.Height);
            int windowCount = 0;

            if (privateMode)
            {
                if (!target.HasValue) return null;
                var t = target.Value;
                if (Win32Native.GetProcessStartTime(t.Pid) != t.StartTime) return null;

                var wins = Win32Native.EnumerateTopWindows()
                    .Where(w => w.Pid == t.Pid && w.StartTime == t.StartTime && w.OnScreen)
                    .Reverse() // bottom-to-top paint order
                    .ToList();
                if (wins.Count == 0) return null;
                windowCount = wins.Count;

                // Pick display holding largest intersection of topmost window
                var topWin = wins[wins.Count - 1];
                long bestArea = -1;
                foreach (var d in displays)
                {
                    var dr = new Rectangle(d.X, d.Y, d.Width, d.Height);
                    var inter = Rectangle.Intersect(dr, topWin.Bounds);
                    long area = (long)Math.Max(0, inter.Width) * Math.Max(0, inter.Height);
                    if (area > bestArea) { bestArea = area; disp = d; }
                }
                region = new Rectangle(disp.X, disp.Y, disp.Width, disp.Height);

                using (var composite = new Bitmap(region.Width, region.Height, PixelFormat.Format24bppRgb))
                {
                    using (var g = Graphics.FromImage(composite))
                    {
                        g.Clear(Color.Black);
                        foreach (var w in wins)
                        {
                            var inter = Rectangle.Intersect(region, w.Bounds);
                            if (inter.Width <= 0 || inter.Height <= 0) continue;
                            using (var winBmp = new Bitmap(Math.Max(1, w.Bounds.Width), Math.Max(1, w.Bounds.Height), PixelFormat.Format24bppRgb))
                            {
                                bool captured = false;
                                using (var wg = Graphics.FromImage(winBmp))
                                {
                                    IntPtr hdc = wg.GetHdc();
                                    try
                                    {
                                        // PW_RENDERFULLCONTENT = 2
                                        captured = Win32Native.PrintWindow(w.Hwnd, hdc, 2);
                                    }
                                    finally
                                    {
                                        wg.ReleaseHdc(hdc);
                                    }
                                    if (!captured)
                                    {
                                        try { wg.CopyFromScreen(w.Bounds.Left, w.Bounds.Top, 0, 0, w.Bounds.Size, CopyPixelOperation.SourceCopy); captured = true; }
                                        catch { }
                                    }
                                }
                                if (captured && Win32Native.GetProcessStartTime(w.Pid) == t.StartTime)
                                {
                                    g.DrawImage(winBmp, w.Bounds.Left - region.Left, w.Bounds.Top - region.Top);
                                }
                            }
                        }
                    }
                    return EncodeAndGate(composite, disp.Id, region, windowCount, forceHeartbeat);
                }
            }
            else
            {
                using (var bmp = new Bitmap(region.Width, region.Height, PixelFormat.Format24bppRgb))
                {
                    using (var g = Graphics.FromImage(bmp))
                    {
                        try
                        {
                            g.CopyFromScreen(region.Left, region.Top, 0, 0, region.Size, CopyPixelOperation.SourceCopy);
                        }
                        catch
                        {
                            g.Clear(Color.FromArgb(40, 44, 52));
                        }
                    }
                    return EncodeAndGate(bmp, disp.Id, region, 0, forceHeartbeat);
                }
            }
        }

        private CapturedShot? EncodeAndGate(Bitmap raw, uint displayId, Rectangle region, int windowCount, bool forceHeartbeat)
        {
            int maxEdge = 1920;
            int w = raw.Width, h = raw.Height;
            if (w > maxEdge || h > maxEdge)
            {
                double scale = Math.Min((double)maxEdge / w, (double)maxEdge / h);
                w = Math.Max(1, (int)Math.Round(w * scale));
                h = Math.Max(1, (int)Math.Round(h * scale));
            }

            Bitmap scaled = (w == raw.Width && h == raw.Height) ? raw : new Bitmap(raw, new Size(w, h));
            try
            {
                // Downsample 64x36 grid for fast change detection
                int gw = 64, gh = 36;
                byte[] grid = new byte[gw * gh];
                int minX = gw, minY = gh, maxX = -1, maxY = -1;
                bool changed = _lastSmallGray == null || _lastSmallGray.Length != grid.Length;

                using (var thumb = new Bitmap(scaled, new Size(gw, gh)))
                {
                    for (int y = 0; y < gh; y++)
                    {
                        for (int x = 0; x < gw; x++)
                        {
                            Color c = thumb.GetPixel(x, y);
                            byte lum = (byte)((c.R * 77 + c.G * 150 + c.B * 29) >> 8);
                            int idx = y * gw + x;
                            grid[idx] = lum;
                            if (!changed && Math.Abs(lum - _lastSmallGray[idx]) > 6)
                            {
                                if (x < minX) minX = x;
                                if (y < minY) minY = y;
                                if (x > maxX) maxX = x;
                                if (y > maxY) maxY = y;
                            }
                        }
                    }
                }

                int[] changedRect;
                if (changed)
                {
                    changedRect = new[] { 0, 0, w, h };
                }
                else if (maxX >= minX)
                {
                    changed = true;
                    int rx = minX * w / gw;
                    int ry = minY * h / gh;
                    int rw = Math.Min(w - rx, (maxX - minX + 1) * w / gw + 16);
                    int rh = Math.Min(h - ry, (maxY - minY + 1) * h / gh + 16);
                    changedRect = new[] { rx, ry, rw, rh };
                }
                else
                {
                    changedRect = new int[0];
                }

                var now = DateTime.UtcNow;
                if (!changed && !forceHeartbeat && (now - _lastSentAt).TotalSeconds < 2.0)
                {
                    return null;
                }

                byte[] jpeg;
                if (!changed && _lastJpeg != null)
                {
                    jpeg = _lastJpeg;
                }
                else
                {
                    jpeg = EncodeJpeg(scaled, 75L);
                    _lastJpeg = jpeg;
                    _lastSmallGray = grid;
                }
                _lastSentAt = now;

                return new CapturedShot
                {
                    Jpeg = jpeg,
                    Width = w,
                    Height = h,
                    DisplayId = displayId,
                    Region = region,
                    WindowCount = windowCount,
                    ChangedRect = changedRect
                };
            }
            finally
            {
                if (!ReferenceEquals(scaled, raw)) scaled.Dispose();
            }
        }

        public static byte[] BlankGrayJpeg(int width, int height)
        {
            using (var bmp = new Bitmap(Math.Max(16, width), Math.Max(16, height), PixelFormat.Format24bppRgb))
            {
                using (var g = Graphics.FromImage(bmp)) g.Clear(Color.FromArgb(217, 217, 217));
                return EncodeJpeg(bmp, 70L);
            }
        }

        private static byte[] EncodeJpeg(Bitmap bmp, long quality)
        {
            var encoder = ImageCodecInfo.GetImageDecoders().FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);
            using (var ms = new MemoryStream())
            {
                if (encoder != null)
                {
                    var ep = new EncoderParameters(1);
                    ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
                    bmp.Save(ms, encoder, ep);
                }
                else
                {
                    bmp.Save(ms, ImageFormat.Jpeg);
                }
                return ms.ToArray();
            }
        }
    }

    /// UI Automation reader and background executor (never reads or touches password fields).
    public sealed class UiaBridge
    {
        private static readonly HashSet<string> ShellClasses = new HashSet<string>(StringComparer.Ordinal)
        {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "#32769"
        };

        public static string MapRole(ControlType ct)
        {
            if (ct == ControlType.Button || ct == ControlType.SplitButton) return "button";
            if (ct == ControlType.Edit) return "field";
            if (ct == ControlType.Document) return "document";
            if (ct == ControlType.Hyperlink) return "link";
            if (ct == ControlType.TabItem) return "tab";
            if (ct == ControlType.MenuItem) return "menuitem";
            if (ct == ControlType.DataItem) return "cell";
            if (ct == ControlType.ListItem || ct == ControlType.TreeItem) return "row";
            if (ct == ControlType.CheckBox) return "checkbox";
            if (ct == ControlType.RadioButton) return "radio";
            if (ct == ControlType.ComboBox) return "combobox";
            if (ct == ControlType.Slider || ct == ControlType.Spinner) return "slider";
            if (ct == ControlType.Text) return "text";
            if (ct == ControlType.Image) return "image";
            if (ct == ControlType.Window) return "window";
            return "group";
        }

        private static readonly HashSet<string> ActionableRoles = new HashSet<string>(StringComparer.Ordinal)
        {
            "button", "field", "document", "link", "tab", "menuitem", "cell", "row", "checkbox", "radio", "combobox", "slider"
        };

        public List<Rectangle> GetSecureFieldRects(uint pid)
        {
            var rects = new List<Rectangle>();
            try
            {
                var wins = Win32Native.EnumerateTopWindows().Where(w => w.Pid == pid && w.OnScreen).ToList();
                foreach (var w in wins)
                {
                    var root = AutomationElement.FromHandle(w.CoreHwnd);
                    if (root == null) continue;
                    CollectSecureRects(root, rects, 0);
                }
            }
            catch { }
            return rects;
        }

        private void CollectSecureRects(AutomationElement el, List<Rectangle> outRects, int depth)
        {
            if (depth > 25 || outRects.Count > 64) return;
            try
            {
                var cur = el.Current;
                if (cur.IsPassword)
                {
                    var r = cur.BoundingRectangle;
                    if (!r.IsEmpty && r.Width > 0 && r.Height > 0)
                        outRects.Add(new Rectangle((int)r.Left, (int)r.Top, (int)r.Width, (int)r.Height));
                    return; // never descend under password fields
                }
                var walker = TreeWalker.ControlViewWalker;
                var child = walker.GetFirstChild(el);
                int count = 0;
                while (child != null && count < 150)
                {
                    count++;
                    CollectSecureRects(child, outRects, depth + 1);
                    child = walker.GetNextSibling(child);
                }
            }
            catch { }
        }

        public List<AxItem> ReadElements(TargetBinding? target, Rectangle region, int frameW, int frameH, out bool truncated)
        {
            truncated = false;
            var items = new List<AxItem>();
            var wins = Win32Native.EnumerateTopWindows();
            List<WindowSpec> targetWins;

            if (target.HasValue)
            {
                var t = target.Value;
                if (Win32Native.GetProcessStartTime(t.Pid) != t.StartTime) return items;
                targetWins = wins.Where(w => w.Pid == t.Pid && w.StartTime == t.StartTime && w.OnScreen).ToList();
                bool hasFolder = targetWins.Any(w => w.ClassName == "CabinetWClass" || w.ClassName == "ExploreWClass");
                if (hasFolder) targetWins = targetWins.Where(w => !ShellClasses.Contains(w.ClassName)).ToList();
            }
            else
            {
                IntPtr fg = Win32Native.GetForegroundWindow();
                targetWins = wins.Where(w => w.Hwnd == fg && w.OnScreen).ToList();
            }

            int visited = 0;
            foreach (var w in targetWins)
            {
                try
                {
                    var root = AutomationElement.FromHandle(w.CoreHwnd);
                    if (root == null) continue;
                    WalkElement(root, w.Pid, region, frameW, frameH, null, null, items, ref visited, 0);
                }
                catch { }
                if (items.Count >= 150) { truncated = true; break; }
            }

            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                it.N = i + 1;
                items[i] = it;
            }
            return items;
        }

        private void WalkElement(AutomationElement el, uint ownerPid, Rectangle region, int frameW, int frameH,
            string nearestNamedAncestor, string dialogCtx, List<AxItem> items, ref int visited, int depth)
        {
            if (depth > 30 || visited > 1500 || items.Count >= 150) return;
            visited++;

            AutomationElement.AutomationElementInformation cur;
            try { cur = el.Current; }
            catch { return; }

            if (cur.IsPassword) return; // Never read or list password fields or their children
            if (cur.ProcessId != 0 && (uint)cur.ProcessId != ownerPid) return;

            string role = MapRole(cur.ControlType);
            string name = (cur.Name ?? "").Trim();
            string help = (cur.HelpText ?? "").Trim();
            string autoId = (cur.AutomationId ?? "").Trim();
            string cls = (cur.ClassName ?? "").Trim();

            bool isDialog = cls == "#32770";
            if (!isDialog && cur.ControlType == ControlType.Window)
            {
                try
                {
                    object wpObj;
                    if (el.TryGetCurrentPattern(WindowPattern.Pattern, out wpObj))
                        isDialog = ((WindowPattern)wpObj).Current.IsModal;
                }
                catch { }
            }
            string nextDialog = dialogCtx;
            if (isDialog && !string.IsNullOrEmpty(name)) nextDialog = name;

            var br = cur.BoundingRectangle;
            if (!br.IsEmpty && br.Width > 1 && br.Height > 1 && ActionableRoles.Contains(role))
            {
                double sx = (double)frameW / Math.Max(1, region.Width);
                double sy = (double)frameH / Math.Max(1, region.Height);
                int fx = (int)Math.Round((br.Left - region.Left) * sx);
                int fy = (int)Math.Round((br.Top - region.Top) * sy);
                int fw = (int)Math.Round(br.Width * sx);
                int fh = (int)Math.Round(br.Height * sy);

                if (fx + fw > 0 && fy + fh > 0 && fx < frameW && fy < frameH)
                {
                    string val = null;
                    if (cur.ControlType == ControlType.Edit || cur.ControlType == ControlType.ComboBox)
                    {
                        try
                        {
                            object vpObj;
                            if (el.TryGetCurrentPattern(ValuePattern.Pattern, out vpObj))
                            {
                                string rawVal = ((ValuePattern)vpObj).Current.Value ?? "";
                                if (rawVal.Length > 200) rawVal = rawVal.Substring(0, 200);
                                val = rawVal;
                            }
                        }
                        catch { }
                    }

                    items.Add(new AxItem
                    {
                        Role = role,
                        Title = string.IsNullOrEmpty(name) ? null : name,
                        Label = string.IsNullOrEmpty(help) ? null : help,
                        Id = string.IsNullOrEmpty(autoId) ? null : autoId,
                        Value = val,
                        Enabled = cur.IsEnabled,
                        Help = string.IsNullOrEmpty(help) ? null : help,
                        Ancestor = string.IsNullOrEmpty(name) ? nearestNamedAncestor : null,
                        Dialog = nextDialog,
                        X = Math.Max(0, fx),
                        Y = Math.Max(0, fy),
                        W = Math.Max(1, fw),
                        H = Math.Max(1, fh),
                        ScreenRect = new Rectangle((int)br.Left, (int)br.Top, (int)br.Width, (int)br.Height),
                        Live = el
                    });
                }
            }

            string nextAncestor = (!string.IsNullOrEmpty(name) && role != "window") ? name : nearestNamedAncestor;
            var walker = TreeWalker.ControlViewWalker;
            AutomationElement child = null;
            try { child = walker.GetFirstChild(el); } catch { }
            while (child != null && items.Count < 150 && visited <= 1500)
            {
                WalkElement(child, ownerPid, region, frameW, frameH, nextAncestor, nextDialog, items, ref visited, depth + 1);
                try { child = walker.GetNextSibling(child); } catch { break; }
            }
        }

        public bool ReadFocusedElement(TargetBinding? privateTarget, out string role, out string title, out string dialog)
        {
            role = null; title = null; dialog = null;
            try
            {
                var focused = AutomationElement.FocusedElement;
                if (focused == null) return false;
                var cur = focused.Current;
                if (cur.IsPassword) return false;
                if (privateTarget.HasValue)
                {
                    if ((uint)cur.ProcessId != privateTarget.Value.Pid) return false;
                    if (Win32Native.GetProcessStartTime((uint)cur.ProcessId) != privateTarget.Value.StartTime) return false;
                }
                role = MapRole(cur.ControlType);
                title = (cur.Name ?? "").Trim();
                if (string.IsNullOrEmpty(title)) title = (cur.HelpText ?? "").Trim();
                if (string.IsNullOrEmpty(title)) title = (cur.AutomationId ?? "").Trim();
                return !string.IsNullOrEmpty(role);
            }
            catch { return false; }
        }

        public string ActOnElement(AxItem item, string verb, string text, bool backgroundMode, out string error)
        {
            error = null;
            if (item.Live == null) { error = "stale_target"; return null; }
            try
            {
                var cur = item.Live.Current;
                if (cur.IsPassword) { error = "bad_command: secure text fields are never read or typed by element"; return null; }
                if (!cur.IsEnabled && verb != "focus") { error = "element_disabled"; return null; }

                if (backgroundMode)
                {
                    bool stealsFocus = verb == "focus" || (verb == "press" && (item.Role == "field" || item.Role == "combobox" || item.Role == "document"));
                    if (stealsFocus)
                    {
                        error = "background_focus: focusing would steal the foreground in Background mode; use coordinates or Drive mode";
                        return null;
                    }
                }

                if (verb == "focus")
                {
                    item.Live.SetFocus();
                    return "ax-focus";
                }
                if (verb == "type")
                {
                    object vpObj;
                    if (item.Live.TryGetCurrentPattern(ValuePattern.Pattern, out vpObj))
                    {
                        var vp = (ValuePattern)vpObj;
                        if (vp.Current.IsReadOnly) { error = "bad_command: the field is read-only"; return null; }
                        string existing = vp.Current.Value ?? "";
                        vp.SetValue(existing + (text ?? ""));
                        return "ax-value";
                    }
                    error = "bad_command: element takes no text";
                    return null;
                }
                if (verb == "press")
                {
                    object pat;
                    if (item.Live.TryGetCurrentPattern(InvokePattern.Pattern, out pat))
                    {
                        ((InvokePattern)pat).Invoke();
                        return "ax-press";
                    }
                    if (item.Live.TryGetCurrentPattern(TogglePattern.Pattern, out pat))
                    {
                        ((TogglePattern)pat).Toggle();
                        return "ax-press";
                    }
                    if (item.Live.TryGetCurrentPattern(SelectionItemPattern.Pattern, out pat))
                    {
                        ((SelectionItemPattern)pat).Select();
                        return "ax-press";
                    }
                    if (item.Live.TryGetCurrentPattern(ExpandCollapsePattern.Pattern, out pat))
                    {
                        ((ExpandCollapsePattern)pat).Expand();
                        return "ax-press";
                    }
                    if (item.Role == "field" || item.Role == "combobox" || item.Role == "document")
                    {
                        item.Live.SetFocus();
                        return "ax-focus";
                    }
                    error = "bad_command: element has no press action";
                    return null;
                }
                error = "bad_command: unknown element action";
                return null;
            }
            catch (Exception ex)
            {
                error = "stale_target: " + ex.Message;
                return null;
            }
        }
    }

    /// Input executor for Drive mode (SendInput tagged with EVENT_TAG + 15ms typing gap + modifier guard)
    /// and Background mode (window messages posted directly to target windows without moving the cursor).
    public sealed class WindowsInputExecutor
    {
        private readonly HashSet<string> _heldKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _heldButtons = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static readonly Dictionary<string, ushort> VkMap = BuildVkMap();
        private static readonly HashSet<ushort> ExtendedVks = new HashSet<ushort>
        {
            0x2D, 0x2E, 0x24, 0x23, 0x21, 0x22, 0x25, 0x26, 0x27, 0x28, 0x90, 0x2C, 0x91, 0x5B, 0x5C, 0xA3, 0xA5
        };

        private static Dictionary<string, ushort> BuildVkMap()
        {
            var d = new Dictionary<string, ushort>(StringComparer.OrdinalIgnoreCase);
            for (char c = 'a'; c <= 'z'; c++) d[c.ToString()] = (ushort)char.ToUpperInvariant(c);
            for (char c = '0'; c <= '9'; c++) d[c.ToString()] = (ushort)c;
            d["="] = 0xBB; d["+"] = 0xBB; d["-"] = 0xBD; d["["] = 0xDB; d["]"] = 0xDD;
            d["'"] = 0xDE; d[";"] = 0xBA; d["\\"] = 0xDC; d[","] = 0xBC; d["/"] = 0xBF;
            d["."] = 0xBE; d["`"] = 0xC0;
            d["return"] = 0x0D; d["enter"] = 0x0D; d["tab"] = 0x09; d["space"] = 0x20;
            d["delete"] = 0x08; d["backspace"] = 0x08; d["escape"] = 0x1B; d["esc"] = 0x1B;
            d["forwarddelete"] = 0x2E; d["home"] = 0x24; d["end"] = 0x23;
            d["pageup"] = 0x21; d["pagedown"] = 0x22;
            d["left"] = 0x25; d["up"] = 0x26; d["right"] = 0x27; d["down"] = 0x28;
            d["capslock"] = 0x14;
            for (int i = 1; i <= 12; i++) d["f" + i] = (ushort)(0x6F + i);
            d["cmd"] = 0x5B; d["win"] = 0x5B; d["command"] = 0x5B; d["super"] = 0x5B;
            d["shift"] = 0xA0; d["option"] = 0xA4; d["alt"] = 0xA4;
            d["control"] = 0xA2; d["ctrl"] = 0xA2;
            d["rightcmd"] = 0x5C; d["rightshift"] = 0xA1; d["rightoption"] = 0xA5; d["rightcontrol"] = 0xA3;
            return d;
        }

        public List<string> HeldItems
        {
            get
            {
                lock (_heldKeys)
                {
                    return _heldKeys.Concat(_heldButtons.Select(b => "mouse:" + b)).ToList();
                }
            }
        }

        public bool UserHoldsModifier()
        {
            int[] modVks = { 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0x5B, 0x5C };
            string[] modNames = { "shift", "rightshift", "control", "rightcontrol", "option", "rightoption", "cmd", "rightcmd" };
            for (int i = 0; i < modVks.Length; i++)
            {
                lock (_heldKeys)
                {
                    if (_heldKeys.Contains(modNames[i])) continue;
                }
                if ((Win32Native.GetAsyncKeyState(modVks[i]) & 0x8000) != 0) return true;
            }
            return false;
        }

        private static void NormalizeVirtual(double x, double y, out int nx, out int ny)
        {
            int left = Win32Native.GetSystemMetrics(76);
            int top = Win32Native.GetSystemMetrics(77);
            int width = Win32Native.GetSystemMetrics(78);
            int height = Win32Native.GetSystemMetrics(79);
            nx = width <= 1 ? 0 : Math.Max(0, Math.Min(65535, (int)Math.Round((x - left) * 65535.0 / (width - 1))));
            ny = height <= 1 ? 0 : Math.Max(0, Math.Min(65535, (int)Math.Round((y - top) * 65535.0 / (height - 1))));
        }

        private static Win32Native.INPUT MakeMouse(uint flags, int dx = 0, int dy = 0, uint data = 0)
        {
            var inp = new Win32Native.INPUT { type = 0 };
            inp.U.mi = new Win32Native.MOUSEINPUT
            {
                dx = dx, dy = dy, mouseData = data, dwFlags = flags, time = 0, dwExtraInfo = Win32Native.EXTRA_TAG
            };
            return inp;
        }

        private static Win32Native.INPUT MakeKey(ushort vk, ushort scan, uint flags)
        {
            var inp = new Win32Native.INPUT { type = 1 };
            inp.U.ki = new Win32Native.KEYBDINPUT
            {
                wVk = vk, wScan = scan, dwFlags = flags, time = 0, dwExtraInfo = Win32Native.EXTRA_TAG
            };
            return inp;
        }

        private static Win32Native.INPUT MakeVk(ushort vk, bool up)
        {
            ushort scan = (ushort)(Win32Native.MapVirtualKeyW(vk, 0) & 0xFF);
            uint flags = up ? 0x0002u : 0u;
            if (ExtendedVks.Contains(vk)) flags |= 0x0001u;
            return MakeKey(vk, scan, flags);
        }

        private static bool DispatchInputs(params Win32Native.INPUT[] inputs)
        {
            if (inputs == null || inputs.Length == 0) return true;
            uint sent = Win32Native.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Win32Native.INPUT)));
            return sent == inputs.Length;
        }

        public List<string> ReleaseAll()
        {
            var released = new List<string>();
            List<string> keys, btns;
            lock (_heldKeys)
            {
                keys = _heldKeys.ToList();
                btns = _heldButtons.ToList();
                _heldKeys.Clear();
                _heldButtons.Clear();
            }
            foreach (var b in btns)
            {
                uint flag = b == "right" ? 0x0010u : b == "middle" ? 0x0040u : 0x0004u;
                DispatchInputs(MakeMouse(flag));
                released.Add("mouse:" + b);
            }
            foreach (var k in keys)
            {
                ushort vk;
                if (VkMap.TryGetValue(k, out vk))
                {
                    DispatchInputs(MakeVk(vk, true));
                    released.Add(k);
                }
            }
            return released;
        }

        public bool DriveMove(double x, double y, out string error)
        {
            error = null;
            if (UserHoldsModifier()) { error = "refused while user holds a modifier key"; return false; }
            int nx, ny;
            NormalizeVirtual(x, y, out nx, out ny);
            if (!DispatchInputs(MakeMouse(0x0001u | 0x8000u | 0x4000u, nx, ny)))
            {
                error = "SendInput failed (target window may be elevated)";
                return false;
            }
            return true;
        }

        public bool DriveClick(double x, double y, string button, int count, out string error)
        {
            if (!DriveMove(x, y, out error)) return false;
            uint down = button == "right" ? 0x0008u : button == "middle" ? 0x0020u : 0x0002u;
            uint up = button == "right" ? 0x0010u : button == "middle" ? 0x0040u : 0x0004u;
            for (int i = 0; i < count; i++)
            {
                if (i > 0) Thread.Sleep(45);
                if (!DispatchInputs(MakeMouse(down), MakeMouse(up)))
                {
                    error = "SendInput click failed";
                    return false;
                }
            }
            return true;
        }

        public bool DriveDrag(double x1, double y1, double x2, double y2, out string error)
        {
            if (!DriveMove(x1, y1, out error)) return false;
            lock (_heldKeys) { _heldButtons.Add("left"); }
            if (!DispatchInputs(MakeMouse(0x0002u))) { ReleaseAll(); error = "SendInput drag down failed"; return false; }
            int steps = 12;
            for (int i = 1; i <= steps; i++)
            {
                Thread.Sleep(12);
                double px = x1 + (x2 - x1) * i / steps;
                double py = y1 + (y2 - y1) * i / steps;
                if (!DriveMove(px, py, out error)) { ReleaseAll(); return false; }
            }
            DispatchInputs(MakeMouse(0x0004u));
            lock (_heldKeys) { _heldButtons.Remove("left"); }
            return true;
        }

        public bool DriveScroll(double x, double y, int dx, int dy, out string error)
        {
            if (!DriveMove(x, y, out error)) return false;
            var list = new List<Win32Native.INPUT>();
            if (dy != 0) list.Add(MakeMouse(0x0800u, 0, 0, unchecked((uint)(dy * 120))));
            if (dx != 0) list.Add(MakeMouse(0x1000u, 0, 0, unchecked((uint)(-dx * 120))));
            if (list.Count > 0 && !DispatchInputs(list.ToArray()))
            {
                error = "SendInput scroll failed";
                return false;
            }
            return true;
        }

        public bool DrivePress(string[] keys, out string error)
        {
            error = null;
            if (UserHoldsModifier()) { error = "refused while user holds a modifier key"; return false; }
            var vks = new List<ushort>();
            foreach (var k in keys)
            {
                ushort vk;
                if (!VkMap.TryGetValue(k.Trim(), out vk)) { error = "unknown key: " + k; return false; }
                vks.Add(vk);
            }
            foreach (var vk in vks)
            {
                if (!DispatchInputs(MakeVk(vk, false))) { ReleaseAll(); error = "SendInput key down failed"; return false; }
            }
            Thread.Sleep(12);
            for (int i = vks.Count - 1; i >= 0; i--)
            {
                DispatchInputs(MakeVk(vks[i], true));
            }
            return true;
        }

        public bool DriveHold(string key, bool isMouse, string button, out string error)
        {
            error = null;
            if (UserHoldsModifier()) { error = "refused while user holds a modifier key"; return false; }
            if (isMouse)
            {
                uint down = button == "right" ? 0x0008u : button == "middle" ? 0x0020u : 0x0002u;
                lock (_heldKeys) { _heldButtons.Add(button); }
                if (!DispatchInputs(MakeMouse(down))) { ReleaseAll(); error = "SendInput mouse hold failed"; return false; }
                return true;
            }
            ushort vk;
            if (!VkMap.TryGetValue(key, out vk)) { error = "unknown key: " + key; return false; }
            lock (_heldKeys) { _heldKeys.Add(key.ToLowerInvariant()); }
            if (!DispatchInputs(MakeVk(vk, false))) { ReleaseAll(); error = "SendInput key hold failed"; return false; }
            return true;
        }

        public bool DriveRelease(string key, bool isMouse, out string error)
        {
            error = null;
            if (isMouse)
            {
                List<string> btns;
                lock (_heldKeys) { btns = _heldButtons.ToList(); _heldButtons.Clear(); }
                foreach (var b in btns)
                {
                    uint up = b == "right" ? 0x0010u : b == "middle" ? 0x0040u : 0x0004u;
                    DispatchInputs(MakeMouse(up));
                }
                return true;
            }
            if (string.Equals(key, "all", StringComparison.OrdinalIgnoreCase))
            {
                ReleaseAll();
                return true;
            }
            ushort vk;
            if (!VkMap.TryGetValue(key, out vk)) { error = "unknown key: " + key; return false; }
            lock (_heldKeys) { _heldKeys.Remove(key.ToLowerInvariant()); }
            DispatchInputs(MakeVk(vk, true));
            return true;
        }

        public bool DriveType(string text, Func<bool> interrupted, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(text)) return true;
            if (text.Length > 1000) { error = "Drive type line over 1,000 characters; split it"; return false; }
            if (UserHoldsModifier()) { error = "refused while user holds a modifier key"; return false; }

            string norm = text.Replace("\r\n", "\n");
            for (int i = 0; i < norm.Length; i++)
            {
                if (i > 0)
                {
                    Thread.Sleep(15); // 15 ms pacing per character (Windows 11 Notepad burst-corruption fix #939)
                    if (interrupted != null && interrupted()) { ReleaseAll(); error = "interrupted by user"; return false; }
                    if (UserHoldsModifier()) { ReleaseAll(); error = "stopped: modifier key held"; return false; }
                }

                char ch = norm[i];
                if (ch == '\n' || ch == '\r')
                {
                    if (!DispatchInputs(MakeVk(0x0D, false), MakeVk(0x0D, true))) { error = "SendInput return failed"; return false; }
                }
                else if (ch == '\t')
                {
                    if (!DispatchInputs(MakeVk(0x09, false), MakeVk(0x09, true))) { error = "SendInput tab failed"; return false; }
                }
                else if (char.IsHighSurrogate(ch) && i + 1 < norm.Length && char.IsLowSurrogate(norm[i + 1]))
                {
                    ushort hi = ch, lo = norm[++i];
                    if (!DispatchInputs(
                        MakeKey(0, hi, 0x0004u), MakeKey(0, hi, 0x0004u | 0x0002u),
                        MakeKey(0, lo, 0x0004u), MakeKey(0, lo, 0x0004u | 0x0002u)))
                    {
                        error = "SendInput surrogate failed";
                        return false;
                    }
                }
                else
                {
                    ushort unit = ch;
                    if (!DispatchInputs(MakeKey(0, unit, 0x0004u), MakeKey(0, unit, 0x0004u | 0x0002u)))
                    {
                        error = "SendInput unicode failed";
                        return false;
                    }
                }
            }
            return true;
        }

        // Background mode: post Win32 messages directly to target window without moving user pointer!
        private IntPtr ResolveTargetWindowAtPoint(int x, int y, TargetBinding? privateTarget, out string error)
        {
            error = null;
            var pt = new Win32Native.POINT { X = x, Y = y };
            IntPtr hwnd = Win32Native.WindowFromPoint(pt);
            if (hwnd == IntPtr.Zero) { error = "off_target_window"; return IntPtr.Zero; }
            uint pid;
            Win32Native.GetWindowThreadProcessId(hwnd, out pid);
            if (privateTarget.HasValue)
            {
                if (pid != privateTarget.Value.Pid || Win32Native.GetProcessStartTime(pid) != privateTarget.Value.StartTime)
                {
                    error = "off_target_window";
                    return IntPtr.Zero;
                }
            }
            else if (pid == (uint)Process.GetCurrentProcess().Id)
            {
                error = "off_target_window";
                return IntPtr.Zero;
            }
            return hwnd;
        }

        private IntPtr ResolveTargetKeyWindow(TargetBinding? privateTarget, IntPtr lastActedHwnd, out string error)
        {
            error = null;
            IntPtr topHwnd = IntPtr.Zero;
            if (privateTarget.HasValue)
            {
                var t = privateTarget.Value;
                var w = Win32Native.EnumerateTopWindows().FirstOrDefault(win => win.Pid == t.Pid && win.StartTime == t.StartTime && win.OnScreen);
                if (w.Hwnd == IntPtr.Zero) { error = "no_target_app"; return IntPtr.Zero; }
                topHwnd = w.CoreHwnd != IntPtr.Zero ? w.CoreHwnd : w.Hwnd;
            }
            else if (lastActedHwnd != IntPtr.Zero)
            {
                topHwnd = lastActedHwnd;
            }
            else
            {
                topHwnd = Win32Native.GetForegroundWindow();
            }
            if (topHwnd == IntPtr.Zero) { error = "no_target_app"; return IntPtr.Zero; }

            uint pid;
            uint tid = Win32Native.GetWindowThreadProcessId(topHwnd, out pid);
            var gui = new Win32Native.GUITHREADINFO { cbSize = Marshal.SizeOf(typeof(Win32Native.GUITHREADINFO)) };
            if (Win32Native.GetGUIThreadInfo(tid, ref gui))
            {
                if (gui.hwndFocus != IntPtr.Zero) return gui.hwndFocus;
                if (gui.hwndCaret != IntPtr.Zero) return gui.hwndCaret;
                if (gui.hwndActive != IntPtr.Zero) return gui.hwndActive;
            }
            return topHwnd;
        }

        private static IntPtr PackPointLParam(int x, int y)
        {
            int packed = ((y & 0xFFFF) << 16) | (x & 0xFFFF);
            return new IntPtr(packed);
        }

        private static IntPtr PackKeyLParam(uint msg, ushort vk)
        {
            uint scan = Win32Native.MapVirtualKeyW(vk, 0) & 0xFF;
            uint l = 1u | (scan << 16);
            if (ExtendedVks.Contains(vk)) l |= 1u << 24;
            if (msg == Win32Native.WM_KEYUP) l |= (1u << 30) | (1u << 31);
            return new IntPtr(unchecked((int)l));
        }

        public IntPtr LastBackgroundHwnd { get; private set; }

        public bool BackgroundClick(int x, int y, string button, int count, TargetBinding? privateTarget, out string error)
        {
            IntPtr hwnd = ResolveTargetWindowAtPoint(x, y, privateTarget, out error);
            if (hwnd == IntPtr.Zero) return false;
            LastBackgroundHwnd = hwnd;
            var pt = new Win32Native.POINT { X = x, Y = y };
            Win32Native.ScreenToClient(hwnd, ref pt);
            IntPtr lp = PackPointLParam(pt.X, pt.Y);

            uint down = button == "right" ? (uint)Win32Native.WM_RBUTTONDOWN : button == "middle" ? (uint)Win32Native.WM_MBUTTONDOWN : (uint)Win32Native.WM_LBUTTONDOWN;
            uint up = button == "right" ? (uint)Win32Native.WM_RBUTTONUP : button == "middle" ? (uint)Win32Native.WM_MBUTTONUP : (uint)Win32Native.WM_LBUTTONUP;
            IntPtr mk = new IntPtr(button == "right" ? 2 : button == "middle" ? 0x10 : 1);

            for (int i = 0; i < count; i++)
            {
                if (i > 0) Thread.Sleep(40);
                Win32Native.PostMessageW(hwnd, down, mk, lp);
                Win32Native.PostMessageW(hwnd, up, IntPtr.Zero, lp);
            }
            return true;
        }

        public bool BackgroundScroll(int x, int y, int dx, int dy, TargetBinding? privateTarget, out string error)
        {
            IntPtr hwnd = ResolveTargetWindowAtPoint(x, y, privateTarget, out error);
            if (hwnd == IntPtr.Zero) return false;
            LastBackgroundHwnd = hwnd;
            IntPtr lp = PackPointLParam(x, y); // WM_MOUSEWHEEL uses screen coords
            if (dy != 0)
            {
                short delta = (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, dy * 120));
                IntPtr wp = new IntPtr((delta << 16));
                Win32Native.PostMessageW(hwnd, Win32Native.WM_MOUSEWHEEL, wp, lp);
            }
            if (dx != 0)
            {
                short delta = (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, -dx * 120));
                IntPtr wp = new IntPtr((delta << 16));
                Win32Native.PostMessageW(hwnd, Win32Native.WM_MOUSEHWHEEL, wp, lp);
            }
            return true;
        }

        public bool BackgroundType(string text, TargetBinding? privateTarget, out string error)
        {
            IntPtr hwnd = ResolveTargetKeyWindow(privateTarget, LastBackgroundHwnd, out error);
            if (hwnd == IntPtr.Zero) return false;
            string norm = (text ?? "").Replace("\r\n", "\n");
            foreach (char ch in norm)
            {
                if (ch == '\n' || ch == '\r')
                {
                    Win32Native.PostMessageW(hwnd, Win32Native.WM_KEYDOWN, new IntPtr(0x0D), PackKeyLParam(Win32Native.WM_KEYDOWN, 0x0D));
                    Win32Native.PostMessageW(hwnd, Win32Native.WM_KEYUP, new IntPtr(0x0D), PackKeyLParam(Win32Native.WM_KEYUP, 0x0D));
                }
                else if (ch == '\t')
                {
                    Win32Native.PostMessageW(hwnd, Win32Native.WM_KEYDOWN, new IntPtr(0x09), PackKeyLParam(Win32Native.WM_KEYDOWN, 0x09));
                    Win32Native.PostMessageW(hwnd, Win32Native.WM_KEYUP, new IntPtr(0x09), PackKeyLParam(Win32Native.WM_KEYUP, 0x09));
                }
                else
                {
                    Win32Native.PostMessageW(hwnd, Win32Native.WM_CHAR, new IntPtr((int)ch), new IntPtr(1));
                }
            }
            return true;
        }

        public bool BackgroundPress(string[] keys, TargetBinding? privateTarget, out string error)
        {
            error = null;
            if (keys.Length > 1 || keys.Any(k => IsModifierName(k)))
            {
                error = "bad_command: shortcuts with modifiers need Drive mode on Windows";
                return false;
            }
            IntPtr hwnd = ResolveTargetKeyWindow(privateTarget, LastBackgroundHwnd, out error);
            if (hwnd == IntPtr.Zero) return false;
            ushort vk;
            if (!VkMap.TryGetValue(keys[0], out vk)) { error = "unknown key: " + keys[0]; return false; }
            Win32Native.PostMessageW(hwnd, Win32Native.WM_KEYDOWN, new IntPtr(vk), PackKeyLParam(Win32Native.WM_KEYDOWN, vk));
            Win32Native.PostMessageW(hwnd, Win32Native.WM_KEYUP, new IntPtr(vk), PackKeyLParam(Win32Native.WM_KEYUP, vk));
            return true;
        }

        private static bool IsModifierName(string k)
        {
            string l = k.ToLowerInvariant();
            return l == "cmd" || l == "win" || l == "control" || l == "ctrl" || l == "shift" || l == "option" || l == "alt" ||
                   l == "rightcmd" || l == "rightcontrol" || l == "rightshift" || l == "rightoption";
        }
    }

    /// Global low-level keyboard & mouse hook monitor on a dedicated Win32 message-pump thread:
    /// - Esc twice within 1.0s triggers KillAll in all modes (ignoring agent's own EVENT_TAG events)
    /// - Single Esc clears drawings and stops spoken replies
    /// - User mouse/key input triggers takeover in Drive and Dry-run modes (with Standard vs Assistive pointer tolerance)
    /// - Hold-to-talk (Push-to-Talk) global key-down & key-up detection (Ctrl+Space default)
    /// - Open Command Box shortcut (Ctrl+Shift+Space default) and optional Stop shortcut
    public sealed class GlobalInputMonitor : IDisposable
    {
        private Thread _thread;
        private uint _threadId;
        private IntPtr _kbHook;
        private IntPtr _msHook;
        private Win32Native.HookProc _kbDelegate;
        private Win32Native.HookProc _msDelegate;
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        private double _lastEscTime = -10.0;
        private Point? _anchorPointer;
        private bool _talkHeld;

        // Configurable shortcuts (modifier mask: 1=Ctrl, 2=Shift, 4=Alt, 8=Win)
        public int TalkModifiers = 1; // Ctrl
        public int TalkVk = 0x20;     // Space
        public int OpenModifiers = 3; // Ctrl+Shift
        public int OpenVk = 0x20;     // Space
        public int StopModifiers = 0;
        public int StopVk = 0;

        public bool AssistiveTolerance = false;
        public Func<bool> IsAgentBusyForTakeover;

        public event Action OnKillSwitch;       // Esc twice
        public event Action OnSingleEscape;     // Esc once (clear ink, stop speech)
        public event Action OnUserTakeover;     // User moved mouse or pressed key while busy
        public event Action OnTalkDown;         // Hold-to-talk pressed
        public event Action OnTalkUp;           // Hold-to-talk released
        public event Action OnOpenCommandBox;   // Open popover/command box

        private bool _ctrlDown, _shiftDown, _altDown, _winDown;

        public bool Start()
        {
            if (_thread != null) return true;
            var ready = new ManualResetEventSlim(false);
            bool ok = false;
            _thread = new Thread(() =>
            {
                _threadId = Win32Native.GetCurrentThreadId();
                _kbDelegate = KeyboardProc;
                _msDelegate = MouseProc;
                IntPtr hMod = Win32Native.GetModuleHandleW(null);
                _kbHook = Win32Native.SetWindowsHookExW(Win32Native.WH_KEYBOARD_LL, _kbDelegate, hMod, 0);
                _msHook = Win32Native.SetWindowsHookExW(Win32Native.WH_MOUSE_LL, _msDelegate, hMod, 0);
                ok = _kbHook != IntPtr.Zero && _msHook != IntPtr.Zero;
                ready.Set();
                if (!ok)
                {
                    CleanupHooks();
                    return;
                }

                Win32Native.MSG msg;
                while (true)
                {
                    int r = Win32Native.GetMessageW(out msg, IntPtr.Zero, 0, 0);
                    if (r == 0) break;
                    if (r == -1)
                    {
                        // Fail-safe: hook pump died -> treat as Esc twice
                        Fire(OnKillSwitch);
                        break;
                    }
                    Win32Native.TranslateMessage(ref msg);
                    Win32Native.DispatchMessageW(ref msg);
                }
                CleanupHooks();
            });
            _thread.IsBackground = true;
            _thread.Name = "Freefall-LLHooks";
            _thread.Start();
            ready.Wait(2000);
            return ok;
        }

        private void CleanupHooks()
        {
            if (_kbHook != IntPtr.Zero) { Win32Native.UnhookWindowsHookEx(_kbHook); _kbHook = IntPtr.Zero; }
            if (_msHook != IntPtr.Zero) { Win32Native.UnhookWindowsHookEx(_msHook); _msHook = IntPtr.Zero; }
        }

        private int CurrentMods()
        {
            int m = 0;
            if (_ctrlDown) m |= 1;
            if (_shiftDown) m |= 2;
            if (_altDown) m |= 4;
            if (_winDown) m |= 8;
            return m;
        }

        private void UpdateModState(uint vk, bool down)
        {
            if (vk == 0xA2 || vk == 0xA3 || vk == 0x11) _ctrlDown = down;
            else if (vk == 0xA0 || vk == 0xA1 || vk == 0x10) _shiftDown = down;
            else if (vk == 0xA4 || vk == 0xA5 || vk == 0x12) _altDown = down;
            else if (vk == 0x5B || vk == 0x5C) _winDown = down;
        }

        private IntPtr KeyboardProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                var kb = (Win32Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Win32Native.KBDLLHOOKSTRUCT));
                long tag = kb.dwExtraInfo.ToInt64();
                if (tag != Win32Native.EVENT_TAG)
                {
                    int msg = wParam.ToInt32();
                    bool down = msg == Win32Native.WM_KEYDOWN || msg == Win32Native.WM_SYSKEYDOWN;
                    bool up = msg == Win32Native.WM_KEYUP || msg == Win32Native.WM_SYSKEYUP;

                    UpdateModState(kb.vkCode, down ? true : up ? false : _ctrlDown);
                    double now = _clock.Elapsed.TotalSeconds;

                    if (down)
                    {
                        if (kb.vkCode == 0x1B) // VK_ESCAPE
                        {
                            Fire(OnSingleEscape);
                            if (now - _lastEscTime <= 1.0)
                            {
                                _lastEscTime = -10.0;
                                Fire(OnKillSwitch);
                            }
                            else
                            {
                                _lastEscTime = now;
                                if (IsAgentBusyForTakeover != null && IsAgentBusyForTakeover())
                                    Fire(OnUserTakeover);
                            }
                        }
                        else
                        {
                            int mods = CurrentMods();
                            if (TalkVk != 0 && (int)kb.vkCode == TalkVk && mods == TalkModifiers)
                            {
                                if (!_talkHeld)
                                {
                                    _talkHeld = true;
                                    Fire(OnTalkDown);
                                }
                            }
                            else if (OpenVk != 0 && (int)kb.vkCode == OpenVk && mods == OpenModifiers)
                            {
                                Fire(OnOpenCommandBox);
                            }
                            else if (StopVk != 0 && (int)kb.vkCode == StopVk && mods == StopModifiers)
                            {
                                Fire(OnKillSwitch);
                            }
                            else if (IsAgentBusyForTakeover != null && IsAgentBusyForTakeover())
                            {
                                Fire(OnUserTakeover);
                            }
                        }
                    }
                    else if (up)
                    {
                        if (_talkHeld && ((int)kb.vkCode == TalkVk || (TalkModifiers & 1) != 0 && (kb.vkCode == 0xA2 || kb.vkCode == 0xA3 || kb.vkCode == 0x11)))
                        {
                            _talkHeld = false;
                            Fire(OnTalkUp);
                        }
                    }
                }
            }
            return Win32Native.CallNextHookEx(_kbHook, nCode, wParam, lParam);
        }

        private IntPtr MouseProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                var ms = (Win32Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Win32Native.MSLLHOOKSTRUCT));
                long tag = ms.dwExtraInfo.ToInt64();
                if (tag != Win32Native.EVENT_TAG)
                {
                    int msg = wParam.ToInt32();
                    bool busy = IsAgentBusyForTakeover != null && IsAgentBusyForTakeover();
                    if (!busy)
                    {
                        _anchorPointer = null;
                    }
                    else
                    {
                        if (msg == Win32Native.WM_LBUTTONDOWN || msg == Win32Native.WM_RBUTTONDOWN ||
                            msg == Win32Native.WM_MBUTTONDOWN || msg == Win32Native.WM_MOUSEWHEEL || msg == Win32Native.WM_MOUSEHWHEEL)
                        {
                            Fire(OnUserTakeover);
                        }
                        else if (msg == Win32Native.WM_MOUSEMOVE)
                        {
                            if (!_anchorPointer.HasValue)
                            {
                                _anchorPointer = new Point(ms.pt.X, ms.pt.Y);
                            }
                            else
                            {
                                double dx = ms.pt.X - _anchorPointer.Value.X;
                                double dy = ms.pt.Y - _anchorPointer.Value.Y;
                                double dist = Math.Sqrt(dx * dx + dy * dy);
                                double threshold = AssistiveTolerance ? 160.0 : 28.0;
                                if (dist >= threshold)
                                {
                                    _anchorPointer = null;
                                    Fire(OnUserTakeover);
                                }
                            }
                        }
                    }
                }
            }
            return Win32Native.CallNextHookEx(_msHook, nCode, wParam, lParam);
        }

        private static void Fire(Action a)
        {
            if (a != null) ThreadPool.QueueUserWorkItem(_ => { try { a(); } catch { } });
        }

        public void Dispose()
        {
            if (_threadId != 0)
            {
                Win32Native.PostThreadMessageW(_threadId, 0x0012 /* WM_QUIT */, IntPtr.Zero, IntPtr.Zero);
                _threadId = 0;
            }
        }
    }

    /// WinMM waveIn / waveOut 24 kHz 16-bit mono PCM audio engine + Windows SAPI SpeechSynthesizer & on-device SpeechRecognition fallback.
    public sealed class WindowsAudioEngine : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct WAVEFORMATEX
        {
            public ushort wFormatTag;
            public ushort nChannels;
            public uint nSamplesPerSec;
            public uint nAvgBytesPerSec;
            public ushort nBlockAlign;
            public ushort wBitsPerSample;
            public ushort cbSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WAVEHDR
        {
            public IntPtr lpData;
            public uint dwBufferLength;
            public uint dwBytesRecorded;
            public IntPtr dwUser;
            public uint dwFlags;
            public uint dwLoops;
            public IntPtr lpNext;
            public IntPtr reserved;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WAVEINCAPSW
        {
            public ushort wMid;
            public ushort wPid;
            public uint vDriverVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szPname;
            public uint dwFormats;
            public ushort wChannels;
            public ushort wReserved1;
        }

        private delegate void WaveCallback(IntPtr hvr, uint uMsg, IntPtr dwInstance, IntPtr dwParam1, IntPtr dwParam2);

        [DllImport("winmm.dll")]
        private static extern uint waveInGetNumDevs();

        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        private static extern int waveInGetDevCapsW(IntPtr uDeviceID, out WAVEINCAPSW pwic, uint cbwic);

        [DllImport("winmm.dll")]
        private static extern int waveInOpen(out IntPtr phwi, uint uDeviceID, ref WAVEFORMATEX pwfx, WaveCallback dwCallback, IntPtr dwInstance, uint fdwOpen);

        [DllImport("winmm.dll")]
        private static extern int waveInPrepareHeader(IntPtr hwi, IntPtr pwh, uint cbwh);

        [DllImport("winmm.dll")]
        private static extern int waveInUnprepareHeader(IntPtr hwi, IntPtr pwh, uint cbwh);

        [DllImport("winmm.dll")]
        private static extern int waveInAddBuffer(IntPtr hwi, IntPtr pwh, uint cbwh);

        [DllImport("winmm.dll")]
        private static extern int waveInStart(IntPtr hwi);

        [DllImport("winmm.dll")]
        private static extern int waveInReset(IntPtr hwi);

        [DllImport("winmm.dll")]
        private static extern int waveInClose(IntPtr hwi);

        [DllImport("winmm.dll")]
        private static extern int waveOutOpen(out IntPtr phwo, uint uDeviceID, ref WAVEFORMATEX pwfx, IntPtr dwCallback, IntPtr dwInstance, uint fdwOpen);

        [DllImport("winmm.dll")]
        private static extern int waveOutPrepareHeader(IntPtr hwo, IntPtr pwh, uint cbwh);

        [DllImport("winmm.dll")]
        private static extern int waveOutWrite(IntPtr hwo, IntPtr pwh, uint cbwh);

        [DllImport("winmm.dll")]
        private static extern int waveOutReset(IntPtr hwo);

        [DllImport("winmm.dll")]
        private static extern int waveOutClose(IntPtr hwo);

        private IntPtr _hWaveIn;
        private WaveCallback _inCallback;
        private readonly List<IntPtr> _inHeaders = new List<IntPtr>();
        private readonly List<IntPtr> _inBuffers = new List<IntPtr>();
        private volatile bool _recording;

        private IntPtr _hWaveOut;
        private SpeechSynthesizer _synth;
        private readonly object _audioLock = new object();

        public event Action<byte[], double> OnPcmChunk; // 24kHz mono PCM16 + RMS level (0..1)

        public static List<Tuple<string, string>> ListMicrophones()
        {
            var list = new List<Tuple<string, string>>();
            try
            {
                uint n = waveInGetNumDevs();
                for (uint i = 0; i < n; i++)
                {
                    WAVEINCAPSW caps;
                    if (waveInGetDevCapsW(new IntPtr((int)i), out caps, (uint)Marshal.SizeOf(typeof(WAVEINCAPSW))) == 0)
                    {
                        list.Add(Tuple.Create(i.ToString(), string.IsNullOrWhiteSpace(caps.szPname) ? ("Microphone " + (i + 1)) : caps.szPname));
                    }
                }
            }
            catch { }
            return list;
        }

        public static List<string> ListSystemVoices()
        {
            var list = new List<string>();
            try
            {
                using (var s = new SpeechSynthesizer())
                {
                    foreach (var v in s.GetInstalledVoices())
                    {
                        if (v.Enabled) list.Add(v.VoiceInfo.Name);
                    }
                }
            }
            catch { }
            return list;
        }

        public bool StartMicrophone(string deviceUid)
        {
            lock (_audioLock)
            {
                if (_recording) return true;
                uint devId = 0xFFFFFFFF; // WAVE_MAPPER
                uint parsed;
                if (!string.IsNullOrEmpty(deviceUid) && uint.TryParse(deviceUid, out parsed)) devId = parsed;

                var fmt = new WAVEFORMATEX
                {
                    wFormatTag = 1, // PCM
                    nChannels = 1,
                    nSamplesPerSec = 24000,
                    wBitsPerSample = 16,
                    nBlockAlign = 2,
                    nAvgBytesPerSec = 48000,
                    cbSize = 0
                };

                _inCallback = OnWaveIn;
                int rc = waveInOpen(out _hWaveIn, devId, ref fmt, _inCallback, IntPtr.Zero, 0x00030000 /* CALLBACK_FUNCTION */);
                if (rc != 0 && devId != 0xFFFFFFFF)
                {
                    rc = waveInOpen(out _hWaveIn, 0xFFFFFFFF, ref fmt, _inCallback, IntPtr.Zero, 0x00030000);
                }
                if (rc != 0) return false;

                _recording = true;
                int chunkBytes = 1920; // 40 ms at 24 kHz 16-bit mono
                uint hdrSize = (uint)Marshal.SizeOf(typeof(WAVEHDR));
                for (int i = 0; i < 6; i++)
                {
                    IntPtr buf = Marshal.AllocHGlobal(chunkBytes);
                    IntPtr hdrPtr = Marshal.AllocHGlobal((int)hdrSize);
                    var hdr = new WAVEHDR { lpData = buf, dwBufferLength = (uint)chunkBytes };
                    Marshal.StructureToPtr(hdr, hdrPtr, false);
                    waveInPrepareHeader(_hWaveIn, hdrPtr, hdrSize);
                    waveInAddBuffer(_hWaveIn, hdrPtr, hdrSize);
                    _inBuffers.Add(buf);
                    _inHeaders.Add(hdrPtr);
                }
                waveInStart(_hWaveIn);
                return true;
            }
        }

        private void OnWaveIn(IntPtr hwi, uint uMsg, IntPtr dwInstance, IntPtr dwParam1, IntPtr dwParam2)
        {
            if (uMsg != 0x3C0 /* WIM_DATA */ || !_recording) return;
            try
            {
                var hdr = (WAVEHDR)Marshal.PtrToStructure(dwParam1, typeof(WAVEHDR));
                if (hdr.dwBytesRecorded > 0)
                {
                    byte[] pcm = new byte[hdr.dwBytesRecorded];
                    Marshal.Copy(hdr.lpData, pcm, 0, pcm.Length);

                    double sumSq = 0;
                    int samples = pcm.Length / 2;
                    for (int i = 0; i < samples; i++)
                    {
                        short s = (short)(pcm[i * 2] | (pcm[i * 2 + 1] << 8));
                        double norm = s / 32768.0;
                        sumSq += norm * norm;
                    }
                    double rms = samples > 0 ? Math.Sqrt(sumSq / samples) : 0;
                    double level = Math.Min(1.0, rms * 4.5);

                    var cb = OnPcmChunk;
                    if (cb != null) cb(pcm, level);
                }
                if (_recording && _hWaveIn != IntPtr.Zero)
                {
                    waveInAddBuffer(_hWaveIn, dwParam1, (uint)Marshal.SizeOf(typeof(WAVEHDR)));
                }
            }
            catch { }
        }

        public void StopMicrophone()
        {
            lock (_audioLock)
            {
                if (!_recording) return;
                _recording = false;
                if (_hWaveIn != IntPtr.Zero)
                {
                    try { waveInReset(_hWaveIn); } catch { }
                    uint hdrSize = (uint)Marshal.SizeOf(typeof(WAVEHDR));
                    foreach (var h in _inHeaders)
                    {
                        try { waveInUnprepareHeader(_hWaveIn, h, hdrSize); } catch { }
                        Marshal.FreeHGlobal(h);
                    }
                    foreach (var b in _inBuffers) Marshal.FreeHGlobal(b);
                    _inHeaders.Clear();
                    _inBuffers.Clear();
                    try { waveInClose(_hWaveIn); } catch { }
                    _hWaveIn = IntPtr.Zero;
                }
            }
        }

        public void PlayLiveVoicePcm(byte[] pcm24kMono)
        {
            if (pcm24kMono == null || pcm24kMono.Length == 0) return;
            lock (_audioLock)
            {
                if (_hWaveOut == IntPtr.Zero)
                {
                    var fmt = new WAVEFORMATEX
                    {
                        wFormatTag = 1, nChannels = 1, nSamplesPerSec = 24000, wBitsPerSample = 16, nBlockAlign = 2, nAvgBytesPerSec = 48000
                    };
                    if (waveOutOpen(out _hWaveOut, 0xFFFFFFFF, ref fmt, IntPtr.Zero, IntPtr.Zero, 0) != 0)
                        _hWaveOut = IntPtr.Zero;
                }
                if (_hWaveOut == IntPtr.Zero) return;
                IntPtr buf = Marshal.AllocHGlobal(pcm24kMono.Length);
                Marshal.Copy(pcm24kMono, 0, buf, pcm24kMono.Length);
                uint hdrSize = (uint)Marshal.SizeOf(typeof(WAVEHDR));
                IntPtr hdrPtr = Marshal.AllocHGlobal((int)hdrSize);
                var hdr = new WAVEHDR { lpData = buf, dwBufferLength = (uint)pcm24kMono.Length };
                Marshal.StructureToPtr(hdr, hdrPtr, false);
                if (waveOutPrepareHeader(_hWaveOut, hdrPtr, hdrSize) == 0)
                {
                    waveOutWrite(_hWaveOut, hdrPtr, hdrSize);
                }
            }
        }

        public void FlushLiveVoice()
        {
            lock (_audioLock)
            {
                if (_hWaveOut != IntPtr.Zero)
                {
                    try { waveOutReset(_hWaveOut); waveOutClose(_hWaveOut); } catch { }
                    _hWaveOut = IntPtr.Zero;
                }
            }
        }

        public void SpeakText(string text, string voiceName, double rate01)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            lock (_audioLock)
            {
                if (_synth == null) _synth = new SpeechSynthesizer();
                try
                {
                    _synth.SpeakAsyncCancelAll();
                    if (!string.IsNullOrWhiteSpace(voiceName))
                    {
                        try { _synth.SelectVoice(voiceName); } catch { }
                    }
                    int rate = (int)Math.Round((rate01 - 0.5) * 12.0); // -6..+6
                    _synth.Rate = Math.Max(-10, Math.Min(10, rate));
                    _synth.SpeakAsync(text);
                }
                catch { }
            }
        }

        public void StopSpeaking()
        {
            lock (_audioLock)
            {
                if (_synth != null)
                {
                    try { _synth.SpeakAsyncCancelAll(); } catch { }
                }
            }
            FlushLiveVoice();
        }

        /// Windows on-device speech recognition fallback (mirror of macOS OnDeviceSpeech.swift).
        public static string TranscribePcmOnDevice(byte[] pcm24kMono)
        {
            if (pcm24kMono == null || pcm24kMono.Length < 1000) return null;
            try
            {
                using (var ms = new MemoryStream())
                using (var bw = new BinaryWriter(ms))
                {
                    bw.Write(Encoding.ASCII.GetBytes("RIFF"));
                    bw.Write(36 + pcm24kMono.Length);
                    bw.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                    bw.Write(16);
                    bw.Write((short)1);
                    bw.Write((short)1);
                    bw.Write(24000);
                    bw.Write(48000);
                    bw.Write((short)2);
                    bw.Write((short)16);
                    bw.Write(Encoding.ASCII.GetBytes("data"));
                    bw.Write(pcm24kMono.Length);
                    bw.Write(pcm24kMono);
                    bw.Flush();
                    ms.Position = 0;

                    using (var rec = new SpeechRecognitionEngine())
                    {
                        rec.LoadGrammar(new DictationGrammar());
                        rec.SetInputToWaveStream(ms);
                        var res = rec.Recognize(TimeSpan.FromSeconds(5));
                        return res != null ? res.Text : null;
                    }
                }
            }
            catch { return null; }
        }

        public void Dispose()
        {
            StopMicrophone();
            StopSpeaking();
            lock (_audioLock)
            {
                if (_synth != null) { _synth.Dispose(); _synth = null; }
            }
        }
    }
}
