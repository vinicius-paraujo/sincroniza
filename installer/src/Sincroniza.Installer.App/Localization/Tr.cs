using System;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Markup;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.App.Localization
{
    /// <summary>
    /// Lets XAML reference a text by key, e.g. Text="{loc:Tr ui.folder.title}". It produces a binding
    /// rather than a fixed string so every label follows a language change without reopening the window.
    /// </summary>
    [MarkupExtensionReturnType(typeof(object))]
    public sealed class Tr : MarkupExtension
    {
        public Tr(string key)
        {
            Key = key;
        }

        public string Key { get; set; }

        public override object ProvideValue(IServiceProvider serviceProvider) =>
            new Binding($"[{Key}]") { Source = Texts.Instance, Mode = BindingMode.OneWay }.ProvideValue(serviceProvider);
    }

    public sealed class Texts : INotifyPropertyChanged
    {
        public static readonly Texts Instance = new Texts();

        private Texts()
        {
            Localizer.Changed += () => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(Binding.IndexerName));
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public string this[string key] => Localizer.Get(key);
    }
}
