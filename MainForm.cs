using System.Diagnostics;

namespace RagnarokAutoClicker;

public partial class MainForm : Form
{
    private readonly MacroEngine _engine = new();
    private readonly List<Macro> _macros = [];
    private HpConfig _hpConfig = new();
    private RoPacketSniffer? _previewSniffer;
    private int _lastSavedMaxHp;
    private const int HotkeyId = 1;
    private const string DefaultConfig = "config.json";

    public MainForm()
    {
        InitializeComponent();
        _engine.StatusChanged += OnStatusChanged;
        TryLoadConfig(DefaultConfig);
        RegisterToggleHotkey();
        RefreshList();
        PopulateGameInstances();
        timerStats.Start();
    }

    // -------------------------------------------------------------------------
    // Macro list
    // -------------------------------------------------------------------------

    private void RefreshList()
    {
        lstMacros.BeginUpdate();
        lstMacros.Items.Clear();
        foreach (var m in _macros)
            lstMacros.Items.Add(m.Summary, m.Enabled);
        lstMacros.EndUpdate();
        UpdateButtons();
    }

    private void lstMacros_ItemCheck(object sender, ItemCheckEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _macros.Count) return;
        _macros[e.Index].Enabled = e.NewValue == CheckState.Checked;
        ConfigManager.Save(BuildConfig(), DefaultConfig);
    }

    private void UpdateButtons()
    {
        bool sel = lstMacros.SelectedIndex >= 0;
        btnEdit.Enabled   = sel;
        btnDelete.Enabled = sel;
    }

    private void lstMacros_SelectedIndexChanged(object sender, EventArgs e) =>
        UpdateButtons();

    private void lstMacros_DoubleClick(object sender, EventArgs e) =>
        btnEdit_Click(sender, e);

    private void btnAdd_Click(object sender, EventArgs e)
    {
        using var dlg = new MacroEditorForm();
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _macros.Add(dlg.Result);
        RefreshList();
        if (_engine.IsEnabled) _engine.Enable(_macros, _hpConfig);
    }

    private void btnEdit_Click(object sender, EventArgs e)
    {
        int idx = lstMacros.SelectedIndex;
        if (idx < 0) return;
        bool wasEnabled = _macros[idx].Enabled;
        using var dlg = new MacroEditorForm(_macros[idx]);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        dlg.Result.Enabled = wasEnabled;
        _macros[idx] = dlg.Result;
        RefreshList();
        lstMacros.SelectedIndex = idx;
        if (_engine.IsEnabled) _engine.Enable(_macros, _hpConfig);
    }

    private void btnDelete_Click(object sender, EventArgs e)
    {
        int idx = lstMacros.SelectedIndex;
        if (idx < 0) return;
        _macros.RemoveAt(idx);
        RefreshList();
        if (_macros.Count > 0)
            lstMacros.SelectedIndex = Math.Min(idx, _macros.Count - 1);
        if (_engine.IsEnabled) _engine.Enable(_macros, _hpConfig);
    }

    private void btnHoldKey_Click(object sender, EventArgs e) => OpenQuickHold(withClick: false);
    private void btnHoldKeyClick_Click(object sender, EventArgs e) => OpenQuickHold(withClick: true);

    private void OpenQuickHold(bool withClick)
    {
        using var dlg = new QuickHoldForm(withClick);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _macros.Add(dlg.Result!);
        RefreshList();
        lstMacros.SelectedIndex = _macros.Count - 1;
        if (_engine.IsEnabled) _engine.Enable(_macros, _hpConfig);
        ConfigManager.Save(BuildConfig(), DefaultConfig);
    }

    // -------------------------------------------------------------------------
    // Enable / Disable
    // -------------------------------------------------------------------------

    private void ToggleEngine()
    {
        if (_engine.IsEnabled)
            DisableEngine();
        else
            EnableEngine();
    }

    private void EnableEngine()
    {
        if (_macros.Count == 0) { SetStatus("No macros configured."); return; }
        StopPreviewSniffer(); // avoid LibPcapLiveDevice singleton conflict
        _engine.Enable(_macros, _hpConfig);
        btnToggle.Text      = "⏹  Disable";
        btnToggle.BackColor = Color.FromArgb(200, 60, 60);
    }

    // -------------------------------------------------------------------------
    // Game instance selector
    // -------------------------------------------------------------------------

    private record GameInstanceItem(int Pid, string Label)
    {
        public override string ToString() => Label;
    }

    private void PopulateGameInstances()
    {
        string name = _hpConfig.ProcessName.Length > 0 ? _hpConfig.ProcessName : "Ragexe";
        var procs = Process.GetProcessesByName(name);

        cboGameInstance.SelectedIndexChanged -= cboGameInstance_SelectedIndexChanged;
        cboGameInstance.Items.Clear();
        cboGameInstance.Items.Add(new GameInstanceItem(0, $"Auto — first {name} found"));
        foreach (var p in procs.OrderBy(p => p.Id))
        {
            string title = p.MainWindowTitle.Length > 0 ? p.MainWindowTitle : name;
            cboGameInstance.Items.Add(new GameInstanceItem(p.Id, $"PID {p.Id}  —  {title}"));
        }

        int saved = _hpConfig.SnifferPid;
        cboGameInstance.SelectedIndex = 0;
        for (int i = 0; i < cboGameInstance.Items.Count; i++)
        {
            if (((GameInstanceItem)cboGameInstance.Items[i]!).Pid == saved)
            { cboGameInstance.SelectedIndex = i; break; }
        }
        cboGameInstance.SelectedIndexChanged += cboGameInstance_SelectedIndexChanged;
        StartPreviewSniffer();
    }

    private void cboGameInstance_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (cboGameInstance.SelectedItem is GameInstanceItem item)
        {
            _hpConfig.SnifferPid = item.Pid;
            StartPreviewSniffer();
        }
    }

    private void StartPreviewSniffer()
    {
        StopPreviewSniffer();
        if (_engine.IsEnabled) return; // engine owns the device; don't conflict
        _previewSniffer = new RoPacketSniffer();
        if (_hpConfig.LastKnownMaxHp > 0)
            _previewSniffer.SeedMaxHp(_hpConfig.LastKnownMaxHp);
        string? err = _previewSniffer.Start(_hpConfig.ProcessName, _hpConfig.SnifferPid);
        if (err != null)
        {
            lblCharStats.Text      = $"Sniffer: {err}";
            lblCharStats.ForeColor = Color.DarkOrange;
            _previewSniffer.Dispose();
            _previewSniffer = null;
        }
    }

    private void StopPreviewSniffer()
    {
        _previewSniffer?.Dispose();
        _previewSniffer = null;
    }

    private void timerStats_Tick(object? sender, EventArgs e)
    {
        var sniffer = _engine.ActiveSniffer ?? _previewSniffer;

        if (sniffer == null)
        {
            lblCharStats.Text      = "Sniffer not running";
            lblCharStats.ForeColor = Color.DarkOrange;
            return;
        }

        int? hp    = sniffer.Hp;
        int? maxHp = sniffer.MaxHp;
        int? sp    = sniffer.Sp;
        int? maxSp = sniffer.MaxSp;

        // Persist MaxHp whenever it changes so it survives restarts.
        if (maxHp is int mhp && mhp > 0 && mhp != _lastSavedMaxHp)
        {
            _hpConfig.LastKnownMaxHp = mhp;
            _lastSavedMaxHp          = mhp;
            ConfigManager.Save(BuildConfig(), DefaultConfig);
        }

        if (hp == null && maxHp == null && sp == null && maxSp == null)
        {
            lblCharStats.Text      = "Waiting for stat packet — take damage or use a skill";
            lblCharStats.ForeColor = Color.DimGray;
            return;
        }

        var sb = new System.Text.StringBuilder();

        // ── HP / SP row ───────────────────────────────────────────────────────
        if (hp != null || maxHp != null)
        {
            sb.Append("HP: ");
            sb.Append(hp?.ToString("N0") ?? "—");
            sb.Append('/');
            sb.Append(maxHp?.ToString("N0") ?? "—");
            if (hp.HasValue && maxHp is > 0)
                sb.Append($" ({(double)hp.Value / maxHp.Value * 100:F0}%)");
        }
        if (sp != null || maxSp != null)
        {
            if (sb.Length > 0) sb.Append("   ");
            sb.Append("SP: ");
            sb.Append(sp?.ToString("N0") ?? "—");
            sb.Append('/');
            sb.Append(maxSp?.ToString("N0") ?? "—");
            if (sp.HasValue && maxSp is > 0)
                sb.Append($" ({(double)sp.Value / maxSp.Value * 100:F0}%)");
        }

        // ── Level + stats row ─────────────────────────────────────────────────
        bool hasStats = sniffer.BaseLevel != null || sniffer.Str != null;
        if (hasStats)
        {
            if (sb.Length > 0) sb.AppendLine();
            if (sniffer.BaseLevel != null) sb.Append($"Lv{sniffer.BaseLevel}  ");
            AppendStat(sb, "STR", sniffer.Str);
            AppendStat(sb, "AGI", sniffer.Agi);
            AppendStat(sb, "VIT", sniffer.Vit);
            AppendStat(sb, "INT", sniffer.Int);
            AppendStat(sb, "DEX", sniffer.Dex);
            AppendStat(sb, "LUK", sniffer.Luk);
        }

        // ── Active buffs row ──────────────────────────────────────────────────
        var buffs = sniffer.ActiveBuffs;
        if (buffs.Count > 0)
        {
            if (sb.Length > 0) sb.AppendLine();
            sb.Append("Buffs: ");
            sb.Append(string.Join("  ", buffs.Keys.Select(EfstNames.GetName)));
        }

        lblCharStats.Text      = sb.ToString();
        lblCharStats.ForeColor = Color.FromArgb(30, 100, 160);
    }

    private static void AppendStat(System.Text.StringBuilder sb, string name, int? val)
    {
        if (val == null) return;
        if (sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append("  ");
        sb.Append($"{name}:{val}");
    }

    private void DisableEngine()
    {
        _engine.Disable();
        btnToggle.Text      = "▶  Enable";
        btnToggle.BackColor = Color.FromArgb(60, 160, 60);
        SetStatus("Disabled.");
        StartPreviewSniffer();
    }

    private void btnToggle_Click(object sender, EventArgs e) => ToggleEngine();

    // -------------------------------------------------------------------------
    // Status (cross-thread safe)
    // -------------------------------------------------------------------------

    private void OnStatusChanged(string msg)
    {
        if (InvokeRequired) Invoke(() => OnStatusChanged(msg));
        else SetStatus(msg);
    }

    private void SetStatus(string msg) => lblStatus.Text = "Status: " + msg;

    // -------------------------------------------------------------------------
    // Global toggle hotkey
    // -------------------------------------------------------------------------

    private void RegisterToggleHotkey()
    {
        NativeMethods.UnregisterHotKey(Handle, HotkeyId);
        ushort vk = (ushort)nudHotkeyVk.Value;
        if (vk != 0)
            NativeMethods.RegisterHotKey(Handle, HotkeyId, NativeMethods.MOD_NOREPEAT, vk);
        UpdateHotkeyLabel();
    }

    private void UpdateHotkeyLabel() =>
        lblHotkeyName.Text = (ushort)nudHotkeyVk.Value == 0
            ? "(none)"
            : KeyHelper.FromVirtualKey((ushort)nudHotkeyVk.Value);

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == (int)NativeMethods.WM_HOTKEY && m.WParam.ToInt32() == HotkeyId)
            ToggleEngine();
        base.WndProc(ref m);
    }

    private void btnSetHotkey_Click(object sender, EventArgs e)
    {
        using var dlg = new HotkeyPickerForm((ushort)nudHotkeyVk.Value);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            nudHotkeyVk.Value = dlg.ChosenVk;
            RegisterToggleHotkey();
        }
    }

    // -------------------------------------------------------------------------
    // Save / Load
    // -------------------------------------------------------------------------

    private AppConfig BuildConfig() => new()
    {
        Macros           = [.._macros],
        ToggleHotkeyVk   = (ushort)nudHotkeyVk.Value,
        ToggleHotkeyName = lblHotkeyName.Text,
        HpConfig         = _hpConfig,
    };

    private void ApplyConfig(AppConfig cfg)
    {
        _macros.Clear();
        _macros.AddRange(cfg.Macros);
        nudHotkeyVk.Value = cfg.ToggleHotkeyVk;
        _hpConfig         = cfg.HpConfig ?? new HpConfig();
        _lastSavedMaxHp   = _hpConfig.LastKnownMaxHp;
    }

    private void menuSave_Click(object sender, EventArgs e)
    {
        using var dlg = new SaveFileDialog { Filter = "JSON config (*.json)|*.json", FileName = DefaultConfig };
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            ConfigManager.Save(BuildConfig(), dlg.FileName);
            SetStatus($"Saved to {Path.GetFileName(dlg.FileName)}");
        }
    }

    private void menuLoad_Click(object sender, EventArgs e)
    {
        using var dlg = new OpenFileDialog { Filter = "JSON config (*.json)|*.json" };
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            ApplyConfig(ConfigManager.Load(dlg.FileName));
            RefreshList();
            PopulateGameInstances();
            SetStatus($"Loaded {Path.GetFileName(dlg.FileName)}");
        }
    }

    private void TryLoadConfig(string path)
    {
        if (!File.Exists(path)) return;
        ApplyConfig(ConfigManager.Load(path));
    }

    // -------------------------------------------------------------------------
    // Closing
    // -------------------------------------------------------------------------

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        timerStats.Stop();
        StopPreviewSniffer();
        _engine.Disable();
        NativeMethods.UnregisterHotKey(Handle, HotkeyId);
        ConfigManager.Save(BuildConfig(), DefaultConfig);
        base.OnFormClosing(e);
    }
}
