using System.Runtime.Versioning;
using System.Security.Principal;
using System.ServiceProcess;

namespace GameBooster.Core.Native;

public interface IServiceControl
{
    bool IsElevated { get; }
    bool IsRunning(string name);

    /// <summary>True if another running service depends on this one (stopping it would stop those too).</summary>
    bool HasRunningDependents(string name);

    bool Stop(string name);
    bool Start(string name);
}

[SupportedOSPlatform("windows")]
public sealed class WindowsServiceControl : IServiceControl
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    public bool IsElevated
    {
        get
        {
            using var id = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    public bool IsRunning(string name)
    {
        try
        {
            using var sc = new ServiceController(name);
            return sc.Status is ServiceControllerStatus.Running or ServiceControllerStatus.StartPending;
        }
        catch (InvalidOperationException)
        {
            return false; // service does not exist
        }
    }

    public bool HasRunningDependents(string name)
    {
        try
        {
            using var sc = new ServiceController(name);
            return sc.DependentServices.Any(d => d.Status != ServiceControllerStatus.Stopped);
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    public bool Stop(string name)
    {
        try
        {
            using var sc = new ServiceController(name);
            if (!sc.CanStop) return false;
            sc.Stop();
            sc.WaitForStatus(ServiceControllerStatus.Stopped, Timeout);
            return true;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ServiceProcess.TimeoutException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    public bool Start(string name)
    {
        try
        {
            using var sc = new ServiceController(name);
            if (sc.Status == ServiceControllerStatus.Running) return true;
            sc.Start();
            sc.WaitForStatus(ServiceControllerStatus.Running, Timeout);
            return true;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ServiceProcess.TimeoutException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }
}
