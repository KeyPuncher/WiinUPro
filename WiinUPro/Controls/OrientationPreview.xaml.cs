using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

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
        private const double CenterY = 108;
        private const double BodyWidth = 42;
        private const double BodyHeight = 14;
        private const double BodyLength = 118;
        private const double PerspectiveDistance = 380;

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

        public static readonly DependencyProperty UseOrientationBasisProperty =
            DependencyProperty.Register("UseOrientationBasis", typeof(bool), typeof(OrientationPreview),
                new PropertyMetadata(false, OnOrientationChanged));

        public static readonly DependencyProperty RightXProperty =
            DependencyProperty.Register("RightX", typeof(double), typeof(OrientationPreview),
                new PropertyMetadata(1d, OnOrientationChanged));
        public static readonly DependencyProperty RightYProperty =
            DependencyProperty.Register("RightY", typeof(double), typeof(OrientationPreview),
                new PropertyMetadata(0d, OnOrientationChanged));
        public static readonly DependencyProperty RightZProperty =
            DependencyProperty.Register("RightZ", typeof(double), typeof(OrientationPreview),
                new PropertyMetadata(0d, OnOrientationChanged));
        public static readonly DependencyProperty UpXProperty =
            DependencyProperty.Register("UpX", typeof(double), typeof(OrientationPreview),
                new PropertyMetadata(0d, OnOrientationChanged));
        public static readonly DependencyProperty UpYProperty =
            DependencyProperty.Register("UpY", typeof(double), typeof(OrientationPreview),
                new PropertyMetadata(1d, OnOrientationChanged));
        public static readonly DependencyProperty UpZProperty =
            DependencyProperty.Register("UpZ", typeof(double), typeof(OrientationPreview),
                new PropertyMetadata(0d, OnOrientationChanged));
        public static readonly DependencyProperty ForwardXProperty =
            DependencyProperty.Register("ForwardX", typeof(double), typeof(OrientationPreview),
                new PropertyMetadata(0d, OnOrientationChanged));
        public static readonly DependencyProperty ForwardYProperty =
            DependencyProperty.Register("ForwardY", typeof(double), typeof(OrientationPreview),
                new PropertyMetadata(0d, OnOrientationChanged));
        public static readonly DependencyProperty ForwardZProperty =
            DependencyProperty.Register("ForwardZ", typeof(double), typeof(OrientationPreview),
                new PropertyMetadata(1d, OnOrientationChanged));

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

        public bool UseOrientationBasis
        {
            get { return (bool)GetValue(UseOrientationBasisProperty); }
            set { SetValue(UseOrientationBasisProperty, value); }
        }

        public double RightX { get { return (double)GetValue(RightXProperty); } set { SetValue(RightXProperty, value); } }
        public double RightY { get { return (double)GetValue(RightYProperty); } set { SetValue(RightYProperty, value); } }
        public double RightZ { get { return (double)GetValue(RightZProperty); } set { SetValue(RightZProperty, value); } }
        public double UpX { get { return (double)GetValue(UpXProperty); } set { SetValue(UpXProperty, value); } }
        public double UpY { get { return (double)GetValue(UpYProperty); } set { SetValue(UpYProperty, value); } }
        public double UpZ { get { return (double)GetValue(UpZProperty); } set { SetValue(UpZProperty, value); } }
        public double ForwardX { get { return (double)GetValue(ForwardXProperty); } set { SetValue(ForwardXProperty, value); } }
        public double ForwardY { get { return (double)GetValue(ForwardYProperty); } set { SetValue(ForwardYProperty, value); } }
        public double ForwardZ { get { return (double)GetValue(ForwardZProperty); } set { SetValue(ForwardZProperty, value); } }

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
        private readonly PointCollection _bodyBottomPoints = new PointCollection();
        private readonly PointCollection _bodyRightPoints = new PointCollection();
        private readonly PointCollection _bodyBackPoints = new PointCollection();
        private readonly PointCollection _bodyFrontPoints = new PointCollection();
        private readonly PointCollection _dPadPoints = new PointCollection();
        private readonly PointCollection _aButtonPoints = new PointCollection();
        private readonly PointCollection _bButtonPoints = new PointCollection();
        private readonly PointCollection _forwardHeadPoints = new PointCollection();
        private readonly Point3D[] _dPad = new Point3D[12];
        private readonly Point3D[] _bButton = new Point3D[4];
        private Point3D _topControlCenter;
        private readonly double[] _faceDepths = new double[6];
        private readonly Polygon[] _faces = new Polygon[6];
        private bool _suppressVisualUpdate;

        public void BeginUpdate()
        {
            _suppressVisualUpdate = true;
        }

        public void EndUpdate()
        {
            _suppressVisualUpdate = false;
            UpdateVisual();
        }

        public OrientationPreview()
        {
            InitializeComponent();
            _faces[0] = bodyTop;
            _faces[1] = bodySide;
            _faces[2] = bodyBottom;
            _faces[3] = bodyRight;
            _faces[4] = bodyBack;
            _faces[5] = bodyFront;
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
                _projected[i] = Project(Transform(_corners[i], pitchAngle, yawAngle, rollAngle));

            SetPoints(_bodyTopPoints, _projected[0], _projected[1], _projected[5], _projected[4]);
            SetPoints(_bodyBottomPoints, _projected[3], _projected[7], _projected[6], _projected[2]);
            SetPoints(_bodySidePoints, _projected[0], _projected[4], _projected[7], _projected[3]);
            SetPoints(_bodyRightPoints, _projected[1], _projected[2], _projected[6], _projected[5]);
            SetPoints(_bodyBackPoints, _projected[0], _projected[3], _projected[2], _projected[1]);
            SetPoints(_bodyFrontPoints, _projected[4], _projected[5], _projected[6], _projected[7]);
            bodyTop.Points = _bodyTopPoints;
            bodyBottom.Points = _bodyBottomPoints;
            bodySide.Points = _bodySidePoints;
            bodyRight.Points = _bodyRightPoints;
            bodyBack.Points = _bodyBackPoints;
            bodyFront.Points = _bodyFrontPoints;
            UpdateFaceDepth(pitchAngle, yawAngle, rollAngle);

            UpdateTopControls(pitchAngle, yawAngle, rollAngle);

            Point front = Project(Transform(new Point3D(0, 0, BodyLength / 2 + 4),
                pitchAngle, yawAngle, rollAngle));
            Point cue = UseOrientationBasis
                ? Project(Transform(new Point3D(0, 0, BodyLength / 2 + 28),
                    pitchAngle, yawAngle, rollAngle))
                : UseAbsoluteAngles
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
            Visibility refVis = (ReferenceActive && Availability == OrientationAvailability.Active)
                ? Visibility.Visible
                : Visibility.Collapsed;
            referenceMarker.Visibility = refVis;
            refCrossH.Visibility = refVis;
            refCrossV.Visibility = refVis;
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

            Visibility geomVis = active ? Visibility.Visible : Visibility.Collapsed;
            bodySide.Visibility = geomVis;
            bodyTop.Visibility = geomVis;
            bodyBottom.Visibility = geomVis;
            bodyRight.Visibility = geomVis;
            bodyBack.Visibility = geomVis;
            bodyFront.Visibility = geomVis;
            dPadShape.Visibility = geomVis;
            aButtonShape.Visibility = geomVis;
            bButtonShape.Visibility = geomVis;
            forwardLine.Visibility = geomVis;
            forwardHead.Visibility = geomVis;
        }

        private void UpdateTopControls(double pitch, double yaw, double roll)
        {
            const double topY = -BodyHeight / 2 - 0.8;
            const double undersideY = BodyHeight / 2 + 0.8;

            _dPad[0] = new Point3D(-5, topY, 38);
            _dPad[1] = new Point3D(5, topY, 38);
            _dPad[2] = new Point3D(5, topY, 32);
            _dPad[3] = new Point3D(11, topY, 32);
            _dPad[4] = new Point3D(11, topY, 22);
            _dPad[5] = new Point3D(5, topY, 22);
            _dPad[6] = new Point3D(5, topY, 16);
            _dPad[7] = new Point3D(-5, topY, 16);
            _dPad[8] = new Point3D(-5, topY, 22);
            _dPad[9] = new Point3D(-11, topY, 22);
            _dPad[10] = new Point3D(-11, topY, 32);
            _dPad[11] = new Point3D(-5, topY, 32);
            SetProjectedPoints(_dPadPoints, _dPad, pitch, yaw, roll);
            dPadShape.Points = _dPadPoints;

            _topControlCenter = new Point3D(0, topY, 6);
            SetProjectedEllipse(_aButtonPoints, _topControlCenter, 6, 6, pitch, yaw, roll);
            aButtonShape.Points = _aButtonPoints;

            _bButton[0] = new Point3D(-6, undersideY, 15);
            _bButton[1] = new Point3D(6, undersideY, 15);
            _bButton[2] = new Point3D(6, undersideY, 29);
            _bButton[3] = new Point3D(-6, undersideY, 29);
            SetProjectedPoints(_bButtonPoints, _bButton, pitch, yaw, roll);
            bButtonShape.Points = _bButtonPoints;
        }

        private void UpdateFaceDepth(double pitch, double yaw, double roll)
        {
            _faceDepths[0] = AverageDepth(0, 1, 5, 4, pitch, yaw, roll);
            _faceDepths[1] = AverageDepth(0, 4, 7, 3, pitch, yaw, roll);
            _faceDepths[2] = AverageDepth(3, 7, 6, 2, pitch, yaw, roll);
            _faceDepths[3] = AverageDepth(1, 2, 6, 5, pitch, yaw, roll);
            _faceDepths[4] = AverageDepth(0, 3, 2, 1, pitch, yaw, roll);
            _faceDepths[5] = AverageDepth(4, 5, 6, 7, pitch, yaw, roll);

            for (int i = 0; i < _faces.Length; i++)
            {
                int order = 0;
                for (int j = 0; j < _faceDepths.Length; j++)
                    if (_faceDepths[j] > _faceDepths[i])
                        order++;
                Panel.SetZIndex(_faces[i], order * 2);
            }

            Panel.SetZIndex(dPadShape, Panel.GetZIndex(bodyTop) + 1);
            Panel.SetZIndex(aButtonShape, Panel.GetZIndex(bodyTop) + 1);
            Panel.SetZIndex(bButtonShape, Panel.GetZIndex(bodyBottom) + 1);
        }

        private double AverageDepth(int first, int second, int third, int fourth,
            double pitch, double yaw, double roll)
        {
            return (Transform(_corners[first], pitch, yaw, roll).Z +
                    Transform(_corners[second], pitch, yaw, roll).Z +
                    Transform(_corners[third], pitch, yaw, roll).Z +
                    Transform(_corners[fourth], pitch, yaw, roll).Z) / 4;
        }

        private Point3D Transform(Point3D point, double pitch, double yaw, double roll)
        {
            if (!UseOrientationBasis)
                return Rotate(point, pitch, yaw, roll);

            // The live sensor frame and the 2D preview use opposite handedness
            // for pitch and roll. Reflect both sides of the basis transform so
            // those axes match the physical controller while yaw is unchanged.
            double x = point.X * RightX - point.Y * UpX + point.Z * ForwardX;
            double y = point.X * RightY - point.Y * UpY + point.Z * ForwardY;
            double z = point.X * RightZ - point.Y * UpZ + point.Z * ForwardZ;
            return new Point3D(x, -y, z);
        }

        private void SetProjectedPoints(PointCollection target, Point3D[] points, double pitch, double yaw, double roll)
        {
            target.Clear();
            for (int i = 0; i < points.Length; i++)
                target.Add(Project(Transform(points[i], pitch, yaw, roll)));
        }

        private void SetProjectedEllipse(PointCollection target, Point3D center, double radiusX, double radiusZ,
            double pitch, double yaw, double roll)
        {
            target.Clear();
            const int pointCount = 12;
            for (int i = 0; i < pointCount; i++)
            {
                double angle = i * 2 * Math.PI / pointCount;
                Point3D point = new Point3D(
                    center.X + Math.Cos(angle) * radiusX,
                    center.Y,
                    center.Z + Math.Sin(angle) * radiusZ);
                target.Add(Project(Transform(point, pitch, yaw, roll)));
            }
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
            double clampedZ = Math.Max(-150d, Math.Min(150d, point.Z));
            double scale = PerspectiveDistance / (PerspectiveDistance - clampedZ * 0.45d);
            return new Point(
                CenterX + point.X * scale,
                CenterY + point.Y * scale);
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
            if (!preview._suppressVisualUpdate)
                preview.UpdateVisual();
        }

        private static void OnStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            OrientationPreview preview = (OrientationPreview)d;
            if (!preview._suppressVisualUpdate)
                preview.UpdateVisual();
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
