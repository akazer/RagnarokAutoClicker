namespace RagnarokAutoClicker;

// Thin wrapper around the Interception kernel driver for injection-safe input.
// Keyboard device 1 and mouse device 11 are the first physical devices on any
// normal Windows system. Sending to these bypasses GameGuard's user-mode hooks.
internal sealed class InterceptionSender : IDisposable
{
    public static readonly InterceptionSender Shared = new();

    private IntPtr _ctx;
    public bool IsAvailable { get; private set; }

    // VK codes that carry the E0 extended scan-code prefix.
    // Without it, these keys are misinterpreted by the kernel input stack.
    private static readonly HashSet<uint> ExtendedVks =
    [
        0x21, 0x22, 0x23, 0x24,  // Prior, Next, End, Home
        0x25, 0x26, 0x27, 0x28,  // Left, Up, Right, Down
        0x2C, 0x2D, 0x2E,        // Snapshot, Insert, Delete
        0x5B, 0x5C, 0x5D,        // LWin, RWin, Apps
        0x6F,                    // Divide (Numpad /)
        0x90,                    // NumLock
        0xA3, 0xA5,              // RControl, RMenu
    ];

    private InterceptionSender()
    {
        try
        {
            _ctx = InterceptionNative.CreateContext();
            if (_ctx == IntPtr.Zero)
            {
                Logger.Log("Interception: CreateContext returned null — driver not installed or not running as admin");
                return;
            }

            IsAvailable = true;
            Logger.Log("Interception: context ready (keyboard dev=1, mouse dev=11)");
        }
        catch (DllNotFoundException)
        {
            Logger.Log("Interception: interception.dll not found — copy it next to the exe");
        }
        catch (Exception ex)
        {
            Logger.Log($"Interception: init failed — {ex.Message}");
        }
    }

    // Returns true if the driver accepted the stroke (result > 0).
    public bool SendKey(ushort vk, bool keyUp)
    {
        if (!IsAvailable) return false;

        ushort scan  = (ushort)NativeMethods.MapVirtualKey(vk, 0);
        ushort state = keyUp ? InterceptionNative.KEY_UP : InterceptionNative.KEY_DOWN;
        if (ExtendedVks.Contains(vk)) state |= InterceptionNative.KEY_E0;

        var stroke = new InterceptionNative.KeyStroke { code = scan, state = state };
        int result = InterceptionNative.Send(_ctx, 1, ref stroke, 1);
        Logger.Log($"Interception.SendKey: vk={vk} scan={scan} state=0x{state:X} keyUp={keyUp} result={result}");
        return result > 0;
    }

    // Sends a single mouse button event (one of the MOUSE_*_BUTTON_DOWN/UP constants).
    // Sends at current cursor position — no coordinates needed.
    public bool SendMouseButton(ushort stateFlag)
    {
        if (!IsAvailable) return false;

        var stroke = new InterceptionNative.MouseStroke { state = stateFlag };
        int result = InterceptionNative.SendMouse(_ctx, 11, ref stroke, 1);
        Logger.Log($"Interception.SendMouseButton: state=0x{stateFlag:X} result={result}");
        return result > 0;
    }

    // Moves the cursor to absolute screen coordinates.
    public bool SendMouseMove(int screenX, int screenY)
    {
        if (!IsAvailable) return false;

        // Interception absolute coords use the same [0, 65535] normalised range
        // as SendInput MOUSEEVENTF_ABSOLUTE — scale against the primary screen.
        int w    = System.Windows.Forms.Screen.PrimaryScreen?.Bounds.Width  ?? 1920;
        int h    = System.Windows.Forms.Screen.PrimaryScreen?.Bounds.Height ?? 1080;
        int absX = (int)((screenX + 0.5) * 65536 / w);
        int absY = (int)((screenY + 0.5) * 65536 / h);

        var stroke = new InterceptionNative.MouseStroke
        {
            flags = InterceptionNative.MOUSE_MOVE_ABSOLUTE,
            x     = absX,
            y     = absY,
        };
        int result = InterceptionNative.SendMouse(_ctx, 11, ref stroke, 1);
        Logger.Log($"Interception.SendMouseMove: screen=({screenX},{screenY}) abs=({absX},{absY}) result={result}");
        return result > 0;
    }

    public void Dispose()
    {
        if (_ctx != IntPtr.Zero)
        {
            try { InterceptionNative.DestroyContext(_ctx); } catch { }
            _ctx = IntPtr.Zero;
        }
        IsAvailable = false;
    }
}
