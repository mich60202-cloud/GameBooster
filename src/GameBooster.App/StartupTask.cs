using System.Diagnostics;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;

namespace GameBooster.App;

/// <summary>
/// "Start at logon as administrator" via a Task Scheduler task with highest privileges.
/// Creating / deleting the task needs one UAC prompt; afterwards the task starts GameBooster
/// elevated without prompts, and a non-elevated launch can hand off to it with "schtasks /Run".
/// </summary>
internal static class StartupTask
{
    private const string TaskName = "GameBooster";

    public static bool IsElevated()
    {
        using var id = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
    }

    /// <summary>The exe the logon task starts, or null if there is no task.</summary>
    public static string? GetTaskExe()
    {
        var (code, output) = Run("/Query /TN " + TaskName + " /XML", elevate: false);
        if (code != 0) return null;
        var m = Regex.Match(output, "<Command>(.*?)</Command>", RegexOptions.Singleline);
        return m.Success ? SecurityElementUnescape(m.Groups[1].Value).Trim().Trim('"') : null;
    }

    /// <summary>True if the task exists and points at this exe.</summary>
    public static bool IsEnabledForThisExe() => PointsHere(GetTaskExe());

    public static bool PointsHere(string? taskExe)
    {
        if (string.IsNullOrEmpty(taskExe)) return false;
        try
        {
            return string.Equals(Path.GetFullPath(taskExe), Path.GetFullPath(Environment.ProcessPath!),
                StringComparison.OrdinalIgnoreCase);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    public static bool Enable()
    {
        var xmlPath = Path.Combine(Path.GetTempPath(), "GameBooster-task.xml");
        File.WriteAllText(xmlPath, BuildXml(), Encoding.Unicode); // schtasks expects UTF-16
        try
        {
            return Run($"/Create /TN {TaskName} /XML \"{xmlPath}\" /F", elevate: !IsElevated()).Code == 0;
        }
        finally
        {
            File.Delete(xmlPath);
        }
    }

    public static bool Disable() => Run($"/Delete /TN {TaskName} /F", elevate: !IsElevated()).Code == 0;

    /// <summary>Starts the task now (elevated, no UAC prompt).</summary>
    public static bool RunNow() => Run($"/Run /TN {TaskName}", elevate: false).Code == 0;

    private static string BuildXml()
    {
        var user = SecurityElement.Escape(WindowsIdentity.GetCurrent().Name);
        var exe = SecurityElement.Escape(Environment.ProcessPath!);
        var dir = SecurityElement.Escape(Path.GetDirectoryName(Environment.ProcessPath!)!);
        return $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo><Description>Start GameBooster as administrator at logon</Description></RegistrationInfo>
              <Triggers>
                <LogonTrigger><Enabled>true</Enabled><UserId>{user}</UserId><Delay>PT10S</Delay></LogonTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author"><UserId>{user}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <AllowHardTerminate>true</AllowHardTerminate>
                <StartWhenAvailable>false</StartWhenAvailable>
                <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
                <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>
                <AllowStartOnDemand>true</AllowStartOnDemand>
                <Enabled>true</Enabled>
                <Hidden>false</Hidden>
                <RunOnlyIfIdle>false</RunOnlyIfIdle>
                <WakeToRun>false</WakeToRun>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>7</Priority>
              </Settings>
              <Actions Context="Author">
                <Exec><Command>"{exe}"</Command><WorkingDirectory>{dir}</WorkingDirectory></Exec>
              </Actions>
            </Task>
            """;
    }

    private static string SecurityElementUnescape(string s) =>
        s.Replace("&quot;", "\"").Replace("&apos;", "'").Replace("&lt;", "<").Replace("&gt;", ">").Replace("&amp;", "&");

    private static (int Code, string Output) Run(string args, bool elevate)
    {
        var psi = new ProcessStartInfo("schtasks.exe", args)
        {
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            UseShellExecute = elevate,
            RedirectStandardOutput = !elevate,
            RedirectStandardError = !elevate,
        };
        if (elevate) psi.Verb = "runas";
        try
        {
            using var p = Process.Start(psi);
            if (p is null) return (-1, "");
            var output = elevate ? "" : p.StandardOutput.ReadToEnd();
            if (!elevate) p.StandardError.ReadToEnd();
            p.WaitForExit(30_000);
            return (p.HasExited ? p.ExitCode : -1, output);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return (-1, ""); // UAC declined or schtasks missing
        }
    }
}
