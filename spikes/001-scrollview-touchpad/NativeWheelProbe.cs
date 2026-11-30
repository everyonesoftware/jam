using System.ComponentModel;
using System.Runtime.InteropServices;

namespace ScrollViewLab;

// Scoped to this UI thread and this window tree. This is not a global mouse hook.
internal sealed class NativeWheelProbe : IDisposable
{
    internal const uint VerticalWheel = 0x020a, HorizontalWheel = 0x020e;
    private const int GetMessageHook = 3;
    private readonly HookProc callback;
    private readonly nint window;
    private readonly Func<Wheel, bool> observe;
    private nint hook;

    internal readonly record struct Wheel(bool Horizontal, int Delta, bool Shift, bool Ctrl, bool Alt, int X, int Y, bool Child);

    internal NativeWheelProbe(nint window, Func<Wheel, bool> observe)
    {
        this.window = window;
        this.observe = observe;
        callback = OnMessage;
        hook = SetWindowsHookExW(GetMessageHook, callback, 0, GetCurrentThreadId());
        if (hook == 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    private nint OnMessage(int code, nuint removed, nint pointer)
    {
        if (code == 0 && removed == 1 && pointer != 0)
        {
            try
            {
                var msg = Marshal.PtrToStructure<Message>(pointer);
                if (msg.Id is VerticalWheel or HorizontalWheel &&
                    (msg.Window == window || IsChild(window, msg.Window) != 0))
                {
                    var wheel = new Wheel(msg.Id == HorizontalWheel, unchecked((short)(msg.Keys >> 16)),
                        (msg.Keys & 4) != 0, (msg.Keys & 8) != 0, GetKeyState(0x12) < 0,
                        unchecked((short)msg.Position), unchecked((short)(msg.Position >> 16)), msg.Window != window);
                    if (observe(wheel)) Marshal.WriteInt32(pointer, IntPtr.Size, 0); // WM_NULL
                }
            }
            catch (Exception)
            {
                // Diagnostics must not prevent native input or escape into user32.
            }
        }
        return CallNextHookEx(0, code, removed, pointer);
    }

    public void Dispose()
    {
        if (hook != 0 && UnhookWindowsHookEx(hook) != 0) hook = 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint Window;
        public uint Id;
        public nuint Keys;
        public nint Position;
        public uint Time;
        public Point Point;
    }
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint HookProc(int code, nuint wParam, nint lParam);
    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern nint SetWindowsHookExW(int id, HookProc proc, nint module, uint thread);
    [DllImport("user32.dll")] private static extern nint CallNextHookEx(nint hook, int code, nuint wParam, nint lParam);
    [DllImport("user32.dll")] private static extern int UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll")] private static extern int IsChild(nint parent, nint child);
    [DllImport("user32.dll")] private static extern short GetKeyState(int key);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] internal static extern int ScreenToClient(nint hwnd, ref Point point);
    [DllImport("user32.dll")] internal static extern int ClientToScreen(nint hwnd, ref Point point);
    [DllImport("user32.dll", ExactSpelling = true)]
    internal static extern int PostMessageW(nint hwnd, uint id, nuint wParam, nint lParam);
}
