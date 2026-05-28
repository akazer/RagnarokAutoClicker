namespace RagnarokAutoClicker;

partial class StepEditorForm
{
    private System.ComponentModel.IContainer components = null;

    private ComboBox cmbType;
    private Panel pnlKey;
    private ComboBox cmbKey;
    private Button btnRecord;
    private Panel pnlMouse;
    private NumericUpDown nudX;
    private NumericUpDown nudY;
    private CheckBox chkRelative;
    private Button btnCapture;
    private Label lblDelay;
    private NumericUpDown nudDelay;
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

        // Form
        Text            = "Edit Step";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox     = false;
        MinimizeBox     = false;
        StartPosition   = FormStartPosition.CenterParent;
        ClientSize      = new Size(340, 290);
        Font            = new Font("Segoe UI", 9f);

        int y = 12;

        // --- Type ---
        var lblType = new Label { Text = "Action Type:", Left = 12, Top = y, Width = 100, TextAlign = ContentAlignment.MiddleLeft };
        cmbType = new ComboBox
        {
            Left = 120, Top = y, Width = 200,
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        foreach (var name in Enum.GetNames<ActionType>())
            cmbType.Items.Add(name);
        cmbType.SelectedIndex = 0;
        cmbType.SelectedIndexChanged += cmbType_SelectedIndexChanged;
        y += 34;

        // --- Key panel ---
        pnlKey = new Panel { Left = 0, Top = y, Width = 340, Height = 40, Visible = true };
        var lblKey = new Label { Text = "Key:", Left = 12, Top = 8, Width = 100, TextAlign = ContentAlignment.MiddleLeft };
        cmbKey = new ComboBox
        {
            Left = 120, Top = 6, Width = 130,
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        btnRecord = new Button
        {
            Text = "Record Key",
            Left = 258, Top = 5, Width = 76, Height = 28
        };
        btnRecord.Click   += btnRecord_Click;
        btnRecord.KeyDown += btnRecord_KeyDown;
        pnlKey.Controls.AddRange([lblKey, cmbKey, btnRecord]);
        y += 44;

        // --- Mouse panel ---
        pnlMouse = new Panel { Left = 0, Top = y, Width = 340, Height = 80, Visible = false };
        var lblX = new Label { Text = "X:", Left = 12, Top = 8, Width = 30, TextAlign = ContentAlignment.MiddleLeft };
        nudX = new NumericUpDown { Left = 44, Top = 6, Width = 80, Minimum = -9999, Maximum = 9999 };
        var lblY = new Label { Text = "Y:", Left = 132, Top = 8, Width = 30, TextAlign = ContentAlignment.MiddleLeft };
        nudY = new NumericUpDown { Left = 164, Top = 6, Width = 80, Minimum = -9999, Maximum = 9999 };
        btnCapture = new Button
        {
            Text = "Capture", Left = 252, Top = 5, Width = 80, Height = 28
        };
        btnCapture.Click += btnCapture_Click;
        chkRelative = new CheckBox
        {
            Text = "Relative to window", Left = 12, Top = 40, Width = 180,
            Checked = true
        };
        pnlMouse.Controls.AddRange([lblX, nudX, lblY, nudY, btnCapture, chkRelative]);
        y += 84;

        // --- Delay ---
        lblDelay = new Label { Text = "Delay after (ms):", Left = 12, Top = y, Width = 120, TextAlign = ContentAlignment.MiddleLeft };
        nudDelay = new NumericUpDown
        {
            Left = 140, Top = y - 2, Width = 90,
            Minimum = 0, Maximum = 60000, Value = 100,
            Increment = 50
        };
        y += 36;

        // --- Spacer + buttons ---
        y += 10;
        btnOk = new Button
        {
            Text = "OK", Left = 136, Top = y, Width = 88, Height = 30,
            DialogResult = DialogResult.OK
        };
        btnOk.Click += btnOk_Click;
        btnCancel = new Button
        {
            Text = "Cancel", Left = 232, Top = y, Width = 88, Height = 30,
            DialogResult = DialogResult.Cancel
        };
        btnCancel.Click += btnCancel_Click;

        AcceptButton = btnOk;
        CancelButton = btnCancel;

        Controls.AddRange([
            lblType, cmbType,
            pnlKey, pnlMouse,
            lblDelay, nudDelay,
            btnOk, btnCancel
        ]);

        this.ResumeLayout(false);
    }
}
