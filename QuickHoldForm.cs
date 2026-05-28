namespace RagnarokAutoClicker;

public class QuickHoldForm : Form
{
    public Macro? Result { get; private set; }

    private ushort _triggerVk;
    private ushort _actionVk;

    private readonly Label        _lblTriggerKey;
    private readonly Label        _lblActionKey;
    private readonly CheckBox     _chkSameKey;
    private readonly CheckBox     _chkClick;
    private readonly Button       _btnSetAction;
    private readonly NumericUpDown _nudInterval;

    public QuickHoldForm(bool withClick = false)
    {
        Text            = withClick ? "Quick Setup: Hold Key + Click" : "Quick Setup: Hold Key";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox     = false;
        MinimizeBox     = false;
        StartPosition   = FormStartPosition.CenterParent;
        ClientSize      = new Size(440, 232);
        Font            = new Font("Segoe UI", 9f);

        int y = 14;

        // ── Trigger key ────────────────────────────────────────────────────────
        _lblTriggerKey = KeyLabel("(none)", 156, y);
        var btnSetTrigger = new Button { Text = "Set...", Left = 244, Top = y + 1, Width = 56, Height = 26, FlatStyle = FlatStyle.Flat };
        btnSetTrigger.Click += (_, _) => PickTrigger();
        Controls.Add(new Label { Text = "Hold key (trigger):", Left = 12, Top = y + 4, Width = 140 });
        Controls.Add(_lblTriggerKey);
        Controls.Add(btnSetTrigger);
        y += 36;

        // ── Action key ─────────────────────────────────────────────────────────
        _lblActionKey = KeyLabel("(none)", 156, y, Color.FromArgb(100, 40, 180));
        _btnSetAction = new Button { Text = "Set...", Left = 244, Top = y + 1, Width = 56, Height = 26, FlatStyle = FlatStyle.Flat };
        _btnSetAction.Click += (_, _) => PickAction();
        _chkSameKey = new CheckBox { Text = "same as trigger", Left = 308, Top = y + 4, Width = 120, Checked = true };
        _chkSameKey.CheckedChanged += (_, _) => OnSameKeyChanged();
        Controls.Add(new Label { Text = "Press key (action):", Left = 12, Top = y + 4, Width = 140 });
        Controls.Add(_lblActionKey);
        Controls.Add(_btnSetAction);
        Controls.Add(_chkSameKey);
        y += 36;

        // ── Also click ─────────────────────────────────────────────────────────
        _chkClick = new CheckBox { Text = "Also left-click at cursor", Left = 12, Top = y + 2, Width = 200, Checked = withClick };
        Controls.Add(_chkClick);
        y += 30;

        // ── Repeat interval ────────────────────────────────────────────────────
        _nudInterval = new NumericUpDown
        {
            Left = 156, Top = y, Width = 72, Height = 26,
            Minimum = 1, Maximum = 9999, Value = 50, Increment = 10
        };
        Controls.Add(new Label { Text = "Repeat every:", Left = 12, Top = y + 4, Width = 140 });
        Controls.Add(_nudInterval);
        Controls.Add(new Label { Text = "ms", Left = 234, Top = y + 4, Width = 30, ForeColor = Color.DimGray });
        y += 36;

        // ── Tip ────────────────────────────────────────────────────────────────
        Controls.Add(new Label
        {
            Text = "Hold the trigger key to spam the action. Release to stop.",
            Left = 12, Top = y, Width = 416,
            ForeColor = Color.DimGray,
            Font = new Font("Segoe UI", 8f, FontStyle.Italic)
        });
        y += 26;

        // ── Separator ──────────────────────────────────────────────────────────
        Controls.Add(new Label { Left = 12, Top = y, Width = 416, Height = 1, BackColor = Color.FromArgb(200, 200, 210) });
        y += 10;

        // ── Footer ─────────────────────────────────────────────────────────────
        var btnCancel = new Button { Text = "Cancel", Left = 232, Top = y, Width = 88, Height = 28, FlatStyle = FlatStyle.Flat };
        btnCancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

        var btnOk = new Button
        {
            Text = "Create Macro", Left = 328, Top = y, Width = 100, Height = 28,
            BackColor = Color.FromArgb(60, 160, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
        };
        btnOk.FlatAppearance.BorderSize = 0;
        btnOk.Click += (_, _) => TryCreate();

        Controls.Add(btnCancel);
        Controls.Add(btnOk);

        AcceptButton = btnOk;
        CancelButton = btnCancel;

        OnSameKeyChanged(); // init state
    }

    private static Label KeyLabel(string text, int x, int y, Color? color = null) => new()
    {
        Text        = text, Left = x, Top = y, Width = 82, Height = 26,
        Font        = new Font("Segoe UI", 10f, FontStyle.Bold),
        ForeColor   = color ?? Color.FromArgb(40, 90, 190),
        BorderStyle = BorderStyle.FixedSingle,
        TextAlign   = ContentAlignment.MiddleCenter,
        BackColor   = Color.FromArgb(240, 245, 255)
    };

    private void PickTrigger()
    {
        using var dlg = new HotkeyPickerForm(_triggerVk);
        if (dlg.ShowDialog(this) != DialogResult.OK || dlg.ChosenVk == 0) return;
        _triggerVk = dlg.ChosenVk;
        _lblTriggerKey.Text = KeyHelper.FromVirtualKey(_triggerVk);
        if (_chkSameKey.Checked)
        {
            _actionVk = _triggerVk;
            _lblActionKey.Text = _lblTriggerKey.Text;
        }
    }

    private void PickAction()
    {
        using var dlg = new HotkeyPickerForm(_actionVk);
        if (dlg.ShowDialog(this) != DialogResult.OK || dlg.ChosenVk == 0) return;
        _actionVk = dlg.ChosenVk;
        _lblActionKey.Text = KeyHelper.FromVirtualKey(_actionVk);
    }

    private void OnSameKeyChanged()
    {
        bool same = _chkSameKey.Checked;
        _btnSetAction.Enabled = !same;
        if (same)
        {
            _actionVk = _triggerVk;
            _lblActionKey.Text = _lblTriggerKey.Text;
        }
    }

    private void TryCreate()
    {
        if (_triggerVk == 0)
        {
            MessageBox.Show("Please set a trigger key.", "Missing Key",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (_actionVk == 0 && !_chkClick.Checked)
        {
            MessageBox.Show("Please set an action key or enable left-click.", "Missing Action",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var steps = new List<ActionStep>();
        if (_actionVk != 0)
            steps.Add(new ActionStep
            {
                Type = ActionType.KeyPress,
                VirtualKey = _actionVk,
                KeyName = KeyHelper.FromVirtualKey(_actionVk),
                DelayAfterMs = 20
            });
        if (_chkClick.Checked)
            steps.Add(new ActionStep { Type = ActionType.LeftClick, DelayAfterMs = 20 });

        Result = new Macro
        {
            TriggerType      = TriggerType.KeyPress,
            TriggerVk        = _triggerVk,
            TriggerKeyName   = KeyHelper.FromVirtualKey(_triggerVk),
            PassThrough      = false,
            AutoRepeat       = true,
            RepeatIntervalMs = (int)_nudInterval.Value,
            Enabled          = true,
            Steps            = steps
        };
        DialogResult = DialogResult.OK;
        Close();
    }
}
