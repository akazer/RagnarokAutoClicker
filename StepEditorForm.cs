namespace RagnarokAutoClicker;

public partial class StepEditorForm : Form
{
    public ActionStep Result { get; private set; } = new();

    private bool _recordingKey;

    public StepEditorForm(ActionStep? existing = null)
    {
        InitializeComponent();
        PopulateKeyCombo();

        if (existing != null)
            LoadStep(existing);

        UpdatePanelVisibility();
    }

    private void PopulateKeyCombo()
    {
        cmbKey.Items.AddRange(KeyHelper.AllNames);
        cmbKey.SelectedIndex = 0;
    }

    private void LoadStep(ActionStep step)
    {
        cmbType.SelectedItem = step.Type.ToString();
        cmbKey.SelectedItem  = step.KeyName;
        if (cmbKey.SelectedIndex < 0) cmbKey.Text = step.KeyName;

        nudX.Value           = step.X;
        nudY.Value           = step.Y;
        chkRelative.Checked  = step.RelativeToWindow;
        nudDelay.Value       = step.DelayAfterMs;
    }

    private void cmbType_SelectedIndexChanged(object sender, EventArgs e) =>
        UpdatePanelVisibility();

    private void UpdatePanelVisibility()
    {
        var type = SelectedType();
        bool isKey      = type is ActionType.KeyPress or ActionType.KeyDown or ActionType.KeyUp;
        bool isMouseMove = type is ActionType.MouseMove;
        bool isDelay    = type is ActionType.Delay;

        pnlKey.Visible   = isKey;
        pnlMouse.Visible = isMouseMove; // clicks use live cursor — no position config needed
        lblDelay.Text    = isDelay ? "Wait (ms):" : "Delay after (ms):";
    }

    private ActionType SelectedType() =>
        Enum.TryParse<ActionType>(cmbType.SelectedItem?.ToString(), out var t) ? t : ActionType.KeyPress;

    private void btnRecord_Click(object sender, EventArgs e)
    {
        _recordingKey = true;
        btnRecord.Text = "Press a key...";
        btnRecord.Focus();
    }

    private void btnRecord_KeyDown(object sender, KeyEventArgs e)
    {
        if (!_recordingKey) return;
        _recordingKey = false;
        string name = KeyHelper.FromKeys(e.KeyCode);
        cmbKey.SelectedItem = name;
        if (cmbKey.SelectedIndex < 0) cmbKey.Text = name;
        btnRecord.Text = "Record Key";
        e.Handled = true;
    }

    private void btnOk_Click(object sender, EventArgs e)
    {
        var type = SelectedType();
        string keyName = cmbKey.Text.Trim();

        Result = new ActionStep
        {
            Type             = type,
            VirtualKey       = KeyHelper.ToVirtualKey(keyName),
            KeyName          = keyName,
            X                = (int)nudX.Value,
            Y                = (int)nudY.Value,
            RelativeToWindow = chkRelative.Checked,
            DelayAfterMs     = (int)nudDelay.Value,
        };

        DialogResult = DialogResult.OK;
        Close();
    }

    private void btnCancel_Click(object sender, EventArgs e)
    {
        DialogResult = DialogResult.Cancel;
        Close();
    }

    /// <summary>Open a 3-second countdown so the user can hover over the game window.</summary>
    private void btnCapture_Click(object sender, EventArgs e)
    {
        btnCapture.Enabled = false;
        btnCapture.Text = "3...";
        var timer = new System.Windows.Forms.Timer { Interval = 1000 };
        int count = 3;
        timer.Tick += (_, _) =>
        {
            count--;
            if (count > 0)
            {
                btnCapture.Text = $"{count}...";
            }
            else
            {
                timer.Stop();
                NativeMethods.GetCursorPos(out var pt);
                nudX.Value = pt.X;
                nudY.Value = pt.Y;
                chkRelative.Checked = false; // captured as screen coords
                btnCapture.Text = "Capture";
                btnCapture.Enabled = true;
            }
        };
        timer.Start();
    }
}
