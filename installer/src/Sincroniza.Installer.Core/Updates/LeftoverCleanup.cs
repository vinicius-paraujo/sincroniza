using System;
using System.IO;
using Sincroniza.Installer.Core.Localization;
using Sincroniza.Installer.Core.Logging;

namespace Sincroniza.Installer.Core.Updates;

/// <summary>
/// Removes the files an update set aside. Only a file whose replacement exists next to it is removed, so nothing
/// else that happens to end in the same suffix is touched.
/// </summary>
public sealed class LeftoverCleanup
{
    private readonly InstallLog _log;

    public LeftoverCleanup(InstallLog log)
    {
        _log = log;
    }

    public void Run(string installerFolder)
    {
        if (!Directory.Exists(installerFolder))
        {
            return;
        }

        foreach (string leftover in Directory.GetFiles(installerFolder, "*" + SelfReplacement.LeftoverSuffix, SearchOption.AllDirectories))
        {
            string replacement = leftover.Substring(0, leftover.Length - SelfReplacement.LeftoverSuffix.Length);
            if (!File.Exists(replacement))
            {
                continue;
            }

            try
            {
                File.Delete(leftover);
                _log.Write(leftover, new Message("log.update.leftover"));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // The previous installer may still be closing; the next start tries again.
            }
        }
    }
}
