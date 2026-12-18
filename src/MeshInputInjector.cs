using System;
using System.Runtime.InteropServices;

namespace SVLL_IT_Workstation;

public static class MeshInputInjector
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct INPUTUNION
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public INPUTUNION u;
    }

    private const uint INPUT_MOUSE = 0;
    private const uint INPUT_KEYBOARD = 1;

    private const uint MOUSEEVENTF_MOVE = 0x0001;
    private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    private const uint MOUSEEVENTF_LEFTUP = 0x0004;
    private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
    private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
    private const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
    private const uint MOUSEEVENTF_MIDDLEUP = 0x0040;
    private const uint MOUSEEVENTF_WHEEL = 0x0800;
    private const uint MOUSEEVENTF_ABSOLUTE = 0x8000;

    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, [In] INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int X, int Y);

    public static void InjectMouseMove(double normX, double normY, int monitorIndex = 0)
    {
        var bounds = MeshScreenCapture.GetMonitorCaptureBounds(monitorIndex);
        double cx = Math.Clamp(normX, 0.0, 1.0);
        double cy = Math.Clamp(normY, 0.0, 1.0);
        int targetX = bounds.Left + (int)Math.Round(cx * Math.Max(1, bounds.Width - 1));
        int targetY = bounds.Top + (int)Math.Round(cy * Math.Max(1, bounds.Height - 1));
        SetCursorPos(targetX, targetY);
    }

    public static void InjectMouseDown(int button)
    {
        uint flag = button switch
        {
            0 => MOUSEEVENTF_LEFTDOWN,
            1 => MOUSEEVENTF_MIDDLEDOWN,
            2 => MOUSEEVENTF_RIGHTDOWN,
            _ => MOUSEEVENTF_LEFTDOWN
        };

        var input = new INPUT
        {
            type = INPUT_MOUSE,
            u = new INPUTUNION { mi = new MOUSEINPUT { dwFlags = flag } }
        };
        SendInput(1, new[] { input }, Marshal.SizeOf(typeof(INPUT)));
    }

    public static void InjectMouseUp(int button)
    {
        uint flag = button switch
        {
            0 => MOUSEEVENTF_LEFTUP,
            1 => MOUSEEVENTF_MIDDLEUP,
            2 => MOUSEEVENTF_RIGHTUP,
            _ => MOUSEEVENTF_LEFTUP
        };

        var input = new INPUT
        {
            type = INPUT_MOUSE,
            u = new INPUTUNION { mi = new MOUSEINPUT { dwFlags = flag } }
        };
        SendInput(1, new[] { input }, Marshal.SizeOf(typeof(INPUT)));
    }

    public static void InjectMouseWheel(int deltaY)
    {
        var input = new INPUT
        {
            type = INPUT_MOUSE,
            u = new INPUTUNION
            {
                mi = new MOUSEINPUT
                {
                    dwFlags = MOUSEEVENTF_WHEEL,
                    mouseData = unchecked((uint)deltaY)
                }
            }
        };
        SendInput(1, new[] { input }, Marshal.SizeOf(typeof(INPUT)));
    }

    private static bool IsExtendedKey(ushort vk) =>
        (vk >= 0x21 && vk <= 0x2E) || // PageUp, PageDown, End, Home, Arrows, Insert, Delete
        (vk >= 0x5B && vk <= 0x5D) || // LWin, RWin, Apps
        vk == 0x6F ||                 // Numpad Divide
        vk == 0x90 ||                 // NumLock
        vk == 0xA3 ||                 // RControl
        vk == 0xA5 ||                 // RAlt
        vk == 0x2C;                   // PrintScreen

    public static void InjectKeyDown(ushort keyCode)
    {
        uint flags = IsExtendedKey(keyCode) ? KEYEVENTF_EXTENDEDKEY : 0;
        var input = new INPUT
        {
            type = INPUT_KEYBOARD,
            u = new INPUTUNION { ki = new KEYBDINPUT { wVk = keyCode, dwFlags = flags } }
        };
        SendInput(1, new[] { input }, Marshal.SizeOf(typeof(INPUT)));
    }

    public static void InjectKeyUp(ushort keyCode)
    {
        uint flags = KEYEVENTF_KEYUP | (IsExtendedKey(keyCode) ? KEYEVENTF_EXTENDEDKEY : 0);
        var input = new INPUT
        {
            type = INPUT_KEYBOARD,
            u = new INPUTUNION { ki = new KEYBDINPUT { wVk = keyCode, dwFlags = flags } }
        };
        SendInput(1, new[] { input }, Marshal.SizeOf(typeof(INPUT)));
    }

    public static void SendKeyPress(ushort keyCode)
    {
        InjectKeyDown(keyCode);
        System.Threading.Thread.Sleep(20);
        InjectKeyUp(keyCode);
    }
}
