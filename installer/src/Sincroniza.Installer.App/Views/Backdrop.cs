using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Sincroniza.Installer.App.Views
{
    /// <summary>
    /// Warm abyss behind every screen: light falling from above and spores drifting upwards.
    /// </summary>
    public sealed class Backdrop : Canvas
    {
        private const int SporeCount = 34;

        // Fixed seed so the backdrop looks the same on every launch.
        private readonly Random _random = new Random(7);

        public Backdrop()
        {
            IsHitTestVisible = false;
            ClipToBounds = true;
            Background = (Brush)Application.Current.FindResource("AbyssGradient");
            Loaded += (_, __) => Populate();
        }

        private void Populate()
        {
            if (Children.Count > 0)
                return;

            AddRay(0.36, 0.09, 0.24, 1.0);
            AddRay(0.55, 0.06, 0.16, 0.7);
            AddRay(0.26, 0.04, 0.13, 0.5);

            var glow = new Ellipse
            {
                Width = ActualWidth * 0.9,
                Height = ActualHeight * 0.55,
                Fill = (Brush)Application.Current.FindResource("AbyssGlow"),
            };
            SetLeft(glow, ActualWidth * 0.05);
            SetTop(glow, ActualHeight * 0.55);
            Children.Add(glow);

            var sporeBrush = (Brush)Application.Current.FindResource("Spore");
            for (var i = 0; i < SporeCount; i++)
                Children.Add(CreateSpore(sporeBrush));
        }

        private void AddRay(double centre, double topWidth, double bottomWidth, double opacity)
        {
            double w = ActualWidth, h = ActualHeight;
            var figure = new PathFigure { StartPoint = new Point((centre - topWidth / 2) * w, 0), IsClosed = true };
            figure.Segments.Add(new LineSegment(new Point((centre + topWidth / 2) * w, 0), false));
            figure.Segments.Add(new LineSegment(new Point((centre + bottomWidth / 2 + 0.06) * w, h), false));
            figure.Segments.Add(new LineSegment(new Point((centre - bottomWidth / 2 + 0.06) * w, h), false));
            Children.Add(new Path
            {
                Data = new PathGeometry(new[] { figure }),
                Fill = (Brush)Application.Current.FindResource("Ray"),
                Opacity = opacity,
            });
        }

        private Ellipse CreateSpore(Brush brush)
        {
            var size = 1.6 + _random.NextDouble() * 3.2;
            var spore = new Ellipse { Width = size, Height = size, Fill = brush };
            var shift = new TranslateTransform();
            spore.RenderTransform = shift;

            var x = _random.NextDouble() * ActualWidth;
            var y = _random.NextDouble() * ActualHeight;
            SetLeft(spore, x);
            SetTop(spore, y);

            // Each spore rises slowly and sways, at its own pace, so the motion never looks synchronised.
            var seconds = 14 + _random.NextDouble() * 16;
            var begin = TimeSpan.FromSeconds(-_random.NextDouble() * seconds);
            shift.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(0, -(y + 20), TimeSpan.FromSeconds(seconds * (y + 20) / ActualHeight))
                {
                    BeginTime = begin,
                    RepeatBehavior = RepeatBehavior.Forever,
                });
            shift.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(-6, 6, TimeSpan.FromSeconds(3 + _random.NextDouble() * 3))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
                });
            spore.BeginAnimation(OpacityProperty,
                new DoubleAnimation(0.15 + _random.NextDouble() * 0.2, 0.5 + _random.NextDouble() * 0.4,
                    TimeSpan.FromSeconds(2 + _random.NextDouble() * 3))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                });
            return spore;
        }
    }
}
