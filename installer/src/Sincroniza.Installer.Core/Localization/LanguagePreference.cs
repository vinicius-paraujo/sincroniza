using System;
using System.IO;
using System.Web.Script.Serialization;
using Sincroniza.Installer.Core.Logging;

namespace Sincroniza.Installer.Core.Localization
{
    /// <summary>
    /// Stores only the chosen language. It is written on the user's first choice and never before,
    /// so opening the installer leaves nothing on disk.
    /// </summary>
    public sealed class LanguagePreference
    {
        public const string FileName = "Sincroniza.settings.json";

        private readonly string _primaryFolder;
        private readonly string _fallbackFolder;
        private readonly InstallLog _log;

        public LanguagePreference(string primaryFolder, string fallbackFolder, InstallLog log)
        {
            _primaryFolder = primaryFolder;
            _fallbackFolder = fallbackFolder;
            _log = log;
        }

        public static LanguagePreference CreateDefault(InstallLog log) => new LanguagePreference(
            AppDomain.CurrentDomain.BaseDirectory,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sincroniza"),
            log);

        public Language Load()
        {
            foreach (var folder in new[] { _primaryFolder, _fallbackFolder })
            {
                var path = Path.Combine(folder, FileName);
                if (File.Exists(path) && Parse(File.ReadAllText(path)) is Language language)
                {
                    _log.Read(path, Localizer.Get("log.preference.read", language.NativeName));
                    return language;
                }
            }

            return null;
        }

        public void Save(Language language)
        {
            var json = new JavaScriptSerializer().Serialize(new { language = language.Id });
            var path = TryWrite(_primaryFolder, json) ?? TryWrite(_fallbackFolder, json);
            if (path != null)
            {
                _log.Write(path, Localizer.Get("log.preference.saved", language.NativeName));
            }
        }

        // The executable may sit in a read-only place such as Program Files or a zip preview.
        private static string TryWrite(string folder, string json)
        {
            try
            {
                Directory.CreateDirectory(folder);
                var path = Path.Combine(folder, FileName);
                File.WriteAllText(path, json);
                return path;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException || ex is IOException)
            {
                return null;
            }
        }

        private static Language Parse(string json)
        {
            try
            {
                var values = new JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string, string>>(json);
                return values != null && values.TryGetValue("language", out var id) ? Language.FromId(id) : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}
