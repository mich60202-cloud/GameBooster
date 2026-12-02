namespace GameBooster.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(false, @"Local\GameBooster.SingleInstance");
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
