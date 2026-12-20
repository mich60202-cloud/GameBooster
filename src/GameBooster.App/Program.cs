namespace GameBooster.App;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        using var mutex = new Mutex(false, @"Local\GameBooster.SingleInstance");
        var replace = args.Contains("--replace", StringComparer.OrdinalIgnoreCase);

        // Hand off to the "run as administrator at logon" task so we get admin rights without a UAC prompt.
        if (!replace && !StartupTask.IsElevated() && StartupTask.IsEnabledForThisExe())
        {
            if (!TryAcquire(mutex, TimeSpan.Zero))
            {
                // Same exe already running (normally the elevated one): nothing to do.
                if (!Instances.OthersFromDifferentExe().Any()) return;
                if (!Instances.TakeOver(ask: true)) return;
            }
            else
            {
                mutex.ReleaseMutex();
                if (StartupTask.RunNow()) return;
            }
        }

        // Wait briefly so a "restart as administrator" hand-off can succeed.
        if (!TryAcquire(mutex, TimeSpan.FromSeconds(5)))
        {
            if (!Instances.TakeOver(ask: !replace) || !TryAcquire(mutex, TimeSpan.FromSeconds(5)))
                return;
        }

        using var app = new TrayApp(mutex);
        Application.Run(app);
    }

    private static bool TryAcquire(Mutex mutex, TimeSpan timeout)
    {
        try
        {
            return mutex.WaitOne(timeout);
        }
        catch (AbandonedMutexException)
        {
            return true; // previous owner exited or was killed
        }
    }
}
