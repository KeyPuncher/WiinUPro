using System;

namespace NintrollerLib
{
    /// <summary>
    /// User-defined calibration for gyroscope speed and angle normalization.
    /// Speed: defines how many deg/s equals a normalized output of 1.0.
    /// Angle: defines the rest-position center and half-range (degrees from center = 1.0).
    /// </summary>
    public struct GyroCalibration
    {
        // Speed normalization: deg/s that maps to 1.0 output (per axis)
        public double speedMaxX;
        public double speedMaxY;
        public double speedMaxZ;

        // Angle normalization: Pitch/Yaw/Roll value at rest position (degrees, 0-360)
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

        /// <summary>
        /// Default calibration: 380 deg/s = full speed, ±45° = full angle deflection,
        /// centers at 0° (flat on a table pointing forward).
        /// </summary>
        public static GyroCalibration Default => new GyroCalibration
        {
            speedMaxX = 380.0,
            speedMaxY = 380.0,
            speedMaxZ = 380.0,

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
        };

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
