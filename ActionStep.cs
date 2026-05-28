using System.Text.Json.Serialization;

namespace RagnarokAutoClicker;

public enum ActionType
{
    KeyPress,
    KeyDown,
    KeyUp,
    LeftClick,
    RightClick,
    MiddleClick,
    MouseMove,
    Delay
}

public class ActionStep
{
    public ActionType Type { get; set; } = ActionType.KeyPress;

    // Key actions
    public ushort VirtualKey { get; set; }
    public string KeyName { get; set; } = "";

    // Mouse actions
    public int X { get; set; }
    public int Y { get; set; }
    public bool RelativeToWindow { get; set; } = true;

    // All actions (except Delay, which uses this as the wait duration)
    public int DelayAfterMs { get; set; } = 20;

    [JsonIgnore]
    public string ShortDesc => Type switch
    {
        ActionType.KeyPress    => $"Press {KeyName}",
        ActionType.KeyDown     => $"Down {KeyName}",
        ActionType.KeyUp       => $"Up {KeyName}",
        ActionType.LeftClick   => "LClick",
        ActionType.RightClick  => "RClick",
        ActionType.MiddleClick => "MClick",
        ActionType.MouseMove   => $"Move({X},{Y})",
        ActionType.Delay       => $"Wait {DelayAfterMs}ms",
        _                      => "?"
    };

    [JsonIgnore]
    public string Description => Type switch
    {
        ActionType.KeyPress    => $"Key Press    [{KeyName,-10}]  wait {DelayAfterMs}ms",
        ActionType.KeyDown     => $"Key Down     [{KeyName,-10}]  wait {DelayAfterMs}ms",
        ActionType.KeyUp       => $"Key Up       [{KeyName,-10}]  wait {DelayAfterMs}ms",
        ActionType.LeftClick   => $"Left Click   [at cursor]  wait {DelayAfterMs}ms",
        ActionType.RightClick  => $"Right Click  [at cursor]  wait {DelayAfterMs}ms",
        ActionType.MiddleClick => $"Middle Click [at cursor]  wait {DelayAfterMs}ms",
        ActionType.MouseMove   => $"Mouse Move   ({X,4}, {Y,4}){RelSuffix}  wait {DelayAfterMs}ms",
        ActionType.Delay       => $"Wait {DelayAfterMs}ms",
        _                      => "Unknown"
    };

    private string RelSuffix => RelativeToWindow ? " [window]" : " [screen]";
}
