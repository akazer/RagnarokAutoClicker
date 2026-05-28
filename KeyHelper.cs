namespace RagnarokAutoClicker;

/// <summary>Helpers for mapping between Keys enum and friendly strings.</summary>
public static class KeyHelper
{
    // Common keys for Ragnarok-style games. Ordered for display in ComboBox.
    public static readonly (string Name, Keys Key)[] CommonKeys =
    [
        // Function keys
        ("F1",  Keys.F1),  ("F2",  Keys.F2),  ("F3",  Keys.F3),
        ("F4",  Keys.F4),  ("F5",  Keys.F5),  ("F6",  Keys.F6),
        ("F7",  Keys.F7),  ("F8",  Keys.F8),  ("F9",  Keys.F9),
        ("F10", Keys.F10), ("F11", Keys.F11), ("F12", Keys.F12),
        // Numbers
        ("0", Keys.D0), ("1", Keys.D1), ("2", Keys.D2), ("3", Keys.D3),
        ("4", Keys.D4), ("5", Keys.D5), ("6", Keys.D6), ("7", Keys.D7),
        ("8", Keys.D8), ("9", Keys.D9),
        // Numpad
        ("Num0", Keys.NumPad0), ("Num1", Keys.NumPad1), ("Num2", Keys.NumPad2),
        ("Num3", Keys.NumPad3), ("Num4", Keys.NumPad4), ("Num5", Keys.NumPad5),
        ("Num6", Keys.NumPad6), ("Num7", Keys.NumPad7), ("Num8", Keys.NumPad8),
        ("Num9", Keys.NumPad9),
        // Letters
        ("A", Keys.A), ("B", Keys.B), ("C", Keys.C), ("D", Keys.D),
        ("E", Keys.E), ("F", Keys.F), ("G", Keys.G), ("H", Keys.H),
        ("I", Keys.I), ("J", Keys.J), ("K", Keys.K), ("L", Keys.L),
        ("M", Keys.M), ("N", Keys.N), ("O", Keys.O), ("P", Keys.P),
        ("Q", Keys.Q), ("R", Keys.R), ("S", Keys.S), ("T", Keys.T),
        ("U", Keys.U), ("V", Keys.V), ("W", Keys.W), ("X", Keys.X),
        ("Y", Keys.Y), ("Z", Keys.Z),
        // Special
        ("Space",     Keys.Space),
        ("Enter",     Keys.Enter),
        ("Tab",       Keys.Tab),
        ("Escape",    Keys.Escape),
        ("Backspace", Keys.Back),
        ("Delete",    Keys.Delete),
        ("Insert",    Keys.Insert),
        ("Home",      Keys.Home),
        ("End",       Keys.End),
        ("PageUp",    Keys.PageUp),
        ("PageDown",  Keys.PageDown),
        ("Up",        Keys.Up),
        ("Down",      Keys.Down),
        ("Left",      Keys.Left),
        ("Right",     Keys.Right),
        ("Ctrl",      Keys.ControlKey),
        ("Alt",       Keys.Menu),
        ("Shift",     Keys.ShiftKey),
        ("CapsLock",  Keys.CapsLock),
        ("PrintScreen", Keys.PrintScreen),
        ("ScrollLock",  Keys.Scroll),
        ("Pause",       Keys.Pause),
        ("+",  Keys.Add),
        ("-",  Keys.Subtract),
        ("*",  Keys.Multiply),
        ("/",  Keys.Divide),
        (".",  Keys.Decimal),
    ];

    private static readonly Dictionary<string, Keys> _nameToKey =
        CommonKeys.ToDictionary(t => t.Name, t => t.Key, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<Keys, string> _keyToName =
        CommonKeys.ToDictionary(t => t.Key, t => t.Name);

    public static string[] AllNames => CommonKeys.Select(t => t.Name).ToArray();

    public static ushort ToVirtualKey(string name)
    {
        if (_nameToKey.TryGetValue(name, out var key))
            return (ushort)key;
        return 0;
    }

    public static string FromVirtualKey(ushort vk)
    {
        var key = (Keys)vk;
        return _keyToName.TryGetValue(key, out var name) ? name : key.ToString();
    }

    public static string FromKeys(Keys key)
    {
        var stripped = key & Keys.KeyCode; // remove modifier bits
        return _keyToName.TryGetValue(stripped, out var name) ? name : stripped.ToString();
    }
}
