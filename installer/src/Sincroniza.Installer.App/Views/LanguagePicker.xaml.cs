using System;
using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.App.Views
{
    public partial class LanguagePicker : UserControl
    {
        public static readonly DependencyProperty LanguagesProperty =
            DependencyProperty.Register(nameof(Languages), typeof(IEnumerable), typeof(LanguagePicker));

        public static readonly DependencyProperty SelectedLanguageProperty =
            DependencyProperty.Register(nameof(SelectedLanguage), typeof(Language), typeof(LanguagePicker),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public static readonly DependencyProperty AlignMenuRightProperty =
            DependencyProperty.Register(nameof(AlignMenuRight), typeof(bool), typeof(LanguagePicker));

        public LanguagePicker()
        {
            InitializeComponent();
        }

        public IEnumerable Languages
        {
            get => (IEnumerable)GetValue(LanguagesProperty);
            set => SetValue(LanguagesProperty, value);
        }

        public Language SelectedLanguage
        {
            get => (Language)GetValue(SelectedLanguageProperty);
            set => SetValue(SelectedLanguageProperty, value);
        }

        /// <summary>In the header the picker sits at the window's right edge, so its menu must open leftwards.</summary>
        public bool AlignMenuRight
        {
            get => (bool)GetValue(AlignMenuRightProperty);
            set => SetValue(AlignMenuRightProperty, value);
        }

        private void OnMenuOpened(object sender, EventArgs e)
        {
            MenuBody.UpdateLayout();
            Menu.HorizontalOffset = AlignMenuRight ? Toggle.ActualWidth - MenuBody.ActualWidth : 0;

            // The menu grows out of the button instead of appearing at once.
            var ease = (IEasingFunction)FindResource("Ease");
            var transforms = (TransformGroup)MenuBody.RenderTransform;
            var scale = (ScaleTransform)transforms.Children[0];
            var shift = (TranslateTransform)transforms.Children[1];
            var duration = TimeSpan.FromMilliseconds(200);
            MenuBody.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.97, 1, duration) { EasingFunction = ease });
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.97, 1, duration) { EasingFunction = ease });
            shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-6, 0, duration) { EasingFunction = ease });
        }

        private void OnPick(object sender, RoutedEventArgs e)
        {
            SelectedLanguage = (Language)((Button)sender).Tag;
            Toggle.IsChecked = false;
        }
    }
}
