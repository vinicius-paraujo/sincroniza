using Xunit;

namespace Sincroniza.Installer.Core.Tests.Support
{
    /// <summary>
    /// The active language is process-wide, so tests that depend on it must not run alongside tests that change it.
    /// </summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class LocalizerCollection
    {
        public const string Name = "Localizer";
    }
}
