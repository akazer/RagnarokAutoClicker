using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace RagnarokAutoClicker;

public class MacroEngine : IDisposable
{
    private IntPtr _hook = IntPtr.Zero;
    private NativeMethods.LowLevelKeyboardProc? _proc;
    private IReadOnlyList<Macro> _macros = [];
    private readonly SemaphoreSlim _runLock = new(1, 1);
    private readonly ConcurrentDictionary<ushort, CancellationTokenSource> _repeatTasks = new();

    private static readonly int InputSize = Marshal.SizeOf<NativeMethods.INPUT>();

    // Sniffer (shared for HP and buff triggers)
    private HpConfig?                            _hpConfig;
    private RoPacketSniffer?                     _hpSniffer;
    private readonly Dictionary<Macro, DateTime> _hpLastFire   = [];
    private readonly Dictionary<Macro, DateTime> _buffLastFire = [];

    // Buff polling timer — checks BuffMissing macros on a fixed interval.
    private System.Timers.Timer? _buffPollTimer;

    // Hook watchdog — reinstalls WH_KEYBOARD_LL if Windows silently drops it.
    private System.Timers.Timer?    _hookWatchdog;
    private SynchronizationContext? _uiContext;

    public bool IsEnabled { get; private set; }
    internal RoPacketSniffer? ActiveSniffer => _hpSniffer;
    public event Action<string>? StatusChanged;
    private int _triggerCount;

    // -------------------------------------------------------------------------
    // Enable / Disable
    // -------------------------------------------------------------------------

    public void Enable(IReadOnlyList<Macro> macros, HpConfig? hpConfig = null)
    {
        Disable();
        _uiContext    = SynchronizationContext.Current;
        _macros       = macros;
        _hpConfig     = hpConfig;
        _triggerCount = 0;

        _proc = HookCallback;
        InstallHook();

        Log($"Enable: hook={_hook:X} macros={macros.Count} isEnabled={IsEnabled}");
        foreach (var m in macros)
            Log($"  macro: trigger={m.TriggerType} key={m.TriggerKeyName} vk={m.TriggerVk} hp={m.HpThresholdPercent}% buff={m.BuffEfstType} steps={m.Steps.Count}");

        StartSniffer(macros, hpConfig);
        StartHookWatchdog();
        Report(IsEnabled ? "Listening..." : "Failed to install hook.");
    }

    public void Disable()
    {
        foreach (var cts in _repeatTasks.Values) { cts.Cancel(); cts.Dispose(); }
        _repeatTasks.Clear();

        _hookWatchdog?.Stop();
        _hookWatchdog?.Dispose();
        _hookWatchdog = null;

        _buffPollTimer?.Stop();
        _buffPollTimer?.Dispose();
        _buffPollTimer = null;

        _hpSniffer?.Dispose(); _hpSniffer = null;
        _hpLastFire.Clear();
        _buffLastFire.Clear();

        if (_hook != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
        IsEnabled = false;
        Log("Disabled.");
    }

    // ── Hook management ──────────────────────────────────────────────────────

    private void InstallHook()
    {
        if (_hook != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
        var hMod = NativeMethods.GetModuleHandle(null);
        _hook     = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _proc!, hMod, 0);
        IsEnabled = _hook != IntPtr.Zero;
    }

    private void StartHookWatchdog()
    {
        _hookWatchdog = new System.Timers.Timer(10_000);
        _hookWatchdog.Elapsed += (_, _) =>
        {
            if (!IsEnabled) return;
            if (_uiContext != null)
                _uiContext.Post(_ => { if (IsEnabled) { InstallHook(); Log($"HookWatchdog: reinstalled hook={_hook:X}"); } }, null);
            else
            {
                InstallHook();
                Log($"HookWatchdog: reinstalled hook={_hook:X} (no UI context)");
            }
        };
        _hookWatchdog.Start();
    }

    // ── Sniffer startup (HP + buff triggers share one sniffer) ───────────────

    private void StartSniffer(IReadOnlyList<Macro> macros, HpConfig? cfg)
    {
        bool needsHp   = macros.Any(m => m.TriggerType == TriggerType.HpBelow);
        bool needsBuff = macros.Any(m => m.TriggerType == TriggerType.BuffMissing);
        if ((!needsHp && !needsBuff) || cfg is null) return;

        _hpLastFire.Clear();
        _buffLastFire.Clear();

        _hpSniffer = new RoPacketSniffer();
        string? err = _hpSniffer.Start(cfg.ProcessName, cfg.SnifferPid);
        if (err != null)
        {
            Log($"Sniffer: failed — {err}");
            _hpSniffer.Dispose();
            _hpSniffer = null;
            return;
        }

        if (cfg.LastKnownMaxHp > 0)
            _hpSniffer.SeedMaxHp(cfg.LastKnownMaxHp);

        if (needsHp)
        {
            _hpSniffer.HpUpdated += (hp, maxHp) =>
            {
                cfg.LastKnownMaxHp = maxHp;
                FireHpMacros((double)hp / maxHp * 100.0);
            };
        }

        if (needsBuff)
        {
            // Poll every 500 ms to catch buffs that expired without a state-change packet.
            _buffPollTimer = new System.Timers.Timer(500);
            _buffPollTimer.Elapsed += (_, _) => { if (IsEnabled) FireBuffMacros(); };
            _buffPollTimer.Start();
        }

        int hpCount   = macros.Count(m => m.TriggerType == TriggerType.HpBelow);
        int buffCount = macros.Count(m => m.TriggerType == TriggerType.BuffMissing);
        Log($"Sniffer: started — {hpCount} HP macro(s), {buffCount} buff macro(s)" +
            (cfg.LastKnownMaxHp > 0 ? $" (seeded MaxHp={cfg.LastKnownMaxHp})" : ""));
    }

    // ── HP macros ────────────────────────────────────────────────────────────

    private void FireHpMacros(double pct)
    {
        var now = DateTime.UtcNow;
        foreach (var macro in _macros)
        {
            if (!macro.Enabled || macro.TriggerType != TriggerType.HpBelow) continue;
            if (pct >= macro.HpThresholdPercent) continue;

            var last = _hpLastFire.TryGetValue(macro, out var t) ? t : DateTime.MinValue;
            if ((now - last).TotalMilliseconds < macro.HpCooldownMs) continue;

            _hpLastFire[macro] = now;
            Log($"HpPoller: HP={pct:F1}% < {macro.HpThresholdPercent}% → firing (cooldown={macro.HpCooldownMs}ms)");
            int count = Interlocked.Increment(ref _triggerCount);
            Report($"[HP<{macro.HpThresholdPercent}%] #{count} — running...");
            _ = Task.Run(() => RunMacroAsync(macro));
        }
    }

    // ── Buff macros ───────────────────────────────────────────────────────────

    private void FireBuffMacros()
    {
        if (_hpSniffer == null) return;
        var now    = DateTime.UtcNow;
        var buffs  = _hpSniffer.ActiveBuffs;

        foreach (var macro in _macros)
        {
            if (!macro.Enabled || macro.TriggerType != TriggerType.BuffMissing) continue;

            // Fire only when the buff is absent.
            if (buffs.ContainsKey(macro.BuffEfstType)) continue;

            var last = _buffLastFire.TryGetValue(macro, out var t) ? t : DateTime.MinValue;
            if ((now - last).TotalMilliseconds < macro.BuffCooldownMs) continue;

            _buffLastFire[macro] = now;
            string buffName = EfstNames.GetName(macro.BuffEfstType);
            Log($"BuffPoller: {buffName} missing → firing (cooldown={macro.BuffCooldownMs}ms)");
            int count = Interlocked.Increment(ref _triggerCount);
            Report($"[!{buffName}] #{count} — running...");
            _ = Task.Run(() => RunMacroAsync(macro));
        }
    }

    // -------------------------------------------------------------------------
    // Hook callback
    // -------------------------------------------------------------------------

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode == NativeMethods.HC_ACTION)
        {
            uint msg    = (uint)wParam;
            var  kb     = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
            bool injected = (kb.flags & NativeMethods.LLKHF_INJECTED) != 0;

            Log($"Hook: vk={kb.vkCode} injected={injected} msg=0x{msg:X}");

            if (!injected)
            {
                bool isDown = msg == NativeMethods.WM_KEYDOWN   || msg == NativeMethods.WM_SYSKEYDOWN;
                bool isUp   = msg == NativeMethods.WM_KEYUP     || msg == NativeMethods.WM_SYSKEYUP;

                if (isDown)
                {
                    var macro = _macros.FirstOrDefault(m =>
                        m.Enabled &&
                        m.TriggerType == TriggerType.KeyPress &&
                        m.TriggerVk == (ushort)kb.vkCode);

                    if (macro != null)
                    {
                        if (macro.AutoRepeat)
                        {
                            StartAutoRepeat(macro);
                        }
                        else
                        {
                            int count = Interlocked.Increment(ref _triggerCount);
                            Log($"Trigger matched: [{macro.TriggerKeyName}] #{count}");
                            Report($"[{macro.TriggerKeyName}] triggered #{count} — running...");
                            _ = Task.Run(() => RunMacroAsync(macro));
                        }

                        if (!macro.PassThrough)
                            return (IntPtr)1;
                    }
                }
                else if (isUp)
                {
                    StopAutoRepeat((ushort)kb.vkCode);
                }
            }
        }

        return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private void StartAutoRepeat(Macro macro)
    {
        if (_repeatTasks.ContainsKey(macro.TriggerVk)) return;

        var cts = new CancellationTokenSource();
        if (!_repeatTasks.TryAdd(macro.TriggerVk, cts)) { cts.Dispose(); return; }

        var token = cts.Token;
        int count = Interlocked.Increment(ref _triggerCount);
        Log($"AutoRepeat start: [{macro.TriggerKeyName}] #{count} interval={macro.RepeatIntervalMs}ms");
        Report($"[{macro.TriggerKeyName}] ↻ hold #{count} — repeating...");

        _ = Task.Run(async () =>
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    foreach (var step in macro.Steps)
                        await ExecuteStepAsync(step);

                    if (macro.RepeatIntervalMs > 0)
                        await Task.Delay(macro.RepeatIntervalMs, token);
                }
            }
            catch (OperationCanceledException) { }
            finally
            {
                _repeatTasks.TryRemove(
                    new KeyValuePair<ushort, CancellationTokenSource>(macro.TriggerVk, cts));
                cts.Dispose();
                Report($"[{macro.TriggerKeyName}] hold stopped — listening...");
                Log($"AutoRepeat stop: [{macro.TriggerKeyName}]");
            }
        }, token);
    }

    private void StopAutoRepeat(ushort vk)
    {
        if (_repeatTasks.TryRemove(vk, out var cts))
        {
            cts.Cancel();
            cts.Dispose();
        }
    }

    // -------------------------------------------------------------------------
    // Macro execution
    // -------------------------------------------------------------------------

    private async Task RunMacroAsync(Macro macro)
    {
        if (!await _runLock.WaitAsync(0))
        {
            Log("RunMacro: skipped — lock busy");
            Report("skipped — still running");
            return;
        }
        try
        {
            var hwnd = FindGameWindow();
            Log($"RunMacro: [{macro.TriggerKeyName}] steps={macro.Steps.Count} hwnd=0x{hwnd:X}");
            Report($"[{macro.TriggerKeyName}] {macro.Steps.Count} steps  hwnd=0x{hwnd:X}");

            for (int i = 0; i < macro.Steps.Count; i++)
            {
                var step = macro.Steps[i];
                Log($"  step {i + 1}/{macro.Steps.Count}: type={step.Type} vk={step.VirtualKey} delay={step.DelayAfterMs}");
                Report($"  step {i + 1}: {step.Description}  vk={step.VirtualKey}");
                await ExecuteStepAsync(step);
            }

            Log($"RunMacro: [{macro.TriggerKeyName}] done");
            Report($"[{macro.TriggerKeyName}] done — listening...");
        }
        catch (Exception ex)
        {
            Log($"RunMacro exception: {ex}");
            Report($"Error: {ex.Message}");
        }
        finally
        {
            _runLock.Release();
        }
    }

    private async Task ExecuteStepAsync(ActionStep step)
    {
        switch (step.Type)
        {
            case ActionType.KeyPress:
                SendKey(step.VirtualKey, keyUp: false);
                await Task.Delay(Math.Max(1, step.DelayAfterMs / 2));
                SendKey(step.VirtualKey, keyUp: true);
                await Task.Delay(Math.Max(1, step.DelayAfterMs / 2));
                return;

            case ActionType.KeyDown:
                SendKey(step.VirtualKey, keyUp: false);
                break;

            case ActionType.KeyUp:
                SendKey(step.VirtualKey, keyUp: true);
                break;

            case ActionType.LeftClick:
                await SendMouseClickAsync(InterceptionNative.MOUSE_LEFT_BUTTON_DOWN,   InterceptionNative.MOUSE_LEFT_BUTTON_UP,   step.DelayAfterMs);
                return;

            case ActionType.RightClick:
                await SendMouseClickAsync(InterceptionNative.MOUSE_RIGHT_BUTTON_DOWN,  InterceptionNative.MOUSE_RIGHT_BUTTON_UP,  step.DelayAfterMs);
                return;

            case ActionType.MiddleClick:
                await SendMouseClickAsync(InterceptionNative.MOUSE_MIDDLE_BUTTON_DOWN, InterceptionNative.MOUSE_MIDDLE_BUTTON_UP, step.DelayAfterMs);
                return;

            case ActionType.MouseMove:
                SendMouseMove(step.X, step.Y, step.RelativeToWindow);
                break;

            case ActionType.Delay:
                await Task.Delay(step.DelayAfterMs);
                return;
        }

        if (step.DelayAfterMs > 0)
            await Task.Delay(step.DelayAfterMs);
    }

    // -------------------------------------------------------------------------
    // Input sending
    // -------------------------------------------------------------------------

    private void SendKey(ushort vk, bool keyUp)
    {
        Log($"SendKey: vk={vk} keyUp={keyUp}");

        if (InterceptionSender.Shared.SendKey(vk, keyUp))
            return;

        byte scan  = (byte)NativeMethods.MapVirtualKey(vk, 0);
        var  input = new NativeMethods.INPUT { type = NativeMethods.INPUT_KEYBOARD };
        input.u.ki.wVk     = vk;
        input.u.ki.wScan   = scan;
        input.u.ki.dwFlags = keyUp ? NativeMethods.KEYEVENTF_KEYUP : 0u;
        uint sent = NativeMethods.SendInput(1, [input], InputSize);
        int  err  = Marshal.GetLastWin32Error();
        Log($"SendKey fallback SendInput: sent={sent} err={err}");
    }

    private async Task SendMouseClickAsync(ushort downFlag, ushort upFlag, int delayAfterMs)
    {
        Log($"MouseClick: downFlag=0x{downFlag:X} upFlag=0x{upFlag:X}");

        if (InterceptionSender.Shared.IsAvailable)
        {
            InterceptionSender.Shared.SendMouseButton(downFlag);
            await Task.Delay(10);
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
            await Task.Delay(10);
            NativeMethods.SendInput(1, [up], InputSize);
            Log("MouseClick fallback SendInput");
        }

        if (delayAfterMs > 0)
            await Task.Delay(delayAfterMs);
    }

    private void SendMouseMove(int x, int y, bool relativeToWindow)
    {
        int screenX = x, screenY = y;
        if (relativeToWindow)
        {
            var hwnd = FindGameWindow();
            if (hwnd == IntPtr.Zero) return;
            var pt = new NativeMethods.POINT { X = x, Y = y };
            NativeMethods.ClientToScreen(hwnd, ref pt);
            screenX = pt.X; screenY = pt.Y;
        }
        InterceptionSender.Shared.SendMouseMove(screenX, screenY);
    }

    // -------------------------------------------------------------------------
    // Window finder
    // -------------------------------------------------------------------------

    public static IntPtr FindGameWindow()
    {
        var proc = Process.GetProcessesByName("Ragexe").FirstOrDefault();
        if (proc != null && proc.MainWindowHandle != IntPtr.Zero)
            return proc.MainWindowHandle;

        foreach (var cls in new[] { "RAGNAROK", "RAGEXE", "GAMEBRYO APP" })
        {
            var h = NativeMethods.FindWindow(cls, null);
            if (h != IntPtr.Zero) return h;
        }
        return NativeMethods.FindWindow(null, "Ragnarok");
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private static void Log(string msg) => Logger.Log(msg);
    private void Report(string msg) => StatusChanged?.Invoke(msg);

    public void Dispose() => Disable();
}
