using System.Runtime.InteropServices;

namespace RagnarokAutoClicker;

internal static class InterceptionNative
{
    private const string DllName = "interception.dll";

    // Key state flags (KeyStroke.state)
    public const ushort KEY_DOWN = 0x00;
    public const ushort KEY_UP   = 0x01;
    public const ushort KEY_E0   = 0x02;  // extended scan code prefix (arrows, ins, del, etc.)

    // Mouse button state flags (MouseStroke.state)
    public const ushort MOUSE_LEFT_BUTTON_DOWN   = 0x001;
    public const ushort MOUSE_LEFT_BUTTON_UP     = 0x002;
    public const ushort MOUSE_RIGHT_BUTTON_DOWN  = 0x004;
    public const ushort MOUSE_RIGHT_BUTTON_UP    = 0x008;
    public const ushort MOUSE_MIDDLE_BUTTON_DOWN = 0x040;
    public const ushort MOUSE_MIDDLE_BUTTON_UP   = 0x080;

    // Mouse movement type flags (MouseStroke.flags)
    public const ushort MOUSE_MOVE_ABSOLUTE = 0x8000;

    [StructLayout(LayoutKind.Sequential)]
    public struct KeyStroke
    {
        public ushort code;         // scan code (not VK)
        public ushort state;        // KEY_DOWN | KEY_UP, optionally | KEY_E0
        public uint   information;
    }

    // Pack=2: the DLL struct has no padding between `short rolling` and `int x`.
    // Without Pack=2, the C# marshaler would insert 2 bytes of padding there
    // (natural alignment for int), which misaligns every field after rolling.
    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    public struct MouseStroke
    {
        public ushort state;        // button event flags
        public ushort flags;        // movement type (0=relative, MOUSE_MOVE_ABSOLUTE)
        public short  rolling;      // wheel delta
        public int    x;
        public int    y;
        public uint   information;
    }

    [DllImport(DllName, EntryPoint = "interception_create_context",  CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr CreateContext();

    [DllImport(DllName, EntryPoint = "interception_destroy_context", CallingConvention = CallingConvention.Cdecl)]
    public static extern void DestroyContext(IntPtr context);

    [DllImport(DllName, EntryPoint = "interception_send",            CallingConvention = CallingConvention.Cdecl)]
    public static extern int Send(IntPtr context, int device, ref KeyStroke stroke, uint nstroke);

    [DllImport(DllName, EntryPoint = "interception_send",            CallingConvention = CallingConvention.Cdecl)]
    public static extern int SendMouse(IntPtr context, int device, ref MouseStroke stroke, uint nstroke);
}
