using System.Runtime.InteropServices;

namespace RagnarokAutoClicker;

public class SequenceRunner
{
    private CancellationTokenSource? _cts;
    private Task? _runTask;

    public event Action<string>? StatusChanged;
    public bool IsRunning => _runTask is { IsCompleted: false };

    private static readonly int InputSize = Marshal.SizeOf<NativeMethods.INPUT>();

    public void Start(IReadOnlyList<ActionStep> steps, int loopCount, int loopDelayMs, bool focusWindow)
    {
        if (IsRunning) return;
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _runTask = Task.Run(() => RunLoopAsync(steps, loopCount, loopDelayMs, focusWindow, token), token);
    }

    public void Stop() => _cts?.Cancel();

    // -------------------------------------------------------------------------
    // Window detection
    // -------------------------------------------------------------------------

    public static IntPtr FindGameWindow()
    {
        // Try several class names used by different RO clients
        string[] classes = ["RAGNAROK", "RAGEXE", "GAMEBRYO APP", "Ragnarok"];
        foreach (var cls in classes)
        {
            var h = NativeMethods.FindWindow(cls, null);
            if (h != IntPtr.Zero) return h;
        }
        // Fall back to window title
        return NativeMethods.FindWindow(null, "Ragnarok");
    }

    // -------------------------------------------------------------------------
    // Main loop
    // -------------------------------------------------------------------------

    private async Task RunLoopAsync(IReadOnlyList<ActionStep> steps, int loopCount,
        int loopDelayMs, bool focusWindow, CancellationToken ct)
    {
        bool infinite = loopCount <= 0;
        int iteration = 0;

        try
        {
            while (!ct.IsCancellationRequested && (infinite || iteration < loopCount))
            {
                iteration++;
                ReportStatus(infinite
                    ? $"Running iteration {iteration}..."
                    : $"Running iteration {iteration}/{loopCount}...");

                if (focusWindow)
                {
                    var hwnd = FindGameWindow();
                    if (hwnd == IntPtr.Zero)
                    {
                        ReportStatus("Ragnarok window not found — retrying in 2s...");
                        await Task.Delay(2000, ct);
                        continue;
                    }
                    NativeMethods.SetForegroundWindow(hwnd);
                    await Task.Delay(80, ct); // give the OS time to switch focus
                }

                foreach (var step in steps)
                {
                    if (ct.IsCancellationRequested) break;
                    await ExecuteStepAsync(step, ct);
                }

                bool moreLoops = infinite || iteration < loopCount;
                if (!ct.IsCancellationRequested && moreLoops && loopDelayMs > 0)
                    await Task.Delay(loopDelayMs, ct);
            }
        }
        catch (OperationCanceledException) { }

        ReportStatus("Stopped.");
    }

    // -------------------------------------------------------------------------
    // Step execution — all input via SendInput (hardware-level injection)
    // -------------------------------------------------------------------------

    private static async Task ExecuteStepAsync(ActionStep step, CancellationToken ct)
    {
        switch (step.Type)
        {
            case ActionType.KeyPress:
                SendKey(step.VirtualKey, keyUp: false);
                await Task.Delay(Math.Max(1, step.DelayAfterMs / 2), ct);
                SendKey(step.VirtualKey, keyUp: true);
                await Task.Delay(Math.Max(1, step.DelayAfterMs / 2), ct);
                return;

            case ActionType.KeyDown:
                SendKey(step.VirtualKey, keyUp: false);
                break;

            case ActionType.KeyUp:
                SendKey(step.VirtualKey, keyUp: true);
                break;

            case ActionType.LeftClick:
                await SendMouseClickAsync(InterceptionNative.MOUSE_LEFT_BUTTON_DOWN,   InterceptionNative.MOUSE_LEFT_BUTTON_UP,   step.DelayAfterMs, ct);
                return;

            case ActionType.RightClick:
                await SendMouseClickAsync(InterceptionNative.MOUSE_RIGHT_BUTTON_DOWN,  InterceptionNative.MOUSE_RIGHT_BUTTON_UP,  step.DelayAfterMs, ct);
                return;

            case ActionType.MiddleClick:
                await SendMouseClickAsync(InterceptionNative.MOUSE_MIDDLE_BUTTON_DOWN, InterceptionNative.MOUSE_MIDDLE_BUTTON_UP, step.DelayAfterMs, ct);
                return;

            case ActionType.MouseMove:
                SendMouseMove(step.X, step.Y, step.RelativeToWindow);
                break;

            case ActionType.Delay:
                await Task.Delay(step.DelayAfterMs, ct);
                return;
        }

        if (step.DelayAfterMs > 0)
            await Task.Delay(step.DelayAfterMs, ct);
    }

    // -------------------------------------------------------------------------
    // Input helpers — Interception driver with SendInput fallback
    // -------------------------------------------------------------------------

    private static void SendKey(ushort vk, bool keyUp)
    {
        if (InterceptionSender.Shared.SendKey(vk, keyUp))
            return;

        var input = new NativeMethods.INPUT { type = NativeMethods.INPUT_KEYBOARD };
        input.u.ki.wVk     = vk;
        input.u.ki.dwFlags = keyUp ? NativeMethods.KEYEVENTF_KEYUP : 0;
        NativeMethods.SendInput(1, [input], InputSize);
    }

    private static async Task SendMouseClickAsync(ushort downFlag, ushort upFlag, int delayAfterMs, CancellationToken ct)
    {
        if (InterceptionSender.Shared.IsAvailable)
        {
            InterceptionSender.Shared.SendMouseButton(downFlag);
            await Task.Delay(10, ct);
            InterceptionSender.Shared.SendMouseButton(upFlag);
        }
        else
        {
            uint siDown = downFlag switch
            {
                InterceptionNative.MOUSE_LEFT_BUTTON_DOWN   => NativeMethods.MOUSEEVENTF_LEFTDOWN,
                InterceptionNative.MOUSE_RIGHT_BUTTON_DOWN  => NativeMethods.MOUSEEVENTF_RIGHTDOWN,
                InterceptionNative.MOUSE_MIDDLE_BUTTON_DOWN => NativeMethods.MOUSEEVENTF_MIDDLEDOWN,
                _ => 0
            };
            uint siUp = upFlag switch
            {
                InterceptionNative.MOUSE_LEFT_BUTTON_UP   => NativeMethods.MOUSEEVENTF_LEFTUP,
                InterceptionNative.MOUSE_RIGHT_BUTTON_UP  => NativeMethods.MOUSEEVENTF_RIGHTUP,
                InterceptionNative.MOUSE_MIDDLE_BUTTON_UP => NativeMethods.MOUSEEVENTF_MIDDLEUP,
                _ => 0
            };
            var down = new NativeMethods.INPUT { type = NativeMethods.INPUT_MOUSE };
            down.u.mi.dwFlags = siDown;
            var up = new NativeMethods.INPUT { type = NativeMethods.INPUT_MOUSE };
            up.u.mi.dwFlags = siUp;
            NativeMethods.SendInput(1, [down], InputSize);
            await Task.Delay(10, ct);
            NativeMethods.SendInput(1, [up], InputSize);
        }

        if (delayAfterMs > 0)
            await Task.Delay(delayAfterMs, ct);
    }

    private static void SendMouseMove(int x, int y, bool relativeToWindow)
    {
        int screenX = x, screenY = y;
        if (relativeToWindow)
        {
            var hwnd = FindGameWindow();
            if (hwnd != IntPtr.Zero)
            {
                var pt = new NativeMethods.POINT { X = x, Y = y };
                NativeMethods.ClientToScreen(hwnd, ref pt);
                screenX = pt.X;
                screenY = pt.Y;
            }
        }
        InterceptionSender.Shared.SendMouseMove(screenX, screenY);
    }

    private void ReportStatus(string msg) => StatusChanged?.Invoke(msg);
}
