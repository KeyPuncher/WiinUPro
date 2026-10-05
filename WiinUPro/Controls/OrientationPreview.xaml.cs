using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WiinUPro
{
    public enum OrientationAvailability
    {
        Active,
        Unavailable,
        Disconnected,
        Invalid,
        Stale
    }

    public partial class OrientationPreview : UserControl
    {
        private const double CenterX = 110;
        private const double CenterY = 116;
        private const double BodyWidth = 42;
        private const double BodyHeight = 14;
        private const double BodyLength = 118;
        private const double ProjectionX = 0.42;
        private const double ProjectionY = 0.24;

        public static readonly DependencyProperty PitchProperty =
            DependencyProperty.Register("Pitch", typeof(double), typeof(OrientationPreview),
                new PropertyMetadata(0d, OnOrientationChanged));

        public static readonly DependencyProperty YawProperty =
            DependencyProperty.Register("Yaw", typeof(double), typeof(OrientationPreview),
                new PropertyMetadata(0d, OnOrientationChanged));

        public static readonly DependencyProperty RollProperty =
            DependencyProperty.Register("Roll", typeof(double), typeof(OrientationPreview),
                new PropertyMetadata(0d, OnOrientationChanged));

        public static readonly DependencyProperty AvailabilityProperty =
            DependencyProperty.Register("Availability", typeof(OrientationAvailability), typeof(OrientationPreview),
                new PropertyMetadata(OrientationAvailability.Unavailable, OnStateChanged));

        public static readonly DependencyProperty StatusTextProperty =
            DependencyProperty.Register("StatusText", typeof(string), typeof(OrientationPreview),
                new PropertyMetadata(string.Empty, OnStateChanged));

        public static readonly DependencyProperty ReferenceActiveProperty =
            DependencyProperty.Register("ReferenceActive", typeof(bool), typeof(OrientationPreview),
                new PropertyMetadata(false, OnStateChanged));

        public static readonly DependencyProperty ShowLabelsProperty =
            DependencyProperty.Register("ShowLabels", typeof(bool), typeof(OrientationPreview),
                new PropertyMetadata(true, OnStateChanged));

        public double Pitch
        {
            get { return (double)GetValue(PitchProperty); }
            set { SetValue(PitchProperty, value); }
        }

        public double Yaw
        {
            get { return (double)GetValue(YawProperty); }
            set { SetValue(YawProperty, value); }
        }

        public double Roll
        {
            get { return (double)GetValue(RollProperty); }
            set { SetValue(RollProperty, value); }
        }

        public OrientationAvailability Availability
        {
            get { return (OrientationAvailability)GetValue(AvailabilityProperty); }
            set { SetValue(AvailabilityProperty, value); }
        }

        public string StatusText
        {
            get { return (string)GetValue(StatusTextProperty); }
            set { SetValue(StatusTextProperty, value); }
        }

        public bool ReferenceActive
        {
            get { return (bool)GetValue(ReferenceActiveProperty); }
            set { SetValue(ReferenceActiveProperty, value); }
        }

        public bool ShowLabels
        {
            get { return (bool)GetValue(ShowLabelsProperty); }
            set { SetValue(ShowLabelsProperty, value); }
        }

        public OrientationPreview()
        {
            InitializeComponent();
            UpdateVisual();
        }

        public static double ClampNormalized(double value)
        {
            if (value < -1d) return -1d;
            if (value > 1d) return 1d;
            return value;
        }

        public static Point CalculateForwardPoint(double pitch, double yaw, double roll)
        {
            Point3D forward = Rotate(new Point3D(0, 0, BodyLength / 2 + 28),
                ClampNormalized(pitch) * 35,
                ClampNormalized(yaw) * 35,
                ClampNormalized(roll) * 35);
            return Project(forward);
        }

        private void UpdateVisual()
        {
            double pitch = ClampNormalized(Pitch);
            double yaw = ClampNormalized(Yaw);
            double roll = ClampNormalized(Roll);
            double pitchAngle = pitch * 35;
            double yawAngle = yaw * 35;
            double rollAngle = roll * 35;

            Point3D[] corners =
            {
                new Point3D(-BodyWidth / 2, -BodyHeight / 2, -BodyLength / 2),
                new Point3D( BodyWidth / 2, -BodyHeight / 2, -BodyLength / 2),
                new Point3D( BodyWidth / 2,  BodyHeight / 2, -BodyLength / 2),
                new Point3D(-BodyWidth / 2,  BodyHeight / 2, -BodyLength / 2),
                new Point3D(-BodyWidth / 2, -BodyHeight / 2,  BodyLength / 2),
                new Point3D( BodyWidth / 2, -BodyHeight / 2,  BodyLength / 2),
                new Point3D( BodyWidth / 2,  BodyHeight / 2,  BodyLength / 2),
                new Point3D(-BodyWidth / 2,  BodyHeight / 2,  BodyLength / 2)
            };

            Point[] projected = new Point[corners.Length];
            for (int i = 0; i < corners.Length; i++)
                projected[i] = Project(Rotate(corners[i], pitchAngle, yawAngle, rollAngle));

            bodySide.Points = Points(projected[0], projected[1], projected[5], projected[4]);
            bodyTop.Points = Points(projected[0], projected[4], projected[7], projected[3]);
            bodyFront.Points = Points(projected[4], projected[5], projected[6], projected[7]);

            Point front = Project(Rotate(new Point3D(0, 0, BodyLength / 2 + 4), pitchAngle, yawAngle, rollAngle));
            Point cue = CalculateForwardPoint(pitch, yaw, roll);
            forwardLine.X1 = front.X;
            forwardLine.Y1 = front.Y;
            forwardLine.X2 = cue.X;
            forwardLine.Y2 = cue.Y;
            forwardHead.Points = Arrowhead(front, cue);

            Canvas.SetLeft(referenceMarker, CenterX - 4);
            Canvas.SetTop(referenceMarker, CenterY - 4);
            referenceMarker.Visibility = ReferenceActive ? Visibility.Visible : Visibility.Collapsed;
            pitchLabel.Text = ShowLabels ? string.Format("Pitch {0:0.00}", pitch) : string.Empty;
            yawLabel.Text = ShowLabels ? string.Format("Yaw {0:0.00}", yaw) : string.Empty;
            rollLabel.Text = ShowLabels ? string.Format("Roll {0:0.00}", roll) : string.Empty;
            UpdateStateVisual();
        }

        private void UpdateStateVisual()
        {
            bool active = Availability == OrientationAvailability.Active;
            statusBorder.Visibility = active && string.IsNullOrEmpty(StatusText)
                ? Visibility.Collapsed
                : Visibility.Visible;
            statusText.Text = string.IsNullOrEmpty(StatusText)
                ? Availability.ToString()
                : StatusText;
            statusText.Foreground = active ? Brushes.White : Brushes.Orange;
            bodySide.Opacity = active ? 1 : 0.35;
            bodyTop.Opacity = active ? 1 : 0.35;
            bodyFront.Opacity = active ? 1 : 0.35;
            forwardLine.Opacity = active ? 1 : 0.2;
            forwardHead.Opacity = active ? 1 : 0.2;
        }

        private static PointCollection Points(params Point[] points)
        {
            return new PointCollection(points);
        }

        private static PointCollection Arrowhead(Point start, Point end)
        {
            Vector direction = start - end;
            if (direction.Length < 0.1)
                direction = new Vector(0, -1);
            direction.Normalize();
            Vector side = new Vector(-direction.Y, direction.X);
            Point basePoint = end + direction * 10;
            return Points(end, basePoint + side * 5, basePoint - side * 5);
        }

        private static Point Project(Point3D point)
        {
            return new Point(
                CenterX + point.X + point.Z * ProjectionX,
                CenterY - point.Y - point.Z * ProjectionY);
        }

        private static Point3D Rotate(Point3D point, double pitch, double yaw, double roll)
        {
            double pitchRad = pitch * Math.PI / 180d;
            double yawRad = yaw * Math.PI / 180d;
            double rollRad = roll * Math.PI / 180d;

            double cos = Math.Cos(rollRad);
            double sin = Math.Sin(rollRad);
            double x = point.X * cos - point.Y * sin;
            double y = point.X * sin + point.Y * cos;
            point = new Point3D(x, y, point.Z);

            cos = Math.Cos(pitchRad);
            sin = Math.Sin(pitchRad);
            y = point.Y * cos - point.Z * sin;
            double z = point.Y * sin + point.Z * cos;
            point = new Point3D(point.X, y, z);

            cos = Math.Cos(yawRad);
            sin = Math.Sin(yawRad);
            x = point.X * cos + point.Z * sin;
            z = -point.X * sin + point.Z * cos;
            return new Point3D(x, point.Y, z);
        }

        private static void OnOrientationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((OrientationPreview)d).UpdateVisual();
        }

        private static void OnStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((OrientationPreview)d).UpdateVisual();
        }

        private struct Point3D
        {
            public double X;
            public double Y;
            public double Z;

            public Point3D(double x, double y, double z)
            {
                X = x;
                Y = y;
                Z = z;
            }
        }
    }
}
