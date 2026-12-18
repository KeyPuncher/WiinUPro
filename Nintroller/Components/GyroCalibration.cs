using System;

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

        /// <summary>
        /// Default calibration: 380 deg/s = full speed, ±45° = full angle deflection,
        /// centers at 0° (flat on a table pointing forward).
        /// </summary>
        public static GyroCalibration Default => new GyroCalibration
        {
            speedMaxX = 380.0,
            speedMaxY = 380.0,
            speedMaxZ = 380.0,
            speedDeadzone = 1.0,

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
        };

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
