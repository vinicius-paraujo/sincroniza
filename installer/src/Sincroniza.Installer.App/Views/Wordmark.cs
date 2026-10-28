using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Sincroniza.Installer.App.Views
{
    /// <summary>
    /// The brand name drawn as white letters with a thin black outline. WPF text has no stroke, so the
    /// letters are turned into geometry; the outline is drawn first so it never eats into the fill.
    /// </summary>
    public sealed class Wordmark : FrameworkElement
    {
        // Thin spaces stand in for letter spacing, which WPF text does not support. The name is a logo,
        // not interface text, so it is the same in every language.
        private const string Letters = "S I N C R O N I Z A";

        private static readonly Pen Outline = new Pen(Brushes.Black, 2) { LineJoin = PenLineJoin.Round };

        public static readonly DependencyProperty FontSizeProperty =
            DependencyProperty.Register(nameof(FontSize), typeof(double), typeof(Wordmark),
                new FrameworkPropertyMetadata(40.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

        public double FontSize
        {
            get => (double)GetValue(FontSizeProperty);
            set => SetValue(FontSizeProperty, value);
        }

        private Geometry Outlines()
        {
            var text = new FormattedText(Letters, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface((FontFamily)FindResource("BrandFont"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
                FontSize, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            return text.BuildGeometry(new Point(Outline.Thickness, Outline.Thickness));
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            var bounds = Outlines().Bounds;
            return new Size(bounds.Right + Outline.Thickness, bounds.Bottom + Outline.Thickness);
        }

        protected override void OnRender(DrawingContext context)
        {
            var letters = Outlines();
            context.DrawGeometry(null, Outline, letters);
            context.DrawGeometry(Brushes.White, null, letters);
        }
    }
}
