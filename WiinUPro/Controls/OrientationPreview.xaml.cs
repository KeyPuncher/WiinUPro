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

        public static readonly DependencyProperty PitchAngleProperty =
            DependencyProperty.Register("PitchAngle", typeof(double), typeof(OrientationPreview),
                new PropertyMetadata(0d, OnOrientationChanged));

        public static readonly DependencyProperty YawAngleProperty =
            DependencyProperty.Register("YawAngle", typeof(double), typeof(OrientationPreview),
                new PropertyMetadata(0d, OnOrientationChanged));

        public static readonly DependencyProperty RollAngleProperty =
            DependencyProperty.Register("RollAngle", typeof(double), typeof(OrientationPreview),
                new PropertyMetadata(0d, OnOrientationChanged));

        public static readonly DependencyProperty UseAbsoluteAnglesProperty =
            DependencyProperty.Register("UseAbsoluteAngles", typeof(bool), typeof(OrientationPreview),
                new PropertyMetadata(false, OnOrientationChanged));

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

        public double PitchAngle
        {
            get { return (double)GetValue(PitchAngleProperty); }
            set { SetValue(PitchAngleProperty, value); }
        }

        public double YawAngle
        {
            get { return (double)GetValue(YawAngleProperty); }
            set { SetValue(YawAngleProperty, value); }
        }

        public double RollAngle
        {
            get { return (double)GetValue(RollAngleProperty); }
            set { SetValue(RollAngleProperty, value); }
        }

        public bool UseAbsoluteAngles
        {
            get { return (bool)GetValue(UseAbsoluteAnglesProperty); }
            set { SetValue(UseAbsoluteAnglesProperty, value); }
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

        private bool _visualAnglesInitialized;
        private double _lastPitchAngle;
        private double _lastYawAngle;
        private double _lastRollAngle;
        private double _unwrappedPitchAngle;
        private double _unwrappedYawAngle;
        private double _unwrappedRollAngle;
        private readonly Point3D[] _corners = new Point3D[8];
        private readonly Point[] _projected = new Point[8];
        private readonly PointCollection _bodySidePoints = new PointCollection();
        private readonly PointCollection _bodyTopPoints = new PointCollection();
        private readonly PointCollection _bodyFrontPoints = new PointCollection();
        private readonly PointCollection _forwardHeadPoints = new PointCollection();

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

        public static OrientationRenderInputs CaptureNormalizedInputs(double pitch, double yaw, double roll)
        {
            return new OrientationRenderInputs(
                ClampNormalized(pitch),
                ClampNormalized(yaw),
                ClampNormalized(roll));
        }

        public static Point CalculateForwardPoint(double pitch, double yaw, double roll)
        {
            OrientationRenderInputs inputs = CaptureNormalizedInputs(pitch, yaw, roll);
            Point3D forward = Rotate(new Point3D(0, 0, BodyLength / 2 + 28),
                inputs.Pitch * 35,
                inputs.Yaw * 35,
                inputs.Roll * 35);
            return Project(forward);
        }

        public static Point CalculateForwardPointFromAngles(double pitchAngle, double yawAngle, double rollAngle)
        {
            Point3D forward = Rotate(new Point3D(0, 0, BodyLength / 2 + 28),
                pitchAngle,
                yawAngle,
                rollAngle);
            return Project(forward);
        }

        private void UpdateVisual()
        {
            if (Availability != OrientationAvailability.Active)
                _visualAnglesInitialized = false;

            OrientationRenderInputs inputs = CaptureNormalizedInputs(Pitch, Yaw, Roll);
            double pitch = inputs.Pitch;
            double yaw = inputs.Yaw;
            double roll = inputs.Roll;
            double pitchAngle;
            double yawAngle;
            double rollAngle;

            if (UseAbsoluteAngles)
            {
                if (!_visualAnglesInitialized)
                {
                    _lastPitchAngle = PitchAngle;
                    _lastYawAngle = YawAngle;
                    _lastRollAngle = RollAngle;
                    _unwrappedPitchAngle = PitchAngle;
                    _unwrappedYawAngle = YawAngle;
                    _unwrappedRollAngle = RollAngle;
                    _visualAnglesInitialized = true;
                }
                else
                {
                    _unwrappedPitchAngle += ShortestAngleDelta(_lastPitchAngle, PitchAngle);
                    _unwrappedYawAngle += ShortestAngleDelta(_lastYawAngle, YawAngle);
                    _unwrappedRollAngle += ShortestAngleDelta(_lastRollAngle, RollAngle);
                    _lastPitchAngle = PitchAngle;
                    _lastYawAngle = YawAngle;
                    _lastRollAngle = RollAngle;
                }

                pitchAngle = _unwrappedPitchAngle;
                yawAngle = _unwrappedYawAngle;
                rollAngle = _unwrappedRollAngle;
            }
            else
            {
                pitchAngle = pitch * 35;
                yawAngle = yaw * 35;
                rollAngle = roll * 35;
            }

            _corners[0] = new Point3D(-BodyWidth / 2, -BodyHeight / 2, -BodyLength / 2);
            _corners[1] = new Point3D( BodyWidth / 2, -BodyHeight / 2, -BodyLength / 2);
            _corners[2] = new Point3D( BodyWidth / 2,  BodyHeight / 2, -BodyLength / 2);
            _corners[3] = new Point3D(-BodyWidth / 2,  BodyHeight / 2, -BodyLength / 2);
            _corners[4] = new Point3D(-BodyWidth / 2, -BodyHeight / 2,  BodyLength / 2);
            _corners[5] = new Point3D( BodyWidth / 2, -BodyHeight / 2,  BodyLength / 2);
            _corners[6] = new Point3D( BodyWidth / 2,  BodyHeight / 2,  BodyLength / 2);
            _corners[7] = new Point3D(-BodyWidth / 2,  BodyHeight / 2,  BodyLength / 2);

            for (int i = 0; i < _corners.Length; i++)
                _projected[i] = Project(Rotate(_corners[i], pitchAngle, yawAngle, rollAngle));

            SetPoints(_bodySidePoints, _projected[0], _projected[1], _projected[5], _projected[4]);
            SetPoints(_bodyTopPoints, _projected[0], _projected[4], _projected[7], _projected[3]);
            SetPoints(_bodyFrontPoints, _projected[4], _projected[5], _projected[6], _projected[7]);
            bodySide.Points = _bodySidePoints;
            bodyTop.Points = _bodyTopPoints;
            bodyFront.Points = _bodyFrontPoints;

            Point front = Project(Rotate(new Point3D(0, 0, BodyLength / 2 + 4), pitchAngle, yawAngle, rollAngle));
            Point cue = UseAbsoluteAngles
                ? CalculateForwardPointFromAngles(pitchAngle, yawAngle, rollAngle)
                : CalculateForwardPoint(pitch, yaw, roll);
            forwardLine.X1 = front.X;
            forwardLine.Y1 = front.Y;
            forwardLine.X2 = cue.X;
            forwardLine.Y2 = cue.Y;
            SetArrowhead(_forwardHeadPoints, front, cue);
            forwardHead.Points = _forwardHeadPoints;

            Canvas.SetLeft(referenceMarker, CenterX - 4);
            Canvas.SetTop(referenceMarker, CenterY - 4);
            referenceMarker.Visibility = ReferenceActive ? Visibility.Visible : Visibility.Collapsed;
            pitchLabel.Text = ShowLabels
                ? string.Format("Pitch {0:0.00} ({1:0}°)", pitch, UseAbsoluteAngles ? NormalizeAngleForLabel(PitchAngle) : pitchAngle)
                : string.Empty;
            yawLabel.Text = ShowLabels
                ? string.Format("Yaw {0:0.00} ({1:0}°)", yaw, UseAbsoluteAngles ? NormalizeAngleForLabel(YawAngle) : yawAngle)
                : string.Empty;
            rollLabel.Text = ShowLabels
                ? string.Format("Roll {0:0.00} ({1:0}°)", roll, UseAbsoluteAngles ? NormalizeAngleForLabel(RollAngle) : rollAngle)
                : string.Empty;
            UpdateStateVisual();
        }

        private static double NormalizeAngleForLabel(double angle)
        {
            angle %= 360d;
            return angle < 0 ? angle + 360d : angle;
        }

        private static double ShortestAngleDelta(double previous, double current)
        {
            double delta = current - previous;
            while (delta > 180d) delta -= 360d;
            while (delta < -180d) delta += 360d;
            return delta;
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

        private static void SetPoints(PointCollection target, Point first, Point second, Point third, Point fourth)
        {
            target.Clear();
            target.Add(first);
            target.Add(second);
            target.Add(third);
            target.Add(fourth);
        }

        private static void SetArrowhead(PointCollection target, Point start, Point end)
        {
            Vector direction = start - end;
            if (direction.Length < 0.1)
                direction = new Vector(0, -1);
            direction.Normalize();
            Vector side = new Vector(-direction.Y, direction.X);
            Point basePoint = end + direction * 10;
            target.Clear();
            target.Add(end);
            target.Add(basePoint + side * 5);
            target.Add(basePoint - side * 5);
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
            OrientationPreview preview = (OrientationPreview)d;
            if (e.Property == UseAbsoluteAnglesProperty && !(bool)e.NewValue)
                preview._visualAnglesInitialized = false;
            preview.UpdateVisual();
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

        public struct OrientationRenderInputs
        {
            public readonly double Pitch;
            public readonly double Yaw;
            public readonly double Roll;

            public OrientationRenderInputs(double pitch, double yaw, double roll)
            {
                Pitch = pitch;
                Yaw = yaw;
                Roll = roll;
            }
        }
    }
}
