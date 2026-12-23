using System.Diagnostics;

namespace RigVitals.Services;

/// <summary>
/// Manages the per-user "Launch at Windows login" scheduled task via schtasks.exe.
/// All calls are best-effort: failures surface as booleans and never throw. The app
/// manifest requires administrator, so task creation normally succeeds without extra
/// elevation; the try/catch guards against locked-down environments regardless.
/// </summary>
public sealed class StartupTaskService
{
    private const string TaskName = "RigVitals";

    /// <summary>True when the ONLOGON task currently exists.</summary>
    public bool IsEnabled => RunSchtasks($"/Query /TN \"{TaskName}\"");

    /// <summary>Creates (or replaces) the ONLOGON task. Returns false if schtasks failed.</summary>
    public bool TryEnable()
    {
        string? exe = ExecutablePath;
        if (string.IsNullOrEmpty(exe))
            return false;

        return RunSchtasks($"/Create /TN \"{TaskName}\" /TR \"\\\"{exe}\\\"\" /SC ONLOGON /RL HIGHEST /F");
    }

    /// <summary>Deletes the ONLOGON task. Returns false if schtasks failed.</summary>
    public bool TryDisable() => RunSchtasks($"/Delete /TN \"{TaskName}\" /F");

    private static string? ExecutablePath
    {
        get
        {
            string? path = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(path))
                return path;

            try
            {
                using Process current = Process.GetCurrentProcess();
                return current.MainModule?.FileName;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    private static bool RunSchtasks(string arguments)
    {
        try
        {
            var startInfo = new ProcessStartInfo("schtasks.exe", arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            using Process? process = Process.Start(startInfo);
            if (process == null)
                return false;

            process.WaitForExit();
            return process.ExitCode == 0;
        }
        catch (Exception)
        {
            return false;
        }
    }
}