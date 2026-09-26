using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WiinUPro
{
    public partial class CompassGauge : UserControl
    {
        private const double CenterX = 50;
        private const double CenterY = 23;
        private const double NeedleLength = 17;

        public static readonly DependencyProperty AngleProperty =
            DependencyProperty.Register(nameof(Angle), typeof(double), typeof(CompassGauge),
                new PropertyMetadata(0.0, OnValueChanged));

        public static readonly DependencyProperty LabelTextProperty =
            DependencyProperty.Register(nameof(LabelText), typeof(string), typeof(CompassGauge),
                new PropertyMetadata(string.Empty, OnLabelChanged));

        public double Angle
        {
            get { return (double)GetValue(AngleProperty); }
            set { SetValue(AngleProperty, value); }
        }

        public string LabelText
        {
            get { return (string)GetValue(LabelTextProperty); }
            set { SetValue(LabelTextProperty, value); }
        }

        public CompassGauge()
        {
            InitializeComponent();
            UpdateVisual();
        }

        private void UpdateVisual()
        {
            double angle = (Angle % 360.0) * Math.PI / 180.0;
            if (angle < 0)
                angle += Math.PI * 2;

            double x = CenterX + NeedleLength * Math.Sin(angle);
            double y = CenterY - NeedleLength * Math.Cos(angle);

            needleLine.X1 = CenterX;
            needleLine.Y1 = CenterY;
            needleLine.X2 = x;
            needleLine.Y2 = y;

            double headX = CenterX + (NeedleLength + 3) * Math.Sin(angle);
            double headY = CenterY - (NeedleLength + 3) * Math.Cos(angle);
            double sideX = 4 * Math.Cos(angle);
            double sideY = 4 * Math.Sin(angle);
            needleHead.Points = new PointCollection
            {
                new Point(headX, headY),
                new Point(headX - 2 * Math.Sin(angle) + sideX, headY + 2 * Math.Cos(angle) + sideY),
                new Point(headX - 2 * Math.Sin(angle) - sideX, headY + 2 * Math.Cos(angle) - sideY)
            };
        }

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((CompassGauge)d).UpdateVisual();
        }

        private static void OnLabelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((CompassGauge)d).labelBlock.Text = (string)e.NewValue;
        }
    }
}
