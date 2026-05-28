# RagnarokAutoClicker — Project Notes

## What This Is
A C# WinForms macro tool for Ragnarok Online. Built to help the user with tendinitis.
Core concept: intercept a trigger key (e.g. F3), then fire a sequence of actions (key presses + mouse clicks).
Also supports HP% triggers: fires a macro automatically when HP drops below a threshold, read from TCP packets.

## Project Setup
- .NET 8 WinForms, `net8.0-windows`
- Must run as **administrator** — required because Ragnarok runs elevated and UIPI blocks input from lower-privilege processes
- `app.manifest` requests `requireAdministrator`
- `dotnet watch` for hot-reload requires an **elevated terminal** (not standard VS terminal)
- Build: `dotnet build`
- Release exe: `dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true`
- Output: `bin/Release/net8.0-windows/win-x64/publish/RagnarokAutoClicker.exe`

## Game Process Info
- Process name: **`Ragexe`** (not "Ragnarok", not "Ragnarok.exe")
- Executable: `C:\Gravity\Ragnarok\Ragnarok.exe`
- The game has GameGuard (nProtect) anticheat running
- User always runs **multiple Ragexe windows simultaneously** — all instance selectors must support choosing a specific PID
- The server is **ROLatam** (Brazilian server) — packet IDs are obfuscated and change every session

## Input Injection — Interception Driver (WORKING)
The **Interception kernel driver** (`interception.dll`) is the only input injection method that works through GameGuard.

- Driver installed via `interception_setup/`
- `interception.dll` must be next to the exe — it is configured in `.csproj` to copy automatically to both debug and release output via `CopyToOutputDirectory=PreserveNewest`
- `InterceptionSender.cs` wraps the driver: keyboard device 1, mouse device 11
- `SendKey` tries Interception first, falls back to `SendInput` if unavailable (SendInput is blocked by GameGuard)
- `SendMouseClickAsync` checks `IsAvailable` — if false, falls back to SendInput
- Check log for `Interception: context ready` on startup; if you see `interception.dll not found`, the DLL is missing from the output folder

### GameGuard blocks vary by server
- On some servers (e.g. ROLatam), even Interception may be blocked
- `SendInput returned 0 err=0` and `MouseClick fallback SendInput` in the log confirm GameGuard is blocking
- This is server-specific, not a code bug

## Input Injection — Legacy (DO NOT USE for GG-protected servers)

| Method | Result |
|--------|--------|
| `SendInput` | Returns 0, `GetLastError` = 0 (blocked by GameGuard) |
| `keybd_event` | Silently ignored |
| `PostMessage WM_KEYDOWN` | Delivered but game ignores it (uses DirectInput) |

## Critical Bug Fixed Early On — INPUT Struct Alignment
The `INPUT` union in `NativeMethods.cs` MUST be defined as two separate structs:
- `INPUTUNION` with `[StructLayout(LayoutKind.Explicit)]`, all members at `[FieldOffset(0)]`
- `INPUT` with `[StructLayout(LayoutKind.Sequential)]` containing `uint type` + `INPUTUNION u`

On 64-bit, the union auto-aligns to offset 8 (not 4). Using `[FieldOffset(4)]` directly inside INPUT is wrong and causes SendInput to silently drop every event.

## HP Trigger — Packet Sniffing (WORKING)
HP% triggers read HP from the game's TCP traffic via Npcap/SharpPcap. This is invisible to GameGuard.

### How it works
- `RoPacketSniffer.cs` captures TCP packets on the game's local port
- Parses `ZC_PAR_CHANGE` (and variants) — 8-byte packets: `[packetId:2][varId:2][value:4]`
- rAthena `_sp` enum varIDs: `SP_HP=5, SP_MAXHP=6, SP_SP=7, SP_MAXSP=8`
- Fires `HpUpdated(int hp, int maxHp)` event when both values are known
- `MacroEngine` subscribes to `HpUpdated` and calls `FireHpMacros(pct)`

### Packet ID obfuscation (ROLatam)
The server remaps canonical packet IDs (like `0x00B0`) to random IDs that change every session.
Auto-discovery: scan any 8-byte window where `varID ∈ {5,6,7,8}` and value is plausible (0–10,000,000).
Once discovered, `DiscoveredPacketId` is set and used for all subsequent parsing.

### MaxHp caching
Server only sends `SP_MAXHP` on login or equipment change. After engine restart mid-session, MaxHp is unknown → `HpUpdated` never fires.
Fix: `LastKnownMaxHp` is persisted in `HpConfig` (saved to `config.json` whenever MaxHp changes, via the 1-second stats timer in MainForm). On sniffer start, `SeedMaxHp(cfg.LastKnownMaxHp)` pre-populates MaxHp so HP macros work immediately.

### Critical: sniffer device singleton conflict
`CaptureDeviceList.Instance` returns **singleton** `LibPcapLiveDevice` objects. If two `RoPacketSniffer` instances both call `Open()` on the same device, the second overwrites the first's capture handle — breaking both.

**Rule:** Only one sniffer may be active at a time on the same device.
- MainForm has a `_previewSniffer` for the live stats display (stopped when engine is enabled)
- MacroEngine has `_hpSniffer` for triggering macros (started when engine is enabled)
- `EnableEngine()` calls `StopPreviewSniffer()` before `_engine.Enable()`
- `DisableEngine()` calls `StartPreviewSniffer()` after `_engine.Disable()`
- `StartPreviewSniffer()` returns immediately if `_engine.IsEnabled`

### Requires Npcap
Install from https://npcap.com. Sniffer returns an error string on failure (shown in UI).

## Architecture

### Core
- `MacroEngine.cs` — global `WH_KEYBOARD_LL` hook + HP polling via sniffer
- `Macro.cs` — `TriggerType` (KeyPress / HpBelow), trigger VK, HP threshold %, cooldown, steps
- `ActionStep.cs` — KeyPress, KeyDown, KeyUp, LeftClick, RightClick, MiddleClick, MouseMove, Delay
- `HpConfig.cs` — `ProcessName`, `SnifferPid`, `LastKnownMaxHp`
- `ConfigManager.cs` — JSON save/load to `config.json`
- `Logger.cs` — timestamped log to `macro_log.txt` next to the exe

### Input
- `InterceptionSender.cs` — Interception driver wrapper (keyboard dev=1, mouse dev=11)
- `InterceptionNative.cs` — P/Invoke for `interception.dll`
- `NativeMethods.cs` — Win32 P/Invoke (SendInput, hooks, etc.)

### HP / Packet
- `RoPacketSniffer.cs` — Npcap TCP capture, packet parsing, HP/SP extraction, auto-discovery

### UI
- `MainForm.cs/.Designer.cs` — macro list, enable toggle, master hotkey, game instance selector, live HP/SP stats
- `MacroEditorForm.cs/.Designer.cs` — configure a macro (trigger, steps, HP threshold)
- `StepEditorForm.cs` — configure a single action step
- `QuickHoldForm.cs` — shortcut to create hold-key macros
- `HotkeyPickerForm.cs` — captures key presses via `ProcessCmdKey` override
- `KeyHelper.cs` — VK code ↔ display name

## Key Implementation Notes
- F-keys MUST be captured via `ProcessCmdKey` override in dialogs, NOT `KeyDown` event
- Trigger VK stored as `private ushort _triggerVk` in MacroEditorForm (NOT as Tag — Tag causes unboxing crash)
- `LLKHF_INJECTED` flag (0x10) checked to skip our own injected keystrokes and prevent infinite loops
- `PassThrough = false` swallows the original trigger key (returns `IntPtr(1)` from hook)
- `_runLock` semaphore(1,1) with `WaitAsync(0)` prevents concurrent macro execution for one-shot macros
- Auto-repeat (hold) macros use `StartAutoRepeat` which runs independently without `_runLock`
- Hook watchdog reinstalls `WH_KEYBOARD_LL` every 10 seconds (Windows silently drops slow hooks)

## Main Form — Game Instance Selector
The main form has a "GAME INSTANCE" section (ComboBox + Refresh button) that lets the user pick which Ragexe PID to sniff. This controls `HpConfig.SnifferPid`. The preview sniffer restarts when the selection changes (unless the engine is enabled, in which case the engine sniffer picks it up on next enable).

## Live Stats Display
The main form shows live HP/SP from whichever sniffer is active (`_engine.ActiveSniffer ?? _previewSniffer`) via a 1-second `timerStats`. This is how the user confirms they're connected to the correct character. Whenever MaxHp changes, config is saved immediately.

## Debugging Tips
- `macro_log.txt` is next to the exe — always check it first
- `Hook: vk=NNN` lines show what keys the hook sees — confirm VK matches the configured trigger
- `Trigger matched: [F3] #N` confirms the macro fired
- `SendKey fallback SendInput: sent=0 err=0` = GameGuard blocking input
- `MouseClick fallback SendInput` = Interception `IsAvailable=false` (check DLL + driver)
- `Interception: interception.dll not found` = DLL not in output folder (check `.csproj` copy config)
- `Sniffer: DISCOVER pkt=0xXXXX` = auto-discovered obfuscated packet ID
- `HpPoller: started — N macro(s) (seeded MaxHp=N)` = HP trigger is active
- HP macros only fire when HP actually changes (take damage to generate a packet)

## Ways to Gather Knowledge
- The internal ways of how Ragnarok client and server are implemented can be found in OpenKore (an auto-play bot:  https://github.com/OpenKore/openkore), rAthena (an game emulator for private ragnarok servers: C:\Users\Leonardo Paz\Documents\Projects\rag_athena\05_rAthena_Emulator-28-11-2025_Compiled + Fix By Speedrun ) and Warp (a client patcher to modify existing ragnarok clients: C:\Users\Leonardo Paz\Documents\Projects\rag_athena\07_Warp 2025)
