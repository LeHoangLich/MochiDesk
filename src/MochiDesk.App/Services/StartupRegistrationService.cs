using Microsoft.Win32;

namespace MochiDesk.App.Services;

/// <summary>
/// Manages the Windows per-user Run registry entry for optional launch at sign-in.
/// </summary>
public sealed class StartupRegistrationService
{
    public const string DefaultRunSubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string DefaultAppName = "MochiDesk";

    private readonly string _runSubKeyPath;
    private readonly string _appName;

    public StartupRegistrationService(
        string runSubKeyPath = DefaultRunSubKeyPath,
        string appName = DefaultAppName)
    {
        _runSubKeyPath = string.IsNullOrWhiteSpace(runSubKeyPath) ? DefaultRunSubKeyPath : runSubKeyPath;
        _appName = string.IsNullOrWhiteSpace(appName) ? DefaultAppName : appName;
    }

    public bool IsEnabled()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(_runSubKeyPath, writable: false);
        object? value = key?.GetValue(_appName);
        return value is string str && !string.IsNullOrWhiteSpace(str);
    }

    public void SetEnabled(bool enabled, string? executablePath = null)
    {
        if (enabled)
        {
            string resolvedPath = string.IsNullOrWhiteSpace(executablePath)
                ? Environment.ProcessPath ?? string.Empty
                : executablePath.Trim();

            if (string.IsNullOrWhiteSpace(resolvedPath))
            {
                return;
            }

            using RegistryKey key = Registry.CurrentUser.CreateSubKey(_runSubKeyPath, writable: true);
            key.SetValue(_appName, $"\"{resolvedPath}\"");
        }
        else
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(_runSubKeyPath, writable: true);
            if (key?.GetValue(_appName) is not null)
            {
                key.DeleteValue(_appName, throwOnMissingValue: false);
            }
        }
    }
}
