namespace RagnarokAutoClicker;

partial class MacroEditorForm
{
    private System.ComponentModel.IContainer components = null;

    // Trigger type
    private Label    lblTriggerType;
    private ComboBox cboTriggerType;

    // Key-trigger panel
    private Panel    pnlKeyTrigger;
    private Label    lblTriggerKey;
    private Button   btnRecordTrigger;
    private CheckBox chkPassThrough;

    // HP-trigger panel
    private Panel         pnlHpTrigger;
    private Label         lblHpPct;
    private NumericUpDown nudHpPct;
    private Label         lblHpPctSuffix;
    private Label         lblCooldown;
    private NumericUpDown nudCooldown;
    private Label         lblCooldownSuffix;

    // Buff-trigger panel
    private Panel         pnlBuffTrigger;
    private Label         lblBuffSelect;
    private ComboBox      cboBuffEfst;
    private Label         lblBuffCooldown;
    private NumericUpDown nudBuffCooldown;
    private Label         lblBuffCooldownSuffix;

    // Auto-repeat (inside pnlKeyTrigger)
    private CheckBox      chkAutoRepeat;
    private NumericUpDown nudRepeatInterval;

    // Steps
    private ListBox lstSteps;
    private Button  btnAddStep;
    private Button  btnEditStep;
    private Button  btnDeleteStep;
    private Button  btnMoveUp;
    private Button  btnMoveDown;

    // Footer
    private Button btnOk;
    private Button btnCancel;

    protected override void Dispose(bool disposing)
    {
        if (disposing && components != null) components.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        this.SuspendLayout();

        Text            = "Edit Macro";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox     = false;
        MinimizeBox     = false;
        StartPosition   = FormStartPosition.CenterParent;
        ClientSize      = new Size(540, 464);
        Font            = new Font("Segoe UI", 9f);

        int y = 14;

        // ── Trigger type row ──────────────────────────────────────────────────
        lblTriggerType = new Label { Text = "Trigger type:", Left = 12, Top = y + 4, Width = 90 };
        cboTriggerType = new ComboBox
        {
            Left = 106, Top = y, Width = 140, Height = 26,
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        cboTriggerType.Items.AddRange(["Key Press", "HP Below %", "Buff Missing"]);
        cboTriggerType.SelectedIndex = 0;
        cboTriggerType.SelectedIndexChanged += cboTriggerType_SelectedIndexChanged;

        y += 32;

        // ── Key-press panel ───────────────────────────────────────────────────
        pnlKeyTrigger = new Panel { Left = 0, Top = y, Width = 540, Height = 64 };

        var lblKeyHint = new Label { Text = "Trigger Key:", Left = 12, Top = 5, Width = 90 };
        lblTriggerKey = new Label
        {
            Text = "(none)", Left = 108, Top = 1, Width = 80, Height = 26,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            ForeColor = Color.FromArgb(40, 90, 190),
            BorderStyle = BorderStyle.FixedSingle,
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.FromArgb(240, 245, 255)
        };
        btnRecordTrigger = new Button
        {
            Text = "Set Key...", Left = 196, Top = 1, Width = 90, Height = 28,
            FlatStyle = FlatStyle.Flat
        };
        btnRecordTrigger.Click += btnRecordTrigger_Click;
        chkPassThrough = new CheckBox
        {
            Text = "Pass key through to game", Left = 295, Top = 5, Width = 220, Checked = true
        };
        chkAutoRepeat = new CheckBox
        {
            Text = "Repeat while held", Left = 12, Top = 34, Width = 140, Height = 22
        };
        chkAutoRepeat.CheckedChanged += (_, _) => nudRepeatInterval.Enabled = chkAutoRepeat.Checked;

        nudRepeatInterval = new NumericUpDown
        {
            Left = 158, Top = 32, Width = 68, Height = 24,
            Minimum = 1, Maximum = 9999, Value = 50, Increment = 10, Enabled = false
        };
        var lblRepeatMs = new Label
        {
            Text = "ms between repeats", Left = 232, Top = 36, Width = 130, ForeColor = Color.DimGray
        };

        pnlKeyTrigger.Controls.AddRange([lblKeyHint, lblTriggerKey, btnRecordTrigger, chkPassThrough,
                                          chkAutoRepeat, nudRepeatInterval, lblRepeatMs]);

        // ── HP-trigger panel ──────────────────────────────────────────────────
        pnlHpTrigger = new Panel { Left = 0, Top = y, Width = 540, Height = 64, Visible = false };

        lblHpPct = new Label { Text = "Fire when HP below:", Left = 12, Top = 5, Width = 130 };
        nudHpPct = new NumericUpDown
        {
            Left = 146, Top = 1, Width = 54, Height = 26,
            Minimum = 1, Maximum = 99, Value = 50
        };
        lblHpPctSuffix    = new Label { Text = "%", Left = 204, Top = 5, Width = 20 };
        lblCooldown       = new Label { Text = "  Retrigger every:", Left = 224, Top = 5, Width = 114 };
        nudCooldown       = new NumericUpDown
        {
            Left = 342, Top = 1, Width = 72, Height = 26,
            Minimum = 100, Maximum = 60000, Value = 2000, Increment = 100
        };
        lblCooldownSuffix = new Label { Text = "ms", Left = 418, Top = 5, Width = 30, ForeColor = Color.DimGray };
        pnlHpTrigger.Controls.AddRange([lblHpPct, nudHpPct, lblHpPctSuffix, lblCooldown, nudCooldown, lblCooldownSuffix]);

        // ── Buff-trigger panel ────────────────────────────────────────────────
        pnlBuffTrigger = new Panel { Left = 0, Top = y, Width = 540, Height = 64, Visible = false };

        lblBuffSelect = new Label { Text = "Buff to watch:", Left = 12, Top = 5, Width = 90 };
        cboBuffEfst   = new ComboBox
        {
            Left = 106, Top = 1, Width = 200, Height = 26,
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        foreach (var kv in EfstNames.All.OrderBy(kv => kv.Key))
            cboBuffEfst.Items.Add(new BuffItem(kv.Key, kv.Value));
        if (cboBuffEfst.Items.Count > 0) cboBuffEfst.SelectedIndex = 0;

        lblBuffCooldown       = new Label { Text = "  Retrigger every:", Left = 314, Top = 5, Width = 114 };
        nudBuffCooldown       = new NumericUpDown
        {
            Left = 432, Top = 1, Width = 72, Height = 26,
            Minimum = 500, Maximum = 60000, Value = 3000, Increment = 500
        };
        lblBuffCooldownSuffix = new Label { Text = "ms", Left = 508, Top = 5, Width = 28, ForeColor = Color.DimGray };

        pnlBuffTrigger.Controls.AddRange([lblBuffSelect, cboBuffEfst, lblBuffCooldown, nudBuffCooldown, lblBuffCooldownSuffix]);

        y += 68;

        // ── Steps section ─────────────────────────────────────────────────────
        var lblStepsSec = new Label
        {
            Text = "STEPS", Left = 12, Top = y, Width = 300,
            Font = new Font("Segoe UI", 8f, FontStyle.Bold), ForeColor = Color.Gray
        };
        y += 18;

        lstSteps = new ListBox
        {
            Left = 12, Top = y, Width = 424, Height = 240,
            Font = new Font("Consolas", 8.5f), HorizontalScrollbar = true
        };
        lstSteps.SelectedIndexChanged += lstSteps_SelectedIndexChanged;
        lstSteps.DoubleClick           += lstSteps_DoubleClick;

        int bx = 444, by = y;
        btnAddStep    = SideBtn("Add",    bx, by, btnAddStep_Click,    Color.FromArgb(70,130,200)); by += 34;
        btnEditStep   = SideBtn("Edit",   bx, by, btnEditStep_Click,   Color.FromArgb(90,160,90));  by += 34;
        btnDeleteStep = SideBtn("Delete", bx, by, btnDeleteStep_Click, Color.FromArgb(200,80,80));  by += 34;
        btnMoveUp     = SideBtn("↑ Up",   bx, by, btnMoveUp_Click,    Color.FromArgb(130,100,170)); by += 34;
        btnMoveDown   = SideBtn("↓ Down", bx, by, btnMoveDown_Click,  Color.FromArgb(130,100,170));

        y += 248;

        // ── Footer ────────────────────────────────────────────────────────────
        btnOk = new Button
        {
            Text = "OK", Left = 324, Top = y, Width = 96, Height = 30,
            BackColor = Color.FromArgb(60,160,60), ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        btnOk.FlatAppearance.BorderSize = 0;
        btnOk.Click += btnOk_Click;

        btnCancel = new Button
        {
            Text = "Cancel", Left = 428, Top = y, Width = 96, Height = 30,
            FlatStyle = FlatStyle.Flat
        };
        btnCancel.Click += btnCancel_Click;

        AcceptButton = btnOk;
        CancelButton = btnCancel;

        Controls.AddRange([
            lblTriggerType, cboTriggerType,
            pnlKeyTrigger, pnlHpTrigger, pnlBuffTrigger,
            lblStepsSec, lstSteps,
            btnAddStep, btnEditStep, btnDeleteStep, btnMoveUp, btnMoveDown,
            btnOk, btnCancel
        ]);

        this.ResumeLayout(false);
    }

    private static Button SideBtn(string text, int x, int y, EventHandler click, Color color)
    {
        var b = new Button
        {
            Text = text, Left = x, Top = y, Width = 80, Height = 28,
            BackColor = color, ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand
        };
        b.FlatAppearance.BorderSize = 0;
        b.Click += click;
        return b;
    }
}
