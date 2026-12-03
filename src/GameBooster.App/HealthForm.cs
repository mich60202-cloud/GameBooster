using GameBooster.Core.Health;

namespace GameBooster.App;

/// <summary>Lists Windows performance settings with a one-click fix for each warning.</summary>
internal sealed class HealthForm : Form
{
    private readonly HealthChecker _checker;
    private readonly ListView _list = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false };
    private readonly Button _fix = new() { Text = "修正選取的項目", AutoSize = true, Enabled = false };

    public HealthForm(HealthChecker checker)
    {
        _checker = checker;
        Text = "Windows 效能健檢";
        Font = new Font("Microsoft JhengHei UI", 9F);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(760, 360);

        _list.Columns.Add("狀態", 70);
        _list.Columns.Add("項目", 160);
        _list.Columns.Add("說明", 500);
        _list.SelectedIndexChanged += (_, _) => _fix.Enabled = Selected?.CanFix == true;
        _list.DoubleClick += (_, _) => FixSelected();
        _fix.Click += (_, _) => FixSelected();

        var refresh = new Button { Text = "重新檢查", AutoSize = true };
        refresh.Click += (_, _) => Reload();
        var close = new Button { Text = "關閉", AutoSize = true, DialogResult = DialogResult.Cancel };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(8) };
        buttons.Controls.AddRange(new Control[] { close, refresh, _fix });

        Controls.Add(_list);
        Controls.Add(buttons);
        CancelButton = close;
        Reload();
    }

    private HealthItem? Selected => _list.SelectedItems.Count == 1 ? _list.SelectedItems[0].Tag as HealthItem : null;

    private void Reload()
    {
        _list.Items.Clear();
        foreach (var item in _checker.CheckAll())
        {
            var row = new ListViewItem(item.Status switch
            {
                HealthStatus.Ok => "✔ 正常",
                HealthStatus.Warning => "⚠ 建議修正",
                _ => "？ 未知",
            }) { Tag = item };
            row.SubItems.Add(item.Title);
            var detail = item.Detail;
            if (item.CanFix && item.NeedsAdmin) detail += "（需系統管理員）";
            if (item.CanFix && item.NeedsReboot) detail += "（需重新開機）";
            row.SubItems.Add(detail);
            row.ForeColor = item.Status switch
            {
                HealthStatus.Ok => Color.SeaGreen,
                HealthStatus.Warning => Color.DarkOrange,
                _ => SystemColors.GrayText,
            };
            _list.Items.Add(row);
        }
        _fix.Enabled = false;
    }

    private void FixSelected()
    {
        if (Selected is not { CanFix: true } item) return;
        string message;
        try
        {
            message = _checker.Fix(item.Id);
        }
        catch (Exception ex)
        {
            message = $"修正失敗：{ex.Message}";
        }
        MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        Reload();
    }
}
