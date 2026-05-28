namespace RagnarokAutoClicker;

/// <summary>
/// Simple dialog that captures a key press and returns its VK code.
/// </summary>
public class HotkeyPickerForm : Form
{
    public ushort ChosenVk { get; private set; }

    private readonly Label _hint;
    private readonly Label _keyLabel;
    private readonly Button _btnOk;
    private readonly Button _btnClear;
    private readonly Button _btnCancel;

    public HotkeyPickerForm(ushort currentVk)
    {
        ChosenVk = currentVk;

        Text            = "Set Toggle Hotkey";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox     = false;
        MinimizeBox     = false;
        StartPosition   = FormStartPosition.CenterParent;
        ClientSize      = new Size(300, 160);
        Font            = new Font("Segoe UI", 9f);
        KeyPreview      = true;

        _hint = new Label
        {
            Text = "Press the key you want to use as the toggle hotkey:",
            Left = 12, Top = 16, Width = 276, Height = 36,
            TextAlign = ContentAlignment.MiddleCenter
        };

        _keyLabel = new Label
        {
            Text = KeyHelper.FromVirtualKey(currentVk),
            Left = 50, Top = 60, Width = 200, Height = 30,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 14f, FontStyle.Bold),
            ForeColor = Color.FromArgb(50, 100, 200),
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.FromArgb(240, 245, 255)
        };

        _btnOk = new Button
        {
            Text = "OK", Left = 12, Top = 112, Width = 80, Height = 28,
            DialogResult = DialogResult.OK
        };
        _btnOk.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };

        _btnClear = new Button
        {
            Text = "Clear", Left = 108, Top = 112, Width = 80, Height = 28
        };
        _btnClear.Click += (_, _) =>
        {
            ChosenVk = 0;
            _keyLabel.Text = "(none)";
        };

        _btnCancel = new Button
        {
            Text = "Cancel", Left = 204, Top = 112, Width = 80, Height = 28,
            DialogResult = DialogResult.Cancel
        };
        _btnCancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

        AcceptButton = _btnOk;
        CancelButton = _btnCancel;

        Controls.AddRange([_hint, _keyLabel, _btnOk, _btnClear, _btnCancel]);

    }

    // ProcessCmdKey fires for ALL keys (including F-keys) before any control handles them
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        const int WM_KEYDOWN    = 0x100;
        const int WM_SYSKEYDOWN = 0x104;

        if (msg.Msg is WM_KEYDOWN or WM_SYSKEYDOWN)
        {
            var key = keyData & Keys.KeyCode; // strip modifier flags
            if (key is not (Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin
                            or Keys.None or Keys.Return or Keys.Escape))
            {
                ChosenVk       = (ushort)key;
                _keyLabel.Text = KeyHelper.FromKeys(key);
                return true; // swallow — don't let Enter/etc trigger buttons accidentally
            }
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }
}
