namespace RagnarokAutoClicker;

// Small display item for the buff ComboBox.
internal record BuffItem(int EfstType, string Name)
{
    public override string ToString() => $"{Name}  (efst={EfstType})";
}

public partial class MacroEditorForm : Form
{
    public Macro Result { get; private set; } = new();
    private readonly List<ActionStep> _steps = [];
    private ushort _triggerVk;

    public MacroEditorForm(Macro? existing = null)
    {
        InitializeComponent();
        if (existing != null) LoadMacro(existing);
        RefreshStepList();
    }

    private void LoadMacro(Macro m)
    {
        cboTriggerType.SelectedIndex = m.TriggerType switch
        {
            TriggerType.HpBelow    => 1,
            TriggerType.BuffMissing => 2,
            _                      => 0,
        };

        _triggerVk             = m.TriggerVk;
        lblTriggerKey.Text     = m.TriggerKeyName.Length > 0 ? m.TriggerKeyName : "(none)";
        chkPassThrough.Checked = m.PassThrough;
        nudHpPct.Value         = Math.Clamp(m.HpThresholdPercent, 1, 99);
        nudCooldown.Value      = Math.Clamp(m.HpCooldownMs, 100, 60000);
        chkAutoRepeat.Checked     = m.AutoRepeat;
        nudRepeatInterval.Value   = Math.Clamp(m.RepeatIntervalMs, 1, 9999);
        nudRepeatInterval.Enabled = m.AutoRepeat;
        nudBuffCooldown.Value     = Math.Clamp(m.BuffCooldownMs, 500, 60000);

        // Select the saved buff in the ComboBox.
        for (int i = 0; i < cboBuffEfst.Items.Count; i++)
        {
            if (cboBuffEfst.Items[i] is BuffItem bi && bi.EfstType == m.BuffEfstType)
            {
                cboBuffEfst.SelectedIndex = i;
                break;
            }
        }

        _steps.AddRange(m.Steps);
        UpdateTriggerPanels();
    }

    private void cboTriggerType_SelectedIndexChanged(object sender, EventArgs e) =>
        UpdateTriggerPanels();

    private void UpdateTriggerPanels()
    {
        int idx = cboTriggerType.SelectedIndex;
        pnlKeyTrigger.Visible  = idx == 0;
        pnlHpTrigger.Visible   = idx == 1;
        pnlBuffTrigger.Visible = idx == 2;
    }

    // ── Steps ─────────────────────────────────────────────────────────────────

    private void RefreshStepList()
    {
        lstSteps.BeginUpdate();
        lstSteps.Items.Clear();
        for (int i = 0; i < _steps.Count; i++)
            lstSteps.Items.Add($"{i + 1,2}. {_steps[i].Description}");
        lstSteps.EndUpdate();
        UpdateStepButtons();
    }

    private void UpdateStepButtons()
    {
        bool sel = lstSteps.SelectedIndex >= 0;
        btnEditStep.Enabled   = sel;
        btnDeleteStep.Enabled = sel;
        btnMoveUp.Enabled     = sel && lstSteps.SelectedIndex > 0;
        btnMoveDown.Enabled   = sel && lstSteps.SelectedIndex < _steps.Count - 1;
    }

    private void lstSteps_SelectedIndexChanged(object sender, EventArgs e) => UpdateStepButtons();
    private void lstSteps_DoubleClick(object sender, EventArgs e) => btnEditStep_Click(sender, e);

    private void btnRecordTrigger_Click(object sender, EventArgs e)
    {
        using var dlg = new HotkeyPickerForm(_triggerVk);
        if (dlg.ShowDialog(this) == DialogResult.OK && dlg.ChosenVk != 0)
        {
            _triggerVk         = dlg.ChosenVk;
            lblTriggerKey.Text = KeyHelper.FromVirtualKey(_triggerVk);
        }
    }

    private void btnAddStep_Click(object sender, EventArgs e)
    {
        using var dlg = new StepEditorForm();
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        int idx = lstSteps.SelectedIndex;
        if (idx >= 0) _steps.Insert(idx + 1, dlg.Result);
        else _steps.Add(dlg.Result);
        RefreshStepList();
    }

    private void btnEditStep_Click(object sender, EventArgs e)
    {
        int idx = lstSteps.SelectedIndex;
        if (idx < 0) return;
        using var dlg = new StepEditorForm(_steps[idx]);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _steps[idx] = dlg.Result;
        RefreshStepList();
        lstSteps.SelectedIndex = idx;
    }

    private void btnDeleteStep_Click(object sender, EventArgs e)
    {
        int idx = lstSteps.SelectedIndex;
        if (idx < 0) return;
        _steps.RemoveAt(idx);
        RefreshStepList();
        if (_steps.Count > 0) lstSteps.SelectedIndex = Math.Min(idx, _steps.Count - 1);
    }

    private void btnMoveUp_Click(object sender, EventArgs e)
    {
        int idx = lstSteps.SelectedIndex;
        if (idx <= 0) return;
        (_steps[idx], _steps[idx - 1]) = (_steps[idx - 1], _steps[idx]);
        RefreshStepList();
        lstSteps.SelectedIndex = idx - 1;
    }

    private void btnMoveDown_Click(object sender, EventArgs e)
    {
        int idx = lstSteps.SelectedIndex;
        if (idx < 0 || idx >= _steps.Count - 1) return;
        (_steps[idx], _steps[idx + 1]) = (_steps[idx + 1], _steps[idx]);
        RefreshStepList();
        lstSteps.SelectedIndex = idx + 1;
    }

    // ── OK / Cancel ───────────────────────────────────────────────────────────

    private void btnOk_Click(object sender, EventArgs e)
    {
        int idx = cboTriggerType.SelectedIndex;

        if (idx == 0 && _triggerVk == 0)
        {
            MessageBox.Show("Please set a trigger key.", "Missing Trigger",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        int buffEfst = (cboBuffEfst.SelectedItem as BuffItem)?.EfstType ?? 0;

        Result = new Macro
        {
            TriggerType        = idx switch { 1 => TriggerType.HpBelow, 2 => TriggerType.BuffMissing, _ => TriggerType.KeyPress },
            TriggerVk          = idx == 0 ? _triggerVk : (ushort)0,
            TriggerKeyName     = idx == 0 ? (lblTriggerKey.Text == "(none)" ? "" : lblTriggerKey.Text) : "",
            PassThrough        = idx == 0 && chkPassThrough.Checked,
            AutoRepeat         = idx == 0 && chkAutoRepeat.Checked,
            RepeatIntervalMs   = (int)nudRepeatInterval.Value,
            HpThresholdPercent = (int)nudHpPct.Value,
            HpCooldownMs       = (int)nudCooldown.Value,
            BuffEfstType       = buffEfst,
            BuffCooldownMs     = (int)nudBuffCooldown.Value,
            Enabled            = true,
            Steps              = [.._steps]
        };
        DialogResult = DialogResult.OK;
        Close();
    }

    private void btnCancel_Click(object sender, EventArgs e)
    {
        DialogResult = DialogResult.Cancel;
        Close();
    }
}
