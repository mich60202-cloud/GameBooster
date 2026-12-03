namespace GameBooster.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(false, @"Local\GameBooster.SingleInstance");

        // Hand off to the "run as administrator at logon" task so we get admin rights without a UAC prompt.
        if (!StartupTask.IsElevated() && StartupTask.IsEnabledForThisExe())
        {
            bool free;
            try
            {
                free = mutex.WaitOne(0);
            }
            catch (AbandonedMutexException)
            {
                free = true;
            }
            if (!free) return; // an instance is already running (likely the elevated one)
            mutex.ReleaseMutex();
            if (StartupTask.RunNow()) return;
        }
        bool owned;
        try
        {
            // Wait briefly so a "restart as administrator" hand-off can succeed.
            owned = mutex.WaitOne(TimeSpan.FromSeconds(5));
        }
        catch (AbandonedMutexException)
        {
            owned = true;
        }
        if (!owned)
        {
            MessageBox.Show("GameBooster 已經在執行中（請看右下角系統匣）。", "GameBooster",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();
        using var app = new TrayApp(mutex);
        Application.Run(app);
    }
}
