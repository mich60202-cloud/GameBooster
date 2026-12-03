using GameBooster.Core;
using GameBooster.Core.Config;
using GameBooster.Core.Policy;

namespace GameBooster.App;

internal sealed class SettingsForm : Form
{
    private readonly Func<AppConfig, GameModePlan> _preview;
    private readonly TextBox _hotkey = new() { Width = 200 };
    private readonly TextBox _games = Multi();
    private readonly TextBox _protected = Multi();
    private readonly TextBox _alwaysKill = Multi();
    private readonly NumericUpDown _countdown = new() { Minimum = 0, Maximum = 30, Width = 60 };
    private readonly NumericUpDown _graceful = new() { Minimum = 0, Maximum = 30, Width = 60 };
    private readonly CheckBox _restore = new() { Text = "結束遊戲模式時重新開啟被關閉的程式", AutoSize = true };
    private readonly CheckBox _trim = new() { Text = "壓縮保留程式（Discord、Steam 等）的記憶體", AutoSize = true };
    private readonly CheckBox _purge = new() { Text = "清除系統待命記憶體（需系統管理員）", AutoSize = true };
    private readonly CheckBox _gpu = new() { Text = "遊戲強制使用獨立顯示卡", AutoSize = true };
    private readonly CheckBox _power = new() { Text = "電源模式切換為最佳效能（結束後還原）", AutoSize = true };
    private readonly CheckBox _gamePrio = new() { Text = "提高遊戲 CPU 優先順序", AutoSize = true };
    private readonly CheckBox _bgPrio = new() { Text = "降低背景程式優先順序（Discord、OBS 除外）", AutoSize = true };
    private readonly CheckBox _pauseDl = new() { Text = "暫停 Windows Update 背景下載（需系統管理員）", AutoSize = true };
    private readonly Func<GameBooster.Core.Health.HealthChecker> _health;

    public event EventHandler<AppConfig>? Saved;

    public SettingsForm(AppConfig config, Func<AppConfig, GameModePlan> preview, Func<GameBooster.Core.Health.HealthChecker> health)
    {
        _preview = preview;
        _health = health;
        Text = "GameBooster 設定";
        Font = new Font("Microsoft JhengHei UI", 9F);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(620, 700);
        Size = new Size(700, 860);

        _hotkey.Text = config.Hotkey;
        _games.Text = string.Join(Environment.NewLine, config.GameExes);
        _protected.Text = string.Join(Environment.NewLine, config.ProtectedNames);
        _alwaysKill.Text = string.Join(Environment.NewLine, config.AlwaysKillNames);
        _countdown.Value = Math.Clamp(config.CountdownSeconds, 0, 30);
        _graceful.Value = Math.Clamp(config.GracefulTimeoutSeconds, 0, 30);
        _restore.Checked = config.RestoreOnExit;
        _trim.Checked = config.TrimMemory;
        _purge.Checked = config.PurgeStandbyList;
        _gpu.Checked = config.PreferDiscreteGpu;
        _power.Checked = config.BoostPower;
        _gamePrio.Checked = config.BoostGamePriority;
        _bgPrio.Checked = config.LowerBackgroundPriority;
        _pauseDl.Checked = config.PauseBackgroundDownloads;

        var browse = new Button { Text = "加入遊戲執行檔...", AutoSize = true };
        browse.Click += (_, _) => BrowseGame();
        var resetProtected = new Button { Text = "還原預設", AutoSize = true };
        resetProtected.Click += (_, _) =>
            _protected.Text = string.Join(Environment.NewLine, AppConfig.DefaultProtectedNames());

        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(10), AutoScroll = true };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        AddRow(grid, "快捷鍵", _hotkey, "例如 Ctrl+Alt+G、Ctrl+Shift+F10");
        AddRow(grid, "遊戲執行檔", WithButtons(_games, browse), "每行一個；填檔名（game.exe）或完整路徑。遊戲及其子程式不會被關閉。", grow: true);
        AddRow(grid, "保護清單", WithButtons(_protected, resetProtected), "每行一個程式名稱；這些程式不會被關閉。", grow: true);
        AddRow(grid, "永遠關閉", _alwaysKill, "即使在保護清單中也要關閉的程式（系統關鍵程式仍不會被關閉）。", grow: true);
        AddRow(grid, "倒數秒數", _countdown, "按下快捷鍵後等待幾秒才開始關閉（期間可再按一次取消）");
        AddRow(grid, "等待關閉秒數", _graceful, "先請程式自行關閉（可跳出存檔提示），超過秒數則強制結束");
        var checks = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true };
        checks.Controls.AddRange(new Control[] { _restore, _trim, _purge });
        AddRow(grid, "選項", checks, null);
        var perf = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true };
        var healthBtn = new Button { Text = "Windows 效能健檢...", AutoSize = true };
        healthBtn.Click += (_, _) => { using var f = new HealthForm(_health()); f.ShowDialog(this); };
        perf.Controls.AddRange(new Control[] { _gpu, _power, _gamePrio, _bgPrio, _pauseDl, healthBtn });
        AddRow(grid, "效能加速", perf, null);

        var previewBtn = new Button { Text = "預覽會被關閉的程式", AutoSize = true };
        previewBtn.Click += (_, _) => ShowPreview();
        var save = new Button { Text = "儲存", AutoSize = true };
        save.Click += (_, _) => Save();
        var cancel = new Button { Text = "取消", AutoSize = true, DialogResult = DialogResult.Cancel };
        cancel.Click += (_, _) => Close();
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(10) };
        buttons.Controls.AddRange(new Control[] { cancel, save, previewBtn });

        Controls.Add(grid);
        Controls.Add(buttons);
        AcceptButton = save;
        CancelButton = cancel;
    }

    private static TextBox Multi() => new()
    {
        Multiline = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true,
        Dock = DockStyle.Fill, Height = 90, WordWrap = false,
    };

    private static Control WithButtons(Control main, params Control[] buttons)
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Height = 120 };
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var flow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = Padding.Empty };
        flow.Controls.AddRange(buttons);
        panel.Controls.Add(main, 0, 0);
        panel.Controls.Add(flow, 0, 1);
        return panel;
    }

    private static void AddRow(TableLayoutPanel grid, string label, Control control, string? hint, bool grow = false)
    {
        var row = grid.RowCount++;
        grid.RowStyles.Add(grow ? new RowStyle(SizeType.Percent, 33) : new RowStyle(SizeType.AutoSize));
        grid.Controls.Add(new Label { Text = label, AutoSize = true, Margin = new Padding(3, 8, 10, 3) }, 0, row);

        var cell = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, AutoSize = !grow, Margin = Padding.Empty };
        cell.RowStyles.Add(new RowStyle(grow ? SizeType.Percent : SizeType.AutoSize, 100));
        if (!grow) control.Anchor = AnchorStyles.Left;
        cell.Controls.Add(control);
        if (hint is not null)
        {
            cell.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            cell.Controls.Add(new Label { Text = hint, AutoSize = true, ForeColor = SystemColors.GrayText, MaximumSize = new Size(480, 0) });
        }
        grid.Controls.Add(cell, 1, row);
    }

    private void BrowseGame()
    {
        using var dlg = new OpenFileDialog { Filter = "執行檔 (*.exe)|*.exe", Title = "選擇遊戲執行檔" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        var lines = Lines(_games);
        if (!lines.Contains(dlg.FileName, StringComparer.OrdinalIgnoreCase)) lines.Add(dlg.FileName);
        _games.Text = string.Join(Environment.NewLine, lines);
    }

    private static List<string> Lines(TextBox box) =>
        box.Lines.Select(l => l.Trim()).Where(l => l.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    private AppConfig Build() => new()
    {
        Hotkey = _hotkey.Text.Trim(),
        GameExes = Lines(_games),
        ProtectedNames = Lines(_protected),
        AlwaysKillNames = Lines(_alwaysKill),
        CountdownSeconds = (int)_countdown.Value,
        GracefulTimeoutSeconds = (int)_graceful.Value,
        RestoreOnExit = _restore.Checked,
        TrimMemory = _trim.Checked,
        PurgeStandbyList = _purge.Checked,
        PreferDiscreteGpu = _gpu.Checked,
        BoostPower = _power.Checked,
        BoostGamePriority = _gamePrio.Checked,
        LowerBackgroundPriority = _bgPrio.Checked,
        PauseBackgroundDownloads = _pauseDl.Checked,
    };

    private void Save()
    {
        var cfg = Build();
        if (!Hotkey.TryParse(cfg.Hotkey, out _))
        {
            MessageBox.Show(this, "快捷鍵格式錯誤，需包含 Ctrl/Alt/Shift/Win 其中之一加上一個按鍵，例如 Ctrl+Alt+G。",
                Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (cfg.GameExes.Count == 0 &&
            MessageBox.Show(this, "尚未設定任何遊戲執行檔，若遊戲已在執行，遊戲本身也可能被關閉。確定要儲存嗎？",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;
        Saved?.Invoke(this, cfg);
        Close();
    }

    private void ShowPreview()
    {
        GameModePlan plan;
        try
        {
            Cursor = Cursors.WaitCursor;
            plan = _preview(Build());
        }
        finally
        {
            Cursor = Cursors.Default;
        }

        using var dlg = new Form
        {
            Text = $"預覽：將關閉 {plan.Targets.Count} 個程式（約 {Format.Bytes(plan.TargetBytes)}）" + (plan.GameRunning ? "" : "，遊戲未執行"),
            Size = new Size(760, 560), StartPosition = FormStartPosition.CenterParent, Font = Font,
        };
        var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true };
        list.Columns.Add("結果", 70);
        list.Columns.Add("程式", 220);
        list.Columns.Add("PID", 70, HorizontalAlignment.Right);
        list.Columns.Add("記憶體", 90, HorizontalAlignment.Right);
        list.Columns.Add("原因", 260);

        var ordered = plan.Classified
            .Where(c => c.Process.SessionId > 0)
            .OrderBy(c => c.Verdict switch { Verdict.Target => 0, Verdict.Game => 1, _ => 2 })
            .ThenByDescending(c => c.Process.WorkingSetBytes);
        foreach (var c in ordered)
        {
            var item = new ListViewItem(c.Verdict switch { Verdict.Target => "關閉", Verdict.Game => "遊戲", _ => "保留" });
            item.SubItems.Add(c.Process.Name);
            item.SubItems.Add(c.Process.Pid.ToString());
            item.SubItems.Add(Format.Bytes(c.Process.WorkingSetBytes));
            item.SubItems.Add(c.Reason);
            item.ForeColor = c.Verdict switch
            {
                Verdict.Target => Color.Firebrick,
                Verdict.Game => Color.SeaGreen,
                _ => SystemColors.GrayText,
            };
            list.Items.Add(item);
        }
        var note = new Label
        {
            Dock = DockStyle.Bottom, Height = 36, Padding = new Padding(6),
            Text = "Windows 服務（Session 0）不列出也不會被關閉。若有不想關的程式，把「程式」欄的名稱加到保護清單。",
        };
        dlg.Controls.Add(list);
        dlg.Controls.Add(note);
        dlg.ShowDialog(this);
    }
}
