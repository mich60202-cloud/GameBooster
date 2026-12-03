using GameBooster.Core.Restore;

namespace GameBooster.App;

/// <summary>Lets the user pick which closed apps to reopen when leaving game mode.</summary>
internal sealed class RestoreDialog : Form
{
    private readonly CheckedListBox _list = new() { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };
    private readonly IReadOnlyList<RestoreEntry> _entries;

    public RestoreDialog(IReadOnlyList<RestoreEntry> entries)
    {
        _entries = entries;
        Text = "結束遊戲模式 — 要重新開啟哪些程式？";
        Font = new Font("Microsoft JhengHei UI", 9F);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(460, 440);
        TopMost = true;
        ShowInTaskbar = true;

        foreach (var e in entries)
        {
            var label = Path.GetFileNameWithoutExtension(e.Name) + (e.HadWindow ? "" : "（背景程式）");
            _list.Items.Add(label, e.HadWindow);
        }

        var hint = new Label
        {
            Dock = DockStyle.Top, Height = 40, Padding = new Padding(8, 8, 8, 0),
            Text = "預設只勾選原本有開視窗的程式。沒勾選的程式不會重新開啟。",
        };
        var all = new Button { Text = "全選", AutoSize = true };
        all.Click += (_, _) => SetAll(true);
        var none = new Button { Text = "全不選", AutoSize = true };
        none.Click += (_, _) => SetAll(false);
        var ok = new Button { Text = "重新開啟勾選的程式", AutoSize = true, DialogResult = DialogResult.OK };
        var skip = new Button { Text = "都不要開", AutoSize = true, DialogResult = DialogResult.Cancel };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(8) };
        buttons.Controls.AddRange(new Control[] { skip, ok, none, all });

        Controls.Add(_list);
        Controls.Add(hint);
        Controls.Add(buttons);
        AcceptButton = ok;
        CancelButton = skip;
    }

    public IReadOnlyList<RestoreEntry> Selected =>
        _list.CheckedIndices.Cast<int>().Select(i => _entries[i]).ToList();

    private void SetAll(bool value)
    {
        for (var i = 0; i < _list.Items.Count; i++) _list.SetItemChecked(i, value);
    }
}
