using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace CaretFollower;

internal sealed partial class Windows
{
    [StructLayout(LayoutKind.Sequential)]
    private struct GuiInfo
    {
        internal int Size, Flags;
        internal IntPtr Active, Focus, Capture, Menu, Move, Caret;
        internal int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { internal int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("user32.dll")] private static extern bool GetGUIThreadInfo(uint thread, ref GuiInfo info);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr window, ref Point point);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, StringBuilder name, int size);
    [DllImport("user32.dll")] private static extern int GetWindowLongW(IntPtr window, int index);
    [DllImport("user32.dll")] private static extern IntPtr GetKeyboardLayout(uint thread);
    [DllImport("imm32.dll")] private static extern IntPtr ImmGetDefaultIMEWnd(IntPtr window);
    [DllImport("user32.dll")]
    private static extern IntPtr SendMessageTimeoutW(IntPtr window, uint msg, IntPtr command, IntPtr data,
        uint flags, uint timeout, out IntPtr result);

    internal CaretSample? Read(IntPtr window, int? processId)
    {
        if (window == IntPtr.Zero) return null;
        uint thread = GetWindowThreadProcessId(window, out uint pid);
        if (thread == 0 || (processId.HasValue && pid != processId.Value)) return null;
        if (!GetWindowRect(window, out var r)) return null;
        var frame = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
        var info = new GuiInfo { Size = Marshal.SizeOf<GuiInfo>() };
        if (GetGUIThreadInfo(thread, ref info) && info.Caret != IntPtr.Zero && IsWindowVisible(info.Caret))
        {
            var name = new StringBuilder(128);
            GetClassName(info.Caret, name, name.Capacity);
            // ES_PASSWORD and ES_READONLY on standard edit controls.
            if (name.ToString().IndexOf("edit", StringComparison.OrdinalIgnoreCase) >= 0 &&
                (GetWindowLongW(info.Caret, -16) & 0x820) != 0) return null;
            var origin = new Point(info.Left, info.Top);
            int h = info.Bottom - info.Top, w = info.Right - info.Left;
            if (h is >= 2 and <= 400 && w is >= 0 and <= 400 &&
                ClientToScreen(info.Caret, ref origin) && frame.Contains(origin))
            {
                var bounds = new Rectangle(origin, new Size(Math.Max(1, w), h));
                return new CaretSample(window, "hwnd/" + info.Caret, bounds,
                    CaretSource.Native, ChineseInput(window, thread));
            }
        }
        return ReadAutomation(window, pid, thread, frame);
    }

    // A conversion mode is a hint only. A host with IME events can override it.
    private static bool? ChineseInput(IntPtr window, uint thread)
    {
        if ((GetKeyboardLayout(thread).ToInt64() & 0xffff) != 0x0804) return false;
        var ime = ImmGetDefaultIMEWnd(window);
        // WM_IME_CONTROL / IMC_GETCONVERSIONMODE / IME_CMODE_NATIVE
        if (ime == IntPtr.Zero || SendMessageTimeoutW(ime, 0x283, (IntPtr)1, IntPtr.Zero,
            2, 20, out var mode) == IntPtr.Zero) return null;
        return (mode.ToInt64() & 1) != 0;
    }
}
