using System.Text.Json.Serialization;

namespace RagnarokAutoClicker;

public enum TriggerType { KeyPress, HpBelow, BuffMissing }

public class Macro
{
    public TriggerType TriggerType        { get; set; } = TriggerType.KeyPress;
    public ushort      TriggerVk          { get; set; }
    public string      TriggerKeyName     { get; set; } = "";
    public bool        PassThrough        { get; set; } = true;
    public int         HpThresholdPercent { get; set; } = 50;
    public int         HpCooldownMs       { get; set; } = 2000;

    // BuffMissing: fires when the buff is absent; fires again only after CooldownMs.
    public int BuffEfstType   { get; set; }        // efst_type index (e.g. 10 = Blessing)
    public int BuffCooldownMs { get; set; } = 3000; // min ms between retriggers

    public bool Enabled          { get; set; } = true;
    public bool AutoRepeat       { get; set; } = false;
    public int  RepeatIntervalMs { get; set; } = 50;

    public List<ActionStep> Steps { get; set; } = [];

    [JsonIgnore]
    public string Summary
    {
        get
        {
            string steps = Steps.Count == 0
                ? "(no steps)"
                : string.Join(" → ", Steps.Select(s => s.ShortDesc));

            return TriggerType switch
            {
                TriggerType.HpBelow    => $"[HP<{HpThresholdPercent}%]  {steps}",
                TriggerType.BuffMissing => $"[!{EfstNames.GetName(BuffEfstType)}]  {steps}",
                _                      => $"[{TriggerKeyName,-5}]{(AutoRepeat ? " ↻" : "  ")} {steps}",
            };
        }
    }
}
