namespace RagnarokAutoClicker;

partial class MainForm
{
    private System.ComponentModel.IContainer components = null;

    private CheckedListBox lstMacros;
    private Button btnHoldKey;
    private Button btnHoldKeyClick;
    private Button btnAdd;
    private Button btnEdit;
    private Button btnDelete;
    private Button btnToggle;
    private NumericUpDown nudHotkeyVk;
    private Label lblHotkeyName;
    private Button btnSetHotkey;
    private Label lblStatus;
    private MenuStrip mainMenu;
    private ToolStripMenuItem menuFile;
    private ToolStripMenuItem menuSave;
    private ToolStripMenuItem menuLoad;
    private ComboBox cboGameInstance;
    private Button btnRefreshGameInstance;
    private Label lblCharStats;
    private System.Windows.Forms.Timer timerStats;

    protected override void Dispose(bool disposing)
    {
        if (disposing) { timerStats?.Dispose(); components?.Dispose(); }
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        this.SuspendLayout();

        Font            = new Font("Segoe UI", 9f);
        Text            = "Ragnarok Macro Tool";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox     = false;
        StartPosition   = FormStartPosition.CenterScreen;
        ClientSize      = new Size(560, 496);
        BackColor       = Color.FromArgb(245, 245, 250);

        // ---- Menu ----
        mainMenu = new MenuStrip();
        menuFile = new ToolStripMenuItem("File");
        menuSave = new ToolStripMenuItem("Save config...", null, menuSave_Click) { ShortcutKeys = Keys.Control | Keys.S };
        menuLoad = new ToolStripMenuItem("Load config...", null, menuLoad_Click) { ShortcutKeys = Keys.Control | Keys.O };
        menuFile.DropDownItems.AddRange([menuSave, menuLoad]);

        mainMenu.Items.Add(menuFile);
        Controls.Add(mainMenu);
        MainMenuStrip = mainMenu;

        int y = 34;

        // ---- Section: Macros ----
        var lblMacros = SectionLabel("MACROS  (trigger key → actions)", y); y += 20;

        lstMacros = new CheckedListBox
        {
            Left = 12, Top = y, Width = 448, Height = 200,
            Font = new Font("Consolas", 9f),
            HorizontalScrollbar = true,
            CheckOnClick = true
        };
        lstMacros.SelectedIndexChanged += lstMacros_SelectedIndexChanged;
        lstMacros.DoubleClick           += lstMacros_DoubleClick;
        lstMacros.ItemCheck             += lstMacros_ItemCheck;

        int bx = 468, by = y;
        btnHoldKey      = SideBtn("Hold: Key",   bx, by, btnHoldKey_Click,      Color.FromArgb(0,140,130));  by += 36;
        btnHoldKeyClick = SideBtn("+Click",       bx, by, btnHoldKeyClick_Click, Color.FromArgb(0,140,130));  by += 36;
        btnAdd          = SideBtn("Custom",       bx, by, btnAdd_Click,          Color.FromArgb(70,130,200)); by += 36;
        btnEdit         = SideBtn("Edit",         bx, by, btnEdit_Click,         Color.FromArgb(90,160,90));  by += 36;
        btnDelete       = SideBtn("Delete",       bx, by, btnDelete_Click,       Color.FromArgb(200,80,80));

        y += 208;

        // ---- Section: Game Instance ----
        var sepGame    = Separator(y); y += 14;
        var lblGameSec = SectionLabel("GAME INSTANCE", y); y += 20;

        cboGameInstance = new ComboBox
        {
            Left = 12, Top = y, Width = 420, Height = 26,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Consolas", 8.5f)
        };
        cboGameInstance.SelectedIndexChanged += cboGameInstance_SelectedIndexChanged;

        btnRefreshGameInstance = new Button
        {
            Text = "Refresh", Left = 440, Top = y, Width = 108, Height = 26,
            FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(80, 80, 140),
            ForeColor = Color.White, Cursor = Cursors.Hand
        };
        btnRefreshGameInstance.FlatAppearance.BorderSize = 0;
        btnRefreshGameInstance.Click += (_, _) => PopulateGameInstances();
        y += 34;

        lblCharStats = new Label
        {
            Text = "—", Left = 12, Top = y, Width = 536, Height = 20,
            Font = new Font("Consolas", 8.5f),
            ForeColor = Color.DimGray
        };
        y += 26;

        timerStats = new System.Windows.Forms.Timer { Interval = 1000 };
        timerStats.Tick += timerStats_Tick;

        // ---- Section: Hotkey ----
        var sep1     = Separator(y); y += 14;
        var lblHkSec = SectionLabel("MASTER TOGGLE HOTKEY", y); y += 20;

        var lblHkHint = new Label { Text = "Hotkey:", Left = 12, Top = y + 3, Width = 60 };
        lblHotkeyName = new Label
        {
            Text = "F6", Left = 76, Top = y + 3,
            Width = 60, Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = Color.FromArgb(50, 100, 200)
        };
        nudHotkeyVk = new NumericUpDown
        {
            Left = -999, Top = -999, Width = 1,
            Minimum = 0, Maximum = 255,
            Value = (ushort)Keys.F6
        };
        btnSetHotkey = new Button
        {
            Text = "Change...", Left = 142, Top = y - 2, Width = 90, Height = 28,
            FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(210, 210, 225)
        };
        btnSetHotkey.FlatAppearance.BorderColor = Color.Silver;
        btnSetHotkey.Click += btnSetHotkey_Click;

        var lblHint = new Label
        {
            Text = "Press this key from anywhere to enable/disable all macros.",
            Left = 242, Top = y + 3, Width = 310,
            ForeColor = Color.DimGray,
            Font = new Font("Segoe UI", 8f, FontStyle.Italic)
        };
        y += 38;

        // ---- Section: Toggle button ----
        var sep2 = Separator(y); y += 14;

        btnToggle = new Button
        {
            Text = "▶  Enable",
            Left = 12, Top = y, Width = 180, Height = 44,
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            BackColor = Color.FromArgb(60, 160, 60),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand
        };
        btnToggle.FlatAppearance.BorderSize = 0;
        btnToggle.Click += btnToggle_Click;

        lblStatus = new Label
        {
            Text = "Status: Disabled",
            Left = 206, Top = y + 14,
            Width = 344,
            Font = new Font("Segoe UI", 9f, FontStyle.Italic),
            ForeColor = Color.Gray
        };

        Controls.AddRange([
            lblMacros, lstMacros,
            btnHoldKey, btnHoldKeyClick, btnAdd, btnEdit, btnDelete,
            sepGame, lblGameSec, cboGameInstance, btnRefreshGameInstance, lblCharStats,
            sep1, lblHkSec,
            lblHkHint, lblHotkeyName, nudHotkeyVk, btnSetHotkey, lblHint,
            sep2,
            btnToggle, lblStatus
        ]);

        this.ResumeLayout(false);
        this.PerformLayout();
    }

    private static Button SideBtn(string text, int x, int y, EventHandler click, Color color)
    {
        var b = new Button
        {
            Text = text, Left = x, Top = y, Width = 80, Height = 30,
            BackColor = color, ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand
        };
        b.FlatAppearance.BorderSize = 0;
        b.Click += click;
        return b;
    }

    private static Label Separator(int top) => new()
    {
        Left = 12, Top = top, Width = 536, Height = 1,
        BackColor = Color.FromArgb(200, 200, 210)
    };

    private static Label SectionLabel(string text, int top) => new()
    {
        Text = text, Left = 12, Top = top, Width = 500,
        Font = new Font("Segoe UI", 8f, FontStyle.Bold),
        ForeColor = Color.Gray
    };
}
