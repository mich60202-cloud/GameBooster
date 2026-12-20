using System.Diagnostics;
using System.Security.Principal;
using System.Text;
using GameBooster.Core;
using GameBooster.Core.Config;
using GameBooster.Core.Memory;
using GameBooster.Core.Processes;
using GameBooster.Core.Restore;
using GameBooster.Core.Termination;
using GameBooster.Core.Tuning;
using GameBooster.Core.Health;
using GameBooster.Core.Native;

namespace GameBooster.App;

internal enum State { Idle, Countdown, Running, Active }

internal sealed class TrayApp : ApplicationContext
{
    private readonly Mutex _mutex;
    private readonly ConfigStore _store = new();
    private readonly Logger _log = new(Path.Combine(ConfigStore.AppDataDirectory, "log.txt"));
    private readonly WindowsProcessSource _source = new();
    private readonly GameModeController _gm;
    private readonly PerformanceTuner _tuner;
    private SynchronizationContext? _ui;
    private readonly NotifyIcon _tray;
    private readonly HotkeyWindow _hotkey = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    private readonly ToolStripMenuItem _enterItem, _berserkItem, _exitItem, _adminItem, _autostartItem;

    private AppConfig _config;
    private State _state = State.Idle;
    private GameModePlan? _plan;
    private CancellationTokenSource? _cts;
    private int _remaining;
    private int _generation; // bumps on every countdown start/cancel to drop stale plans
    private bool _exiting; // restore dialog open / exit in progress
    private bool _berserk; // the pending / active session is berserk mode
    private SettingsForm? _settings;

    public TrayApp(Mutex mutex)
    {
        _mutex = mutex;
        _config = LoadConfig();
        _tuner = PerformanceTuner.CreateForWindows(Path.Combine(ConfigStore.AppDataDirectory, "session.json"),
            _source, () => _config, Environment.ProcessId);
        _tuner.GameTweaked += OnGameTweaked;
        _tuner.MemoryPurged += (before, after) =>
            _log.Info($"記憶體守護：可用記憶體 {Format.Bytes(before)} → {Format.Bytes(after)}");
        _gm = new GameModeController(() => _config, _source, new WindowsProcessController(),
            new RestoreJournal(Path.Combine(ConfigStore.AppDataDirectory, "restore.json")),
            new ShellLauncher(), Environment.ProcessId, tuner: _tuner);

        _enterItem = new ToolStripMenuItem("進入遊戲模式", null, (_, _) => OnHotkey());
        _berserkItem = new ToolStripMenuItem("進入狂暴模式", null, (_, _) => StartBerserk())
        {
            ForeColor = Color.Firebrick,
            ToolTipText = "遊戲模式 + 暫停非必要系統服務 + 遊戲中自動清理記憶體（需系統管理員）",
        };
        _exitItem = new ToolStripMenuItem("結束遊戲模式", null, (_, _) => _ = ExitGameModeAsync());
        _adminItem = new ToolStripMenuItem("以系統管理員身分重新啟動", null, (_, _) => RestartAsAdmin()) { Visible = !IsElevated() };
        var taskExe = StartupTask.GetTaskExe();
        _autostartItem = new ToolStripMenuItem("開機時以系統管理員自動啟動", null, (_, _) => ToggleAutostart())
        {
            Checked = StartupTask.PointsHere(taskExe),
        };
        var menu = new ContextMenuStrip();
        menu.Items.AddRange(new ToolStripItem[]
        {
            new ToolStripMenuItem($"GameBooster v{Instances.Version}") { Enabled = false },
            new ToolStripSeparator(),
            _enterItem, _berserkItem, _exitItem, new ToolStripSeparator(),
            new ToolStripMenuItem("設定...", null, (_, _) => ShowSettings()),
            new ToolStripMenuItem("開啟記錄檔", null, (_, _) => OpenFile(_log.FilePath)),
            _autostartItem, _adminItem, new ToolStripSeparator(),
            new ToolStripMenuItem("離開", null, (_, _) => ExitThread()),
        });

        _tray = new NotifyIcon { ContextMenuStrip = menu, Visible = true };
        _ui = SynchronizationContext.Current; // WinForms context is installed once the first control exists
        _tray.DoubleClick += (_, _) => ShowSettings();
        _hotkey.Pressed += (_, _) => OnHotkey();
        _timer.Tick += (_, _) => OnTick();

        if (_gm.HasPendingRestore) _state = State.Active; // previous session never ended
        RegisterHotkey();
        UpdateUi();

        if (taskExe is not null && !StartupTask.PointsHere(taskExe))
            Balloon("開機自動啟動指向舊位置",
                $"目前開機會啟動：{taskExe}\n要改成這個版本，請在右鍵選單重新勾選「開機時以系統管理員自動啟動」。", ToolTipIcon.Warning);
        else if (_config.GameExes.Count == 0)
            Balloon("尚未設定遊戲", "請在「設定」中加入遊戲的執行檔，避免遊戲本身被關閉。", ToolTipIcon.Warning);
        else if (_state == State.Active)
            Balloon("上次的遊戲模式尚未結束", $"按 {_config.Hotkey} 可結束，並還原電源與優先順序設定、重新開啟先前關閉的程式。");
    }

    private AppConfig LoadConfig()
    {
        try
        {
            return _store.Load();
        }
        catch (Exception ex)
        {
            _log.Info($"設定檔讀取失敗，改用預設值：{ex.Message}");
            MessageBox.Show($"設定檔格式錯誤，暫時使用預設值：\n{_store.FilePath}\n\n{ex.Message}", "GameBooster",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return new AppConfig();
        }
    }

    private void RegisterHotkey()
    {
        if (!Hotkey.TryParse(_config.Hotkey, out var hk))
            Balloon("快捷鍵格式錯誤", $"無法解析「{_config.Hotkey}」，請到設定修改。", ToolTipIcon.Error);
        else if (!_hotkey.Register(hk))
            Balloon("快捷鍵註冊失敗", $"「{_config.Hotkey}」可能已被其他程式占用，請到設定更換。", ToolTipIcon.Error);
    }

    // ---- state machine ----

    private void OnHotkey()
    {
        switch (_state)
        {
            case State.Idle: _berserk = false; _ = StartCountdownAsync(); break;
            case State.Countdown: CancelCountdown(); break;
            case State.Running: _cts?.Cancel(); break; // stops before force-kill phase
            case State.Active: _ = ExitGameModeAsync(); break;
        }
    }

    private void StartBerserk()
    {
        if (_state != State.Idle) return;
        if (!IsElevated())
        {
            var answer = MessageBox.Show(
                "狂暴模式需要以系統管理員身分執行，才能暫停系統服務與清理記憶體。\n\n要現在以系統管理員身分重新啟動 GameBooster 嗎？\n（重新啟動後請再從選單選一次「進入狂暴模式」）",
                "GameBooster 狂暴模式", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer == DialogResult.Yes) RestartAsAdmin();
            return;
        }
        _berserk = true;
        _ = StartCountdownAsync();
    }

    private string ModeName => _berserk ? "狂暴模式" : "遊戲模式";

    private async Task StartCountdownAsync()
    {
        _state = State.Countdown;
        var generation = ++_generation;
        UpdateUi();
        try
        {
            _plan = await Task.Run(_gm.Plan);
        }
        catch (Exception ex)
        {
            _log.Info($"列舉程式失敗：{ex}");
            Balloon("發生錯誤", ex.Message, ToolTipIcon.Error);
            _state = State.Idle;
            UpdateUi();
            return;
        }
        if (_state != State.Countdown || generation != _generation) return; // cancelled while planning

        _cts = new CancellationTokenSource();
        _remaining = Math.Max(0, _config.CountdownSeconds);
        var gameNote = _plan.GameRunning ? "" : "（遊戲尚未啟動）";
        var extra = _berserk ? "，並暫停非必要系統服務" : "";
        Balloon($"{_remaining} 秒後進入{ModeName}{gameNote}",
            $"將關閉 {_plan.Targets.Count} 個程式（約 {Format.Bytes(_plan.TargetBytes)}）{extra}。\n按 {_config.Hotkey} 取消。");
        if (_remaining == 0) _ = EnterAsync();
        else _timer.Start();
    }

    private void OnTick()
    {
        if (--_remaining > 0)
        {
            _tray.Text = $"GameBooster — {_remaining} 秒後關閉程式（{_config.Hotkey} 取消）";
            return;
        }
        _timer.Stop();
        _ = EnterAsync();
    }

    private void CancelCountdown()
    {
        _timer.Stop();
        _generation++;
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        _plan = null;
        _state = State.Idle;
        _berserk = false;
        UpdateUi();
        Balloon("已取消", "沒有關閉任何程式。");
    }

    private async Task EnterAsync()
    {
        if (_plan is null || _cts is null) return;
        _state = State.Running;
        UpdateUi();
        var (availBefore, _) = MemoryStatus.GetPhysical();
        try
        {
            var berserk = _berserk;
            var result = await Task.Run(() => _gm.EnterAsync(_plan, _cts.Token, berserk));
            LogResult(result);
            if (result.Termination.WasCancelled)
            {
                _state = _gm.HasPendingRestore ? State.Active : State.Idle;
                _berserk = false;
                Balloon("已中止", $"已關閉 {result.Termination.Closed.Count()} 個程式，其餘未處理。");
                return;
            }

            _state = State.Active;
            var (availAfter, total) = MemoryStatus.GetPhysical();
            var sb = new StringBuilder($"已關閉 {result.Termination.Closed.Count()} 個程式");
            if (total > 0) sb.Append($"，可用記憶體 {Format.Bytes(availBefore)} → {Format.Bytes(availAfter)}");
            if (result.Termination.Failed.Any()) sb.Append($"\n{result.Termination.Failed.Count()} 個無法關閉（詳見記錄檔）");
            var tuned = result.Tweaks.Where(t => t.Changed).Select(t => t.TweakName).ToList();
            if (tuned.Count > 0) sb.Append($"\n已調整：{string.Join("、", tuned)}");
            foreach (var w in result.Tweaks.Where(t => t.IsWarning)) sb.Append($"\n⚠ {w.TweakName}：{w.Message}");
            Balloon($"{ModeName}已啟用 — 按 {_config.Hotkey} 結束", sb.ToString());
        }
        catch (Exception ex)
        {
            _log.Info($"進入遊戲模式失敗：{ex}");
            Balloon("發生錯誤", ex.Message, ToolTipIcon.Error);
            _state = _gm.HasPendingRestore ? State.Active : State.Idle;
            _berserk = _berserk && _gm.IsBerserk;
        }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            _plan = null;
            UpdateUi();
        }
    }

    private async Task ExitGameModeAsync()
    {
        if (_state is State.Countdown or State.Running || _exiting) return;
        _exiting = true;
        try
        {
            await ExitGameModeCoreAsync();
        }
        finally
        {
            _exiting = false;
        }
    }

    private async Task ExitGameModeCoreAsync()
    {
        IReadOnlyCollection<RestoreEntry>? selected = null;
        var pending = _gm.PendingRelaunch;
        if (_config.RestoreOnExit && pending.Count > 0)
        {
            using var dlg = new RestoreDialog(pending);
            selected = dlg.ShowDialog() == DialogResult.OK ? dlg.Selected : Array.Empty<RestoreEntry>();
        }
        var exit = await Task.Run(() => _gm.Exit(selected));
        _state = State.Idle;
        _berserk = false;
        UpdateUi();
        var results = exit.Relaunched;
        foreach (var r in results.Where(r => !r.Success))
            _log.Info($"重新開啟失敗：{r.Entry.ExePath} — {r.Error}");
        foreach (var t in exit.Reverted.Where(t => t.Message.Length > 0))
            _log.Info($"還原 {t.TweakName}：{t.Message}");
        var ok = results.Count(r => r.Success);
        var text = results.Count == 0 ? "沒有重新開啟任何程式。" : $"已重新開啟 {ok}/{results.Count} 個程式。";
        if (exit.Reverted.Any(t => t.Changed)) text += "\n電源、優先順序與系統服務已還原。";
        foreach (var w in exit.Reverted.Where(t => t.IsWarning)) text += $"\n⚠ {w.Message}";
        Balloon("已結束遊戲模式", text);
    }

    private void LogResult(GameModeResult result)
    {
        var sb = new StringBuilder("進入遊戲模式：");
        foreach (var r in result.Termination.Results)
            sb.Append($"\n  {r.Outcome,-16} {r.Process.Name} (PID {r.Process.Pid}, {Format.Bytes(r.Process.WorkingSetBytes)}){(r.Error is null ? "" : " — " + r.Error)}");
        if (result.Trim is { } t)
            sb.Append($"\n  壓縮 {t.TrimmedProcesses} 個程式的記憶體；清除待命記憶體：{(t.StandbyPurged ? "成功" : t.StandbyMessage ?? "未啟用")}");
        foreach (var tw in result.Tweaks)
            sb.Append($"\n  [{tw.TweakName}] {tw.Message}");
        _log.Info(sb.ToString());
    }

    private void OnGameTweaked(IReadOnlyList<TweakResult> results)
    {
        _log.Info("遊戲啟動，補套用：" + string.Join("；", results.Select(r => $"[{r.TweakName}] {r.Message}")));
        var warnings = results.Where(r => r.IsWarning).ToList();
        if (warnings.Count == 0) return;
        _ui?.Post(_ => Balloon("偵測到遊戲啟動", string.Join("\n", warnings.Select(w => w.Message)), ToolTipIcon.Warning), null);
    }

    // ---- UI helpers ----

    private void UpdateUi()
    {
        _tray.Icon = _state switch
        {
            State.Active when _berserk => TrayIcons.Berserk,
            State.Active => TrayIcons.Active,
            State.Countdown or State.Running when _berserk => TrayIcons.Berserk,
            State.Countdown or State.Running => TrayIcons.Countdown,
            _ => TrayIcons.Idle,
        };
        _tray.Text = _state switch
        {
            State.Active => $"GameBooster — {ModeName}中（{_config.Hotkey} 結束）",
            State.Countdown => "GameBooster — 準備中…",
            State.Running => "GameBooster — 正在關閉程式…",
            _ => $"GameBooster — 待命（{_config.Hotkey} 進入遊戲模式）",
        };
        _enterItem.Enabled = _state == State.Idle;
        _berserkItem.Enabled = _state == State.Idle;
        _exitItem.Enabled = _state == State.Active;
    }

    private void Balloon(string title, string text, ToolTipIcon icon = ToolTipIcon.Info) =>
        _tray.ShowBalloonTip(4000, title, text, icon);

    private void ShowSettings()
    {
        if (_settings is { IsDisposed: false })
        {
            _settings.Activate();
            return;
        }
        _settings = new SettingsForm(_config, PreviewPlan,
            () => new HealthChecker(new WindowsRegistry(), new WindowsPowerApi(), IsElevated));
        _settings.Saved += (_, cfg) =>
        {
            _store.Save(cfg);
            _config = cfg;
            RegisterHotkey();
            UpdateUi();
        };
        _settings.Show();
    }

    private GameModePlan PreviewPlan(AppConfig cfg) =>
        new(new Core.Policy.KillPolicy(cfg, Environment.ProcessId).Classify(_source.Snapshot()));

    private static void OpenFile(string path)
    {
        if (!File.Exists(path)) File.WriteAllText(path, "");
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();
    }

    private static bool IsElevated()
    {
        using var id = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
    }

    private void ToggleAutostart()
    {
        if (_autostartItem.Checked)
        {
            if (StartupTask.Disable())
            {
                _autostartItem.Checked = false;
                Balloon("已取消開機自動啟動", "下次開機不會自動執行 GameBooster。");
            }
            return;
        }

        if (!StartupTask.Enable())
        {
            Balloon("設定失敗", "需要在 UAC 視窗按「是」才能設定。", ToolTipIcon.Warning);
            return;
        }
        _autostartItem.Checked = true;
        _log.Info("已建立開機以系統管理員自動啟動的工作排程");
        if (IsElevated())
        {
            Balloon("已設定開機自動啟動", "之後開機會自動以系統管理員身分執行。\n若「啟動」資料夾裡有 GameBooster 捷徑，可以刪掉。");
            return;
        }
        var answer = MessageBox.Show("已設定完成。要現在就以系統管理員身分重新啟動 GameBooster 嗎？\n\n" +
            "若「啟動」資料夾（Win+R 輸入 shell:startup）裡有 GameBooster 捷徑，可以刪掉。",
            "GameBooster", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer == DialogResult.Yes) RestartAsAdmin();
    }

    private void RestartAsAdmin()
    {
        // Prefer the scheduled task: elevated without a UAC prompt.
        if (StartupTask.IsEnabledForThisExe())
        {
            _mutex.ReleaseMutex(); // the new instance waits up to 5 s for it
            if (StartupTask.RunNow())
            {
                ExitThread();
                return;
            }
            _mutex.WaitOne(0); // task failed: keep running and fall back to UAC
        }
        try
        {
            _mutex.ReleaseMutex();
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" })?.Dispose();
            ExitThread();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            _mutex.WaitOne(0); // user declined UAC; keep running
        }
    }

    protected override void ExitThreadCore()
    {
        _timer.Stop();
        _cts?.Cancel();
        // Don't leave power mode / priorities changed after quitting; closed apps stay in the journal.
        try
        {
            foreach (var t in _tuner.Revert()) _log.Info($"離開時還原 {t.TweakName}：{t.Message}");
        }
        catch (Exception ex)
        {
            _log.Info($"離開時還原失敗：{ex.Message}");
        }
        _tray.Visible = false;
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _hotkey.Dispose();
            _tuner.Dispose();
            _timer.Dispose();
            _tray.Dispose();
            _settings?.Dispose();
        }
        base.Dispose(disposing);
    }
}
