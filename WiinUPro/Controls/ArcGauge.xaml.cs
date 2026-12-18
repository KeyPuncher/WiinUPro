using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WiinUPro
{
    public enum GaugeMode { Needle, FilledArc }

    public partial class ArcGauge : UserControl
    {
        private const double CENTER_X = 50;
        private const double CENTER_Y = 55;
        private const double RADIUS = 40;
        private const double TICK_WIDTH = 2; // actually half it's width

        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(nameof(Value), typeof(double), typeof(ArcGauge),
                new PropertyMetadata(0.0, OnValueChanged));

        public static readonly DependencyProperty LabelTextProperty =
            DependencyProperty.Register(nameof(LabelText), typeof(string), typeof(ArcGauge),
                new PropertyMetadata(string.Empty, OnLabelChanged));

        public static readonly DependencyProperty ModeProperty =
            DependencyProperty.Register(nameof(Mode), typeof(GaugeMode), typeof(ArcGauge),
                new PropertyMetadata(GaugeMode.Needle, OnModeChanged));

        public static readonly DependencyProperty AccentColorProperty =
            DependencyProperty.Register(nameof(AccentColor), typeof(Color), typeof(ArcGauge),
                new PropertyMetadata(Colors.White, OnAccentColorChanged));

        public static readonly DependencyProperty LabelForegroundProperty =
            DependencyProperty.Register(nameof(LabelForeground), typeof(Brush), typeof(ArcGauge),
                new PropertyMetadata(new SolidColorBrush(Color.FromArgb(0xFF, 0xEB, 0xF1, 0xF1)), OnLabelForegroundChanged));

        /// Normalized value [-1.0, 1.0]
        public double Value
        {
            get => (double)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        public string LabelText
        {
            get => (string)GetValue(LabelTextProperty);
            set => SetValue(LabelTextProperty, value);
        }

        public GaugeMode Mode
        {
            get => (GaugeMode)GetValue(ModeProperty);
            set => SetValue(ModeProperty, value);
        }

        public Color AccentColor
        {
            get => (Color)GetValue(AccentColorProperty);
            set => SetValue(AccentColorProperty, value);
        }

        public Brush LabelForeground
        {
            get => (Brush)GetValue(LabelForegroundProperty);
            set => SetValue(LabelForegroundProperty, value);
        }

        public ArcGauge()
        {
            InitializeComponent();
            ApplyAccentColor();
            UpdateVisual();
        }

        private void UpdateVisual()
        {
            double v = Math.Max(-1.0, Math.Min(1.0, Value));
            double angleDeg = 90.0 * (1.0 - v); // -1 → 180°, 0 → 90°, +1 → 0°
            double angleRad = angleDeg * Math.PI / 180.0;

            double px = CENTER_X + RADIUS * Math.Cos(angleRad);
            double py = CENTER_Y - RADIUS * Math.Sin(angleRad);

            if (Mode == GaugeMode.Needle)
            {
                activePath.Visibility = Visibility.Collapsed;
                zeroLine.Visibility = Visibility.Collapsed;
                tickLine.Visibility = Visibility.Visible;

                // Tangent to the circle at angleRad in screen coords
                double tx = Math.Sin(angleRad);
                double ty = Math.Cos(angleRad);

                tickLine.X1 = px - TICK_WIDTH * tx;
                tickLine.Y1 = py - TICK_WIDTH * ty;
                tickLine.X2 = px + TICK_WIDTH * tx;
                tickLine.Y2 = py + TICK_WIDTH * ty;
            }
            else // FilledArc
            {
                tickLine.Visibility = Visibility.Collapsed;

                if (Math.Abs(v) < 0.015)
                {
                    activePath.Visibility = Visibility.Collapsed;
                    zeroLine.Visibility = Visibility.Visible;
                }
                else
                {
                    zeroLine.Visibility = Visibility.Collapsed;
                    activePath.Visibility = Visibility.Visible;

                    Point topPt = new Point(CENTER_X, CENTER_Y - RADIUS);
                    SweepDirection dir = v > 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise;

                    var figure = new PathFigure { StartPoint = topPt, IsClosed = false };
                    figure.Segments.Add(new ArcSegment(new Point(px, py), new Size(RADIUS, RADIUS), 0, false, dir, true));
                    activePath.Data = new PathGeometry(new[] { figure });
                }
            }
        }

        private void ApplyAccentColor()
        {
            var brush = new SolidColorBrush(AccentColor);
            activePath.Stroke = brush;
            zeroLine.Stroke = brush;
            tickLine.Stroke = brush;
        }

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((ArcGauge)d).UpdateVisual();
        }

        private static void OnLabelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var g = (ArcGauge)d;
            if (g.labelBlock != null)
                g.labelBlock.Text = (string)e.NewValue;
        }

        private static void OnModeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((ArcGauge)d).UpdateVisual();
        }

        private static void OnAccentColorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((ArcGauge)d).ApplyAccentColor();
        }

        private static void OnLabelForegroundChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var g = (ArcGauge)d;
            if (g.labelBlock != null)
                g.labelBlock.Foreground = (Brush)e.NewValue;
        }
    }
}
