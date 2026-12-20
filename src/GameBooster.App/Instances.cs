using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace GameBooster.App;

/// <summary>Finds other running GameBooster instances (e.g. an older version) and replaces them.</summary>
internal static class Instances
{
    public static string Version
    {
        get
        {
            var v = typeof(Instances).Assembly.GetName().Version;
            return v is null ? "?" : $"{v.Major}.{v.Minor}.{v.Build}";
        }
    }

    private sealed record Other(Process Process, string? Path, string? Version);

    private static List<Other> Others()
    {
        var self = Environment.ProcessId;
        var name = System.IO.Path.GetFileNameWithoutExtension(Environment.ProcessPath!);
        return Process.GetProcessesByName(name).Concat(Process.GetProcessesByName("GameBooster"))
            .GroupBy(p => p.Id).Select(g => g.First())
            .Where(p => p.Id != self)
            .Select(p =>
            {
                var path = ImagePath(p.Id);
                string? ver = null;
                try
                {
                    if (path is not null) ver = FileVersionInfo.GetVersionInfo(path).FileVersion;
                }
                catch (IOException) { }
                return new Other(p, path, ver);
            })
            .ToList();
    }

    public static IEnumerable<string> OthersFromDifferentExe() =>
        Others().Select(o => o.Path).Where(p => p is null ||
            !string.Equals(p, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase))!;

    /// <summary>
    /// Asks (optionally) to close the other instance and kills it. Returns true if none is left.
    /// If the other instance is elevated and we are not, offers to relaunch this exe elevated with --replace.
    /// </summary>
    public static bool TakeOver(bool ask)
    {
        var others = Others();
        if (others.Count == 0) return true;

        var sameExe = others.All(o => string.Equals(o.Path, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase));
        if (ask)
        {
            var desc = string.Join("\n", others.Select(o => $"・{(o.Version is null ? "版本不明" : "v" + o.Version)}：{o.Path ?? "位置不明"}"));
            var text = sameExe
                ? $"GameBooster 已經在執行中（右下角系統匣）。\n\n要關閉它並重新啟動嗎？"
                : $"已經有另一個 GameBooster 在執行：\n{desc}\n\n要關閉它，改用這個版本（v{Version}）嗎？";
            if (MessageBox.Show(text, "GameBooster", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return false;
        }

        var denied = false;
        foreach (var o in others)
        {
            try
            {
                o.Process.Kill();
                o.Process.WaitForExit(5000);
            }
            catch (System.ComponentModel.Win32Exception)
            {
                denied = true; // the other instance runs as administrator
            }
            catch (InvalidOperationException)
            {
                // already exited
            }
        }
        if (!denied) return true;

        if (StartupTask.IsElevated())
        {
            MessageBox.Show("無法關閉另一個 GameBooster，請在右下角圖示按右鍵 →「離開」後再開啟。", "GameBooster",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
        var answer = MessageBox.Show(
            "另一個 GameBooster 是以系統管理員身分執行，需要系統管理員權限才能關閉它。\n\n要以系統管理員身分開啟這個版本來取代它嗎？",
            "GameBooster", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer == DialogResult.Yes)
        {
            try
            {
                Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--replace") { UseShellExecute = true, Verb = "runas" })?.Dispose();
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // UAC declined
            }
        }
        return false;
    }

    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr h);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool QueryFullProcessImageNameW(IntPtr h, uint flags, StringBuilder name, ref uint size);

    /// <summary>Works across elevation boundaries, unlike Process.MainModule.</summary>
    private static string? ImagePath(int pid)
    {
        var h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (h == IntPtr.Zero) return null;
        try
        {
            var sb = new StringBuilder(1024);
            uint size = (uint)sb.Capacity;
            return QueryFullProcessImageNameW(h, 0, sb, ref size) ? sb.ToString() : null;
        }
        finally
        {
            CloseHandle(h);
        }
    }
}
