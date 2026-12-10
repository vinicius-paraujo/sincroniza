using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Sincroniza.Installer.Core.Updates;

namespace Sincroniza.Installer.App.Services;

/// <summary>Hands over from an installer that has just replaced its files to the new one.</summary>
public static class SelfRestart
{
    public const string UpdatedArgument = "--atualizado";

    private static readonly TimeSpan PreviousExitWait = TimeSpan.FromSeconds(10);

    public static string InstallerFolder => AppDomain.CurrentDomain.BaseDirectory;

    /// <summary>
    /// Starts the new installer for the same game folder and tells it which process to wait for, since the files that
    /// process holds can only be removed once it has closed.
    /// </summary>
    /// <returns>False when Windows refuses to start the new installer.</returns>
    public static bool StartNewInstaller(string gameFolder)
    {
        string executable = Path.Combine(InstallerFolder, UpdatePackage.ExecutableName);
        string arguments = $"{UpdatedArgument} {Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture)}";
        if (gameFolder != null && Directory.Exists(gameFolder))
        {
            arguments += $" {Elevation.FolderArgument} \"{gameFolder}\"";
        }

        try
        {
            Process.Start(new ProcessStartInfo(executable, arguments) { UseShellExecute = false });
            return true;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    /// <summary>Removes the files the previous version set aside, after it has closed when it started this one.</summary>
    public static Task CleanUpAsync(string[] args, LeftoverCleanup cleanup) => Task.Run(() =>
    {
        int index = Array.IndexOf(args, UpdatedArgument);
        if (index >= 0 && index + 1 < args.Length
            && int.TryParse(args[index + 1], NumberStyles.None, CultureInfo.InvariantCulture, out int previous))
        {
            WaitForExit(previous);
        }

        cleanup.Run(InstallerFolder);
    });

    private static void WaitForExit(int processId)
    {
        try
        {
            using (var previous = Process.GetProcessById(processId))
            {
                previous.WaitForExit((int)PreviousExitWait.TotalMilliseconds);
            }
        }
        catch (ArgumentException)
        {
            // It has already closed.
        }
    }
}
