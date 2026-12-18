using System;
using System.Collections.Generic;

namespace NintrollerLib
{
    /// <summary>
    /// Controls which axes snap to neutral when orientation is recentered.
    /// </summary>
    public enum GyroResetMode
    {
        /// <summary>
        /// Zeroes Yaw and Pitch at the current pose while keeping Roll aligned to real gravity.
        /// </summary>
        AimYawAndPitch = 0,

        /// <summary>
        /// Zeroes Pitch, Yaw, and Roll at the current pose.
        /// </summary>
        AllAxes = 1
    }

    /// <summary>
    /// Discrete held roll stance of the controller relative to gravity.
    /// </summary>
    public enum GyroPosture
    {
        Upright = 0,
        LeftSide = 1,
        RightSide = 2,
        UpsideDown = 3
    }

    /// <summary>
    /// Discrete world-space directional flick or roll twist impulse.
    /// </summary>
    public enum GyroFlickDirection
    {
        None = 0,
        Up = 1,
        UpRight = 2,
        Right = 3,
        DownRight = 4,
        Down = 5,
        DownLeft = 6,
        Left = 7,
        UpLeft = 8,
        RollLeft = 9,
        RollRight = 10
    }

    /// <summary>
    /// 2D normalized stroke point for teachable gyro gestures.
    /// </summary>
    public struct GyroGesturePoint
    {
        public double X;
        public double Y;

        public GyroGesturePoint(double x, double y)
        {
            X = x;
            Y = y;
        }
    }

    /// <summary>
    /// User-taught gesture template matched against scale-invariant world-space gyro trajectories.
    /// </summary>
    public class GyroGestureTemplate
    {
        public const int ResamplePointCount = 32;
        public const double MinStrokePathDegrees = 12.0;

        public string Name { get; set; }
        public bool Enabled { get; set; }
        public bool Continuous { get; set; }
        public double Threshold { get; set; }
        public double MinPathDegrees { get; set; }
        public double MinSpeedDegPerSec { get; set; }
        public double RecordedPathDegrees { get; set; }
        public double RecordedExtentDegrees { get; set; }
        public double RecordedPeakSpeedDegPerSec { get; set; }
        public List<GyroGesturePoint> Points { get; set; }

        public GyroGestureTemplate()
        {
            Name = "";
            Enabled = false;
            Continuous = false;
            Threshold = 0.78;
            MinPathDegrees = 0;
            MinSpeedDegPerSec = 0;
            RecordedPathDegrees = 0;
            RecordedExtentDegrees = 0;
            RecordedPeakSpeedDegPerSec = 0;
            Points = new List<GyroGesturePoint>();
        }

        public GyroGestureTemplate Clone()
        {
            var copy = new GyroGestureTemplate
            {
                Name = Name ?? "",
                Enabled = Enabled,
                Continuous = Continuous,
                Threshold = Threshold > 0 ? Threshold : 0.78,
                MinPathDegrees = Math.Max(0, MinPathDegrees),
                MinSpeedDegPerSec = Math.Max(0, MinSpeedDegPerSec),
                RecordedPathDegrees = Math.Max(0, RecordedPathDegrees),
                RecordedExtentDegrees = Math.Max(0, RecordedExtentDegrees),
                RecordedPeakSpeedDegPerSec = Math.Max(0, RecordedPeakSpeedDegPerSec),
                Points = new List<GyroGesturePoint>(Points != null ? Points.Count : 0)
            };
            if (Points != null)
            {
                for (int i = 0; i < Points.Count; i++)
                    copy.Points.Add(Points[i]);
            }
            return copy;
        }

        public static double ComputePathLength(IList<GyroGesturePoint> raw)
        {
            if (raw == null || raw.Count < 2)
                return 0;

            double total = 0;
            for (int i = 1; i < raw.Count; i++)
            {
                double dx = raw[i].X - raw[i - 1].X;
                double dy = raw[i].Y - raw[i - 1].Y;
                total += Math.Sqrt(dx * dx + dy * dy);
            }
            return total;
        }

        public static double ComputeAngularSpan(IList<GyroGesturePoint> raw)
        {
            if (raw == null || raw.Count < 2)
                return 0;

            double minX = raw[0].X, maxX = raw[0].X;
            double minY = raw[0].Y, maxY = raw[0].Y;
            for (int i = 1; i < raw.Count; i++)
            {
                if (raw[i].X < minX) minX = raw[i].X;
                if (raw[i].X > maxX) maxX = raw[i].X;
                if (raw[i].Y < minY) minY = raw[i].Y;
                if (raw[i].Y > maxY) maxY = raw[i].Y;
            }
            return Math.Max(maxX - minX, maxY - minY);
        }

        public static double ComputeHalfExtent(IList<GyroGesturePoint> raw)
        {
            return ComputeAngularSpan(raw) * 0.5;
        }

        public static List<GyroGesturePoint> NormalizeStroke(IList<GyroGesturePoint> raw, int targetCount = ResamplePointCount)
        {
            var result = new List<GyroGesturePoint>();
            if (raw == null || raw.Count < 3 || targetCount < 4)
                return result;

            double totalLen = ComputePathLength(raw);
            if (totalLen < 1e-4)
                return result;

            double step = totalLen / (targetCount - 1);
            double accum = 0;
            var resampled = new List<GyroGesturePoint>(targetCount) { raw[0] };
            GyroGesturePoint prev = raw[0];

            for (int i = 1; i < raw.Count; i++)
            {
                GyroGesturePoint curr = raw[i];
                double dx = curr.X - prev.X;
                double dy = curr.Y - prev.Y;
                double segLen = Math.Sqrt(dx * dx + dy * dy);
                if (segLen < 1e-8)
                {
                    prev = curr;
                    continue;
                }

                while (accum + segLen >= step && resampled.Count < targetCount)
                {
                    double t = (step - accum) / segLen;
                    var pt = new GyroGesturePoint(prev.X + t * dx, prev.Y + t * dy);
                    resampled.Add(pt);
                    prev = pt;
                    dx = curr.X - prev.X;
                    dy = curr.Y - prev.Y;
                    segLen = Math.Sqrt(dx * dx + dy * dy);
                    accum = 0;
                }

                accum += segLen;
                prev = curr;
            }

            while (resampled.Count < targetCount)
                resampled.Add(raw[raw.Count - 1]);

            double cx = 0, cy = 0;
            for (int i = 0; i < resampled.Count; i++)
            {
                cx += resampled[i].X;
                cy += resampled[i].Y;
            }
            cx /= resampled.Count;
            cy /= resampled.Count;

            double sumSq = 0;
            for (int i = 0; i < resampled.Count; i++)
            {
                double x = resampled[i].X - cx;
                double y = resampled[i].Y - cy;
                resampled[i] = new GyroGesturePoint(x, y);
                sumSq += x * x + y * y;
            }

            double rms = Math.Sqrt(sumSq / resampled.Count);
            if (rms < 1e-5)
                return result;

            for (int i = 0; i < resampled.Count; i++)
                result.Add(new GyroGesturePoint(resampled[i].X / rms, resampled[i].Y / rms));

            return result;
        }

        public static double ScoreSimilarity(IList<GyroGesturePoint> a, IList<GyroGesturePoint> b)
        {
            if (a == null || b == null || a.Count == 0 || a.Count != b.Count)
                return 0;

            double dot = 0;
            for (int i = 0; i < a.Count; i++)
                dot += a[i].X * b[i].X + a[i].Y * b[i].Y;

            double score = dot / a.Count;
            if (score < 0) return 0;
            if (score > 1) return 1;
            return score;
        }
    }

    /// <summary>
    /// User-defined calibration for gyroscope speed, angle normalization, and pointer bounds.
    /// </summary>
    public struct GyroCalibration
    {
        // Speed normalization: deg/s that maps to 1.0 output (per axis)
        public double speedMaxX;
        public double speedMaxY;
        public double speedMaxZ;

        // Gyro rate noise gate in deg/s (suppresses resting micro-drift/jitter).
        public double speedDeadzone;

        // Angle normalization: Pitch/Yaw/Roll value at rest position (degrees)
        public double angleCenterX;
        public double angleCenterY;
        public double angleCenterZ;

        // Angle normalization: degrees from center that equals 1.0 output
        public double angleRangeX;
        public double angleRangeY;
        public double angleRangeZ;

        // Angle dead zone in degrees around the runtime center.
        public double angleDeadzoneX;
        public double angleDeadzoneY;
        public double angleDeadzoneZ;

        // Gravity-assisted tilt correction strength (0.05..1.0).
        public double gravityCorrectionStrength;

        // Which axes snap to neutral when orientation is recentered.
        public GyroResetMode resetMode;

        // Optional calibrated angular screen bounds for pointer output (-1..+1).
        public bool usePointerBounds;
        public double pointerMinX;
        public double pointerMaxX;
        public double pointerMinY;
        public double pointerMaxY;
        public double pointerDeadzone;

        // Motion hotspot / flick classifier settings.
        public double flickThreshold;
        public double flickPulseMs;
        public double flickCooldownMs;
        public bool flickEightWay;

        // Custom teachable gesture slots & timings.
        public const int GestureSlotCount = 8;
        public double gesturePulseMs;
        public double gestureCooldownMs;
        public string gestureRecordButton;
        public List<GyroGestureTemplate> gestureTemplates;

        /// <summary>
        /// Default calibration: 380 deg/s = full speed, ±45° = full angle deflection,
        /// centers at 0° (flat on a table pointing forward).
        /// </summary>
        public static GyroCalibration Default => new GyroCalibration
        {
            speedMaxX = 380.0,
            speedMaxY = 380.0,
            speedMaxZ = 380.0,
            speedDeadzone = 1.5,

            angleCenterX = 0.0,
            angleCenterY = 0.0,
            angleCenterZ = 0.0,

            angleRangeX = 45.0,
            angleRangeY = 45.0,
            angleRangeZ = 45.0,

            angleDeadzoneX = 0.0,
            angleDeadzoneY = 0.0,
            angleDeadzoneZ = 0.0,

            gravityCorrectionStrength = 0.5,
            resetMode = GyroResetMode.AimYawAndPitch,
            usePointerBounds = false,
            pointerMinX = -45.0,
            pointerMaxX = 45.0,
            pointerMinY = -45.0,
            pointerMaxY = 45.0,
            pointerDeadzone = 0.0,

            flickThreshold = 160.0,
            flickPulseMs = 90.0,
            flickCooldownMs = 240.0,
            flickEightWay = false,

            gesturePulseMs = 120.0,
            gestureCooldownMs = 350.0,
            gestureRecordButton = "wB",
            gestureTemplates = CreateDefaultGestureSlots(),
        };

        public static List<GyroGestureTemplate> CreateDefaultGestureSlots()
        {
            var list = new List<GyroGestureTemplate>(GestureSlotCount);
            for (int i = 0; i < GestureSlotCount; i++)
            {
                list.Add(new GyroGestureTemplate { Name = "Gesture " + (i + 1) });
            }
            return list;
        }

        public GyroCalibration Clone()
        {
            GyroCalibration copy = this;
            copy.gestureTemplates = new List<GyroGestureTemplate>(GestureSlotCount);
            for (int i = 0; i < GestureSlotCount; i++)
            {
                GyroGestureTemplate src = (gestureTemplates != null && i < gestureTemplates.Count && gestureTemplates[i] != null)
                    ? gestureTemplates[i].Clone()
                    : new GyroGestureTemplate { Name = "Gesture " + (i + 1) };
                if (string.IsNullOrWhiteSpace(src.Name))
                    src.Name = "Gesture " + (i + 1);
                copy.gestureTemplates.Add(src);
            }
            if (copy.gesturePulseMs <= 0) copy.gesturePulseMs = 120.0;
            if (copy.gestureCooldownMs <= 0) copy.gestureCooldownMs = 350.0;
            if (string.IsNullOrWhiteSpace(copy.gestureRecordButton)) copy.gestureRecordButton = "wB";
            return copy;
        }

        public GyroGestureTemplate GetGestureSlot(int index)
        {
            if (index < 0 || index >= GestureSlotCount || gestureTemplates == null || index >= gestureTemplates.Count)
                return null;
            return gestureTemplates[index];
        }

        /// <summary>
        /// Returns true if calibrated pointer bounds describe a valid non-empty span.
        /// </summary>
        public static bool HasValidPointerBounds(GyroCalibration calibration)
        {
            return calibration.usePointerBounds &&
                calibration.pointerMaxX - calibration.pointerMinX >= 2.0 &&
                calibration.pointerMaxY - calibration.pointerMinY >= 2.0;
        }

        /// <summary>
        /// Maps a bounded pointer angle (degrees) into -1..+1 with an optional dead zone around the box midpoint.
        /// </summary>
        public static double NormalizePointerCoordinate(double angleDeg, double minDeg, double maxDeg, double deadzoneDeg)
        {
            double span = maxDeg - minDeg;
            if (span <= 0) return 0;

            double center = (minDeg + maxDeg) * 0.5;
            double halfSpan = span * 0.5;
            double delta = angleDeg - center;
            double magnitude = Math.Abs(delta);
            double dz = Math.Max(0, Math.Min(halfSpan - double.Epsilon, deadzoneDeg));
            if (magnitude <= dz)
                return 0;

            double normalized = (magnitude - dz) / (halfSpan - dz);
            return Math.Sign(delta) * Math.Max(0, Math.Min(1.0, normalized));
        }

        /// <summary>
        /// Normalizes a deg/s speed value to -1.0..+1.0 using the given max.
        /// </summary>
        public static double NormalizeSpeed(double speed, double max)
        {
            if (max <= 0) return 0;
            return Math.Max(-1.0, Math.Min(1.0, speed / max));
        }

        /// <summary>
        /// Normalizes an absolute angle (0-360) relative to a center and range to -1.0..+1.0.
        /// </summary>
        public static double NormalizeAngle(double angle, double center, double range)
        {
            return NormalizeAngle(angle, center, range, 0);
        }

        /// <summary>
        /// Normalizes an angle with a dead zone around the center to -1.0..+1.0.
        /// </summary>
        public static double NormalizeAngle(double angle, double center, double range, double deadzone)
        {
            if (range <= 0) return 0;

            // Convert 0-360 to ±180 relative to center
            double delta = angle - center;
            // Wrap delta to ±180
            if (delta > 180) delta -= 360;
            else if (delta < -180) delta += 360;

            deadzone = Math.Max(0, Math.Min(Math.Abs(range) - double.Epsilon, deadzone));
            double magnitude = Math.Abs(delta);
            if (magnitude <= deadzone)
                return 0;

            double activeRange = range - deadzone;
            double normalizedMagnitude = (magnitude - deadzone) / activeRange;
            normalizedMagnitude = Math.Max(0, Math.Min(1.0, normalizedMagnitude));
            return Math.Sign(delta) * normalizedMagnitude;
        }
    }
}
