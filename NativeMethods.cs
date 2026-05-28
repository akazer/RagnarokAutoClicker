using System.Runtime.InteropServices;

namespace RagnarokAutoClicker;

internal static class NativeMethods
{
    // Low-level keyboard hook
    public const int WH_KEYBOARD_LL    = 13;
    public const int HC_ACTION         = 0;
    public const uint LLKHF_INJECTED   = 0x10; // keystroke was injected — ignore to avoid loops
    public const uint WM_SYSKEYDOWN    = 0x0104;
    public const uint WM_SYSKEYUP      = 0x0105;

    public delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
    public static extern IntPtr GetModuleHandle(string? lpModuleName);

    [StructLayout(LayoutKind.Sequential)]
    public struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    // Window messages
    public const uint WM_KEYDOWN    = 0x0100;
    public const uint WM_KEYUP      = 0x0101;
    public const uint WM_LBUTTONDOWN = 0x0201;
    public const uint WM_LBUTTONUP   = 0x0202;
    public const uint WM_RBUTTONDOWN = 0x0204;
    public const uint WM_RBUTTONUP   = 0x0205;
    public const uint WM_MBUTTONDOWN = 0x0207;
    public const uint WM_MBUTTONUP   = 0x0208;
    public const uint WM_MOUSEMOVE  = 0x0200;
    public const uint WM_HOTKEY     = 0x0312;

    // SendInput type constants
    public const uint INPUT_MOUSE    = 0;
    public const uint INPUT_KEYBOARD = 1;

    public const uint KEYEVENTF_KEYUP    = 0x0002;
    public const uint KEYEVENTF_SCANCODE = 0x0008;

    public const uint MOUSEEVENTF_MOVE        = 0x0001;
    public const uint MOUSEEVENTF_LEFTDOWN    = 0x0002;
    public const uint MOUSEEVENTF_LEFTUP      = 0x0004;
    public const uint MOUSEEVENTF_RIGHTDOWN   = 0x0008;
    public const uint MOUSEEVENTF_RIGHTUP     = 0x0010;
    public const uint MOUSEEVENTF_MIDDLEDOWN  = 0x0020;
    public const uint MOUSEEVENTF_MIDDLEUP    = 0x0040;
    public const uint MOUSEEVENTF_ABSOLUTE    = 0x8000;

    // Mouse button state flags for WM_*BUTTON* messages
    public const int MK_LBUTTON = 0x0001;
    public const int MK_RBUTTON = 0x0002;
    public const int MK_MBUTTON = 0x0010;

    // Hotkey modifiers
    public const uint MOD_NONE  = 0x0000;
    public const uint MOD_ALT   = 0x0001;
    public const uint MOD_CTRL  = 0x0002;
    public const uint MOD_SHIFT = 0x0004;
    public const uint MOD_WIN   = 0x0008;
    public const uint MOD_NOREPEAT = 0x4000;

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    public static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    public static extern uint MapVirtualKey(uint uCode, uint uMapType);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll")]
    public static extern bool IsWindow(IntPtr hWnd);

    // Process memory reading
    public const uint PROCESS_VM_READ                = 0x0010;
    public const uint PROCESS_QUERY_INFORMATION      = 0x0400;
    public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress,
        [Out] byte[] lpBuffer, int dwSize, out int lpNumberOfBytesRead);

    // Direct ntdll syscall — bypasses any Win32-layer hook GameGuard places on
    // ReadProcessMemory. Returns NTSTATUS (0 = success).
    [DllImport("ntdll.dll")]
    public static extern int NtReadVirtualMemory(IntPtr ProcessHandle, IntPtr BaseAddress,
        [Out] byte[] Buffer, int NumberOfBytesToRead, out int NumberOfBytesRead);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool CloseHandle(IntPtr hObject);

    [DllImport("kernel32.dll")]
    public static extern int VirtualQueryEx(IntPtr hProcess, IntPtr lpAddress,
        out MEMORY_BASIC_INFORMATION lpBuffer, int dwLength);

    public const uint MEM_COMMIT              = 0x1000;
    public const uint PAGE_NOACCESS           = 0x01;
    public const uint PAGE_READWRITE          = 0x04;
    public const uint PAGE_WRITECOPY          = 0x08;
    public const uint PAGE_EXECUTE_READWRITE  = 0x40;
    public const uint PAGE_EXECUTE_WRITECOPY  = 0x80;
    public const uint PAGE_GUARD              = 0x100;

    [StructLayout(LayoutKind.Sequential)]
    public struct MEMORY_BASIC_INFORMATION
    {
        public IntPtr BaseAddress;
        public IntPtr AllocationBase;
        public uint   AllocationProtect;
        public IntPtr RegionSize;
        public uint   State;
        public uint   Protect;
        public uint   Type;
    }

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    public static extern bool ScreenToClient(IntPtr hWnd, ref POINT lpPoint);

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    public struct MOUSEINPUT
    {
        public int dx, dy;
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

    [StructLayout(LayoutKind.Sequential)]
    public struct HARDWAREINPUT
    {
        public uint uMsg;
        public ushort wParamL;
        public ushort wParamH;
    }

    // The INPUT union must be a separate struct so Sequential layout aligns it
    // to offset 8 on 64-bit (IntPtr inside the union has 8-byte alignment).
    // Using [FieldOffset(4)] directly inside INPUT is wrong on 64-bit and
    // causes SendInput to silently drop every event.
    [StructLayout(LayoutKind.Explicit)]
    public struct INPUTUNION
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public HARDWAREINPUT hi;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT
    {
        public uint type;
        public INPUTUNION u;
    }

    // Tries the ntdll syscall first (bypasses Win32-layer GG hooks), then falls
    // back to the standard Win32 call. Returns true when bytesRead == requested size.
    public static bool ReadMemory(IntPtr hProcess, IntPtr address, byte[] buffer, int size, out int bytesRead)
    {
        int status = NtReadVirtualMemory(hProcess, address, buffer, size, out bytesRead);
        if (status == 0 && bytesRead == size) return true;         // ntdll succeeded
        return ReadProcessMemory(hProcess, address, buffer, size, out bytesRead) && bytesRead == size;
    }

    // Raises system timer resolution to 1 ms so Task.Delay(n) is accurate.
    [DllImport("winmm.dll")]
    public static extern uint timeBeginPeriod(uint uPeriod);

    [DllImport("winmm.dll")]
    public static extern uint timeEndPeriod(uint uPeriod);

    public static IntPtr MakeMouseLParam(int x, int y) =>
        (IntPtr)(((y & 0xFFFF) << 16) | (x & 0xFFFF));

    public static IntPtr MakeKeyDownLParam(ushort vk)
    {
        uint scan = MapVirtualKey(vk, 0);
        return (IntPtr)(1u | ((scan & 0xFF) << 16));
    }

    public static IntPtr MakeKeyUpLParam(ushort vk)
    {
        uint scan = MapVirtualKey(vk, 0);
        return (IntPtr)(1u | ((scan & 0xFF) << 16) | (1u << 30) | (1u << 31));
    }
}
