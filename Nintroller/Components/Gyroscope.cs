using System;

namespace NintrollerLib
{
    /// <summary>
    /// Class to hold Gyroscopic data.
    /// </summary>
    public struct Gyroscope : INintrollerParsable
    {
        public int rawX, rawY, rawZ;

        // Normalized angular velocity on each axis
        public double SpeedX, SpeedY, SpeedZ;

        // Normalized orientation on each axis
        public double Pitch, Yaw, Roll;
        // Absolute orientation in degrees (0-360)
        public double PitchAngle, YawAngle, RollAngle;
        // Controller front direction in the reset-relative reference frame.
        public double PointingX, PointingY, PointingZ;
        // Rectangular screen-oriented coordinates derived from pointing angles.
        public double PointerX, PointerY;
        public double RightX, RightY, RightZ;
        public double UpX, UpY, UpZ;
        private bool hasReference;
        private Quaternion orientation;
        private Quaternion referenceOrientation;
        private Vector3 referenceGravityWorld;
        private bool hasGravityReference;

        public int centerX, centerY, centerZ;
        private GyroCalibration calibration;
        public double SpeedAngleX, SpeedAngleY, SpeedAngleZ;

        public bool slowX, slowY, slowZ;
        public bool extensionConnected;
        private int restCalibrationRemaining;
        private int restCalibrationSampleCount;
        private long restSumX, restSumY, restSumZ;
        private ushort fastZeroY, fastZeroZ, fastZeroX;
        private ushort fastScaleY, fastScaleZ, fastScaleX;
        private byte fastDegreesDiv6;
        private ushort slowZeroY, slowZeroZ, slowZeroX;
        private ushort slowScaleY, slowScaleZ, slowScaleX;
        private byte slowDegreesDiv6;
        private bool hasFactoryCalibration;

        private GyroCalibration EffectiveCalibration
        {
            get
            {
                return calibration.speedMaxX > 0 &&
                       calibration.speedMaxY > 0 &&
                       calibration.speedMaxZ > 0
                    ? calibration
                    : GyroCalibration.Default;
            }
        }

        // Complementary filter weight: higher trusts gyro more, lower trusts accelerometer more
        private const double FILTER_WEIGHT = 0.98;
        private const double MIN_SAMPLE_INTERVAL = 0.0001;
        private const double MAX_SAMPLE_INTERVAL = 0.25;
        private const double MAX_GRAVITY_CORRECTION_SPEED = 8d;

        const double UNIT_PER_DEGREE = 8192 / 595d;
        const double HIGH_SPEED_MULT = 2000 / 440d;
        const double PITCH_SIGN = -1d;
        const double ROLL_SIGN = -1d;

        public void Parse(byte[] input, int offset = 0)
        {
            // Byte 3: bits 2-7 are Yaw bits 8-13. bit 1 is Yaw slow mode. bit 0 is Pitch slow mode.
            // Byte 4: bits 2-7 are Roll bits 8-13. bit 1 is Roll slow mode. bit 0 is Extension connected.
            // Byte 5: bits 2-7 are Pitch bits 8-13. bits 0-1 are unknown/unused?
            
            rawY = input[offset]     | ((input[offset + 3] & 0xFC) << 6); // Yaw
            rawZ = input[offset + 1] | ((input[offset + 4] & 0xFC) << 6); // Roll
            rawX = input[offset + 2] | ((input[offset + 5] & 0xFC) << 6); // Pitch

            slowY = (input[offset + 3] & 0x02) != 0; // Yaw slow mode
            slowX = (input[offset + 3] & 0x01) != 0; // Pitch slow mode
            slowZ = (input[offset + 4] & 0x02) != 0; // Roll slow mode

            extensionConnected = (input[offset + 4] & 0x01) == 0;

            SpeedAngleX = PITCH_SIGN * NormalizeSpeed(rawX, centerX, slowX, 0);
            SpeedAngleY = NormalizeSpeed(rawY, centerY, slowY, 1);
            SpeedAngleZ = ROLL_SIGN * NormalizeSpeed(rawZ, centerZ, slowZ, 2);
            RefreshNormalizedSpeedValues();
        }

        private double NormalizeSpeed(int raw, int center, bool slowMode, int axis)
        {
            if (hasFactoryCalibration)
            {
                ushort zero = slowMode ? GetSlowZero(axis) : GetFastZero(axis);
                ushort scale = slowMode ? GetSlowScale(axis) : GetFastScale(axis);
                byte degreesDiv6 = slowMode ? slowDegreesDiv6 : fastDegreesDiv6;
                if (scale > zero && degreesDiv6 > 0)
                    return (raw - center) * (degreesDiv6 * 6d) / (scale - zero);
            }

            double speed = (raw - center) / UNIT_PER_DEGREE;

            if (!slowMode)
            {
                speed *= HIGH_SPEED_MULT;
            }

            return speed;
        }

        public void UpdateOrientation(double dt, Accelerometer acc)
        {
            if (dt < MIN_SAMPLE_INTERVAL || dt > MAX_SAMPLE_INTERVAL)
            {
                RefreshNormalizedSpeedValues();
                return;
            }

            Vector3 angularVelocity = new Vector3(
                SpeedAngleX * (Math.PI / 180d),
                SpeedAngleY * (Math.PI / 180d),
                SpeedAngleZ * (Math.PI / 180d));
            orientation = Quaternion.Normalize(
                orientation * Quaternion.FromAngularVelocity(angularVelocity, dt));

            if (!hasReference)
            {
                referenceOrientation = orientation;
                hasReference = true;
            }

            Vector3 measuredGravity = Vector3.Normalize(new Vector3(
                acc.GravityX, acc.GravityZ, acc.GravityY));
            if (measuredGravity.Length > 0)
            {
                if (!hasGravityReference)
                {
                    referenceGravityWorld = orientation.Rotate(measuredGravity);
                    hasGravityReference = true;
                }

                Vector3 predictedGravity = Quaternion.Inverse(orientation).Rotate(referenceGravityWorld);
                double accelerationMagnitude = Math.Sqrt(
                    acc.GravityX * acc.GravityX +
                    acc.GravityY * acc.GravityY +
                    acc.GravityZ * acc.GravityZ);
                double angularSpeed = Math.Abs(SpeedAngleX) + Math.Abs(SpeedAngleY) + Math.Abs(SpeedAngleZ);
                if (Math.Abs(accelerationMagnitude - 1d) < 0.1d &&
                    angularSpeed < MAX_GRAVITY_CORRECTION_SPEED)
                {
                    Vector3 correction = Vector3.Cross(predictedGravity, measuredGravity);
                    orientation = Quaternion.Normalize(
                        orientation * Quaternion.FromRotationVector(correction * (1 - FILTER_WEIGHT)));
                }
            }

            Quaternion relativeOrientation = Quaternion.Inverse(referenceOrientation) * orientation;
            relativeOrientation.ToEulerDegrees(
                out double pitch,
                out double yaw,
                out double roll);
            PitchAngle = WrapAngle(pitch);
            YawAngle = WrapAngle(yaw);
            RollAngle = WrapAngle(roll);
            Vector3 pointing = relativeOrientation.Rotate(new Vector3(0, 0, 1));
            PointingX = pointing.X;
            PointingY = pointing.Y;
            PointingZ = pointing.Z;
            Vector3 right = relativeOrientation.Rotate(new Vector3(1, 0, 0));
            RightX = right.X;
            RightY = right.Y;
            RightZ = right.Z;
            Vector3 up = relativeOrientation.Rotate(new Vector3(0, 1, 0));
            UpX = up.X;
            UpY = up.Y;
            UpZ = up.Z;

            // Wrap to 0-360
            PitchAngle = WrapAngle(PitchAngle);
            YawAngle   = WrapAngle(YawAngle);
            RollAngle  = WrapAngle(RollAngle);
            RefreshNormalizedAngleValues();
            RefreshNormalizedPointerValues();
        }

        public void RefreshNormalizedValues()
        {
            RefreshNormalizedSpeedValues();
            RefreshNormalizedAngleValues();
        }

        private void RefreshNormalizedSpeedValues()
        {
            GyroCalibration values = EffectiveCalibration;

            SpeedX = GyroCalibration.NormalizeSpeed(SpeedAngleX, values.speedMaxX);
            SpeedY = GyroCalibration.NormalizeSpeed(SpeedAngleY, values.speedMaxY);
            SpeedZ = GyroCalibration.NormalizeSpeed(SpeedAngleZ, values.speedMaxZ);
        }

        private void RefreshNormalizedAngleValues()
        {
            GyroCalibration values = EffectiveCalibration;

            Pitch = GyroCalibration.NormalizeAngle(RelativePitch, 0, values.angleRangeX, values.angleDeadzoneX);
            Yaw = GyroCalibration.NormalizeAngle(RelativeYaw, 0, values.angleRangeY, values.angleDeadzoneY);
            Roll = GyroCalibration.NormalizeAngle(RelativeRoll, 0, values.angleRangeZ, values.angleDeadzoneZ);
        }

        private void RefreshNormalizedPointerValues()
        {
            GyroCalibration values = EffectiveCalibration;
            PointerX = NormalizePointerAngle(
                Math.Atan2(PointingX, PointingZ) * (180d / Math.PI),
                values.angleRangeY, values.angleDeadzoneY);
            PointerY = NormalizePointerAngle(
                Math.Atan2(PointingY, Math.Sqrt(PointingX * PointingX + PointingZ * PointingZ)) *
                    (180d / Math.PI),
                values.angleRangeX, values.angleDeadzoneX);
        }

        private static double NormalizePointerAngle(double angle, double range, double deadzone)
        {
            if (range <= 0) return 0;

            double magnitude = Math.Abs(angle);
            deadzone = Math.Max(0, Math.Min(range - double.Epsilon, deadzone));
            if (magnitude <= deadzone)
                return 0;

            double normalized = (magnitude - deadzone) / (range - deadzone);
            return Math.Sign(angle) * Math.Max(0, Math.Min(1, normalized));
        }

        private double WrapAngle(double angle)
        {
            angle %= 360;
            if (angle < 0) angle += 360;
            return angle;
        }

        public void Calibrate(Gyroscope calibration)
        {
            centerX = calibration.centerX;
            centerY = calibration.centerY;
            centerZ = calibration.centerZ;
            this.calibration = calibration.calibration;
            RefreshNormalizedValues();
        }

        public void SetCalibration(GyroCalibration calibration)
        {
            this.calibration = calibration;
            RefreshNormalizedValues();
        }

        public void SetFactoryGyroscopeCalibration(
            ushort fastYawZero, ushort fastRollZero, ushort fastPitchZero,
            ushort fastYawScale, ushort fastRollScale, ushort fastPitchScale,
            byte fastDegreesDiv6,
            ushort slowYawZero, ushort slowRollZero, ushort slowPitchZero,
            ushort slowYawScale, ushort slowRollScale, ushort slowPitchScale,
            byte slowDegreesDiv6)
        {
            this.fastZeroY = fastYawZero;
            this.fastZeroZ = fastRollZero;
            this.fastZeroX = fastPitchZero;
            this.fastScaleY = fastYawScale;
            this.fastScaleZ = fastRollScale;
            this.fastScaleX = fastPitchScale;
            this.fastDegreesDiv6 = fastDegreesDiv6;
            this.slowZeroY = slowYawZero;
            this.slowZeroZ = slowRollZero;
            this.slowZeroX = slowPitchZero;
            this.slowScaleY = slowYawScale;
            this.slowScaleZ = slowRollScale;
            this.slowScaleX = slowPitchScale;
            this.slowDegreesDiv6 = slowDegreesDiv6;
            hasFactoryCalibration = fastDegreesDiv6 > 0 && slowDegreesDiv6 > 0;
            RefreshNormalizedValues();
        }

        public void SetFactoryGyroscopeCalibration(GyroscopeFactoryCalibration calibration)
        {
            SetFactoryGyroscopeCalibration(
                calibration.FastYawZero, calibration.FastRollZero, calibration.FastPitchZero,
                calibration.FastYawScale, calibration.FastRollScale, calibration.FastPitchScale,
                calibration.FastDegreesDiv6,
                calibration.SlowYawZero, calibration.SlowRollZero, calibration.SlowPitchZero,
                calibration.SlowYawScale, calibration.SlowRollScale, calibration.SlowPitchScale,
                calibration.SlowDegreesDiv6);
        }

        private ushort GetFastZero(int axis)
        {
            return axis == 0 ? fastZeroX : axis == 1 ? fastZeroY : fastZeroZ;
        }

        private ushort GetFastScale(int axis)
        {
            return axis == 0 ? fastScaleX : axis == 1 ? fastScaleY : fastScaleZ;
        }

        private ushort GetSlowZero(int axis)
        {
            return axis == 0 ? slowZeroX : axis == 1 ? slowZeroY : slowZeroZ;
        }

        private ushort GetSlowScale(int axis)
        {
            return axis == 0 ? slowScaleX : axis == 1 ? slowScaleY : slowScaleZ;
        }

        public void ResetOrientationReference()
        {
            referenceOrientation = orientation;
            hasReference = true;
            hasGravityReference = false;
            PointingX = 0;
            PointingY = 0;
            PointingZ = 1;
            PointerX = 0;
            PointerY = 0;
            RightX = 1;
            RightY = 0;
            RightZ = 0;
            UpX = 0;
            UpY = 1;
            UpZ = 0;
            RefreshNormalizedAngleValues();
        }

        public void BeginRestCalibration(int sampleCount)
        {
            restCalibrationSampleCount = Math.Max(1, sampleCount);
            restCalibrationRemaining = restCalibrationSampleCount;
            restSumX = 0;
            restSumY = 0;
            restSumZ = 0;
            PitchAngle = 0;
            YawAngle = 0;
            RollAngle = 0;
            PointingX = 0;
            PointingY = 0;
            PointingZ = 1;
            PointerX = 0;
            PointerY = 0;
            RightX = 1;
            RightY = 0;
            RightZ = 0;
            UpX = 0;
            UpY = 1;
            UpZ = 0;
            orientation = Quaternion.Identity;
            referenceOrientation = Quaternion.Identity;
            ClearOrientationReference();
            SpeedAngleX = 0;
            SpeedAngleY = 0;
            SpeedAngleZ = 0;
            RefreshNormalizedValues();
        }

        public bool AccumulateRestCalibration()
        {
            if (restCalibrationRemaining <= 0)
                return false;

            restSumX += rawX;
            restSumY += rawY;
            restSumZ += rawZ;
            restCalibrationRemaining--;

            if (restCalibrationRemaining > 0)
                return false;

            centerX = (int)Math.Round(restSumX / (double)restCalibrationSampleCount);
            centerY = (int)Math.Round(restSumY / (double)restCalibrationSampleCount);
            centerZ = (int)Math.Round(restSumZ / (double)restCalibrationSampleCount);
            SpeedAngleX = 0;
            SpeedAngleY = 0;
            SpeedAngleZ = 0;
            PitchAngle = 0;
            YawAngle = 0;
            RollAngle = 0;
            PointingX = 0;
            PointingY = 0;
            PointingZ = 1;
            ClearOrientationReference();
            RefreshNormalizedValues();
            return true;
        }

        public void ClearOrientationReference()
        {
            hasReference = false;
            hasGravityReference = false;
            PointingX = 0;
            PointingY = 0;
            PointingZ = 0;
            PointerX = 0;
            PointerY = 0;
            RightX = 0;
            RightY = 0;
            RightZ = 0;
            UpX = 0;
            UpY = 0;
            UpZ = 0;
            RefreshNormalizedAngleValues();
        }

        public double RelativePitch
        {
            get
            {
                if (!hasReference) return 0;
                Quaternion relative = Quaternion.Inverse(referenceOrientation) * orientation;
                relative.ToEulerDegrees(out double pitch, out double yaw, out double roll);
                return pitch;
            }
        }

        public double RelativeYaw
        {
            get
            {
                if (!hasReference) return 0;
                Quaternion relative = Quaternion.Inverse(referenceOrientation) * orientation;
                relative.ToEulerDegrees(out double pitch, out double yaw, out double roll);
                return yaw;
            }
        }

        public double RelativeRoll
        {
            get
            {
                if (!hasReference) return 0;
                Quaternion relative = Quaternion.Inverse(referenceOrientation) * orientation;
                relative.ToEulerDegrees(out double pitch, out double yaw, out double roll);
                return roll;
            }
        }

        public bool HasOrientationReference
        {
            get { return hasReference; }
        }

        public bool RestCalibrationPending
        {
            get { return restCalibrationRemaining > 0; }
        }

        public static double CircularDelta(double angle, double reference)
        {
            double delta = angle - reference;
            while (delta > 180) delta -= 360;
            while (delta < -180) delta += 360;
            return delta;
        }

        private struct Vector3
        {
            public double X, Y, Z;

            public Vector3(double x, double y, double z)
            {
                X = x;
                Y = y;
                Z = z;
            }

            public double Length
            {
                get { return Math.Sqrt(X * X + Y * Y + Z * Z); }
            }

            public static Vector3 operator *(Vector3 value, double scalar)
            {
                return new Vector3(value.X * scalar, value.Y * scalar, value.Z * scalar);
            }

            public static Vector3 Cross(Vector3 left, Vector3 right)
            {
                return new Vector3(
                    left.Y * right.Z - left.Z * right.Y,
                    left.Z * right.X - left.X * right.Z,
                    left.X * right.Y - left.Y * right.X);
            }

            public static Vector3 Normalize(Vector3 value)
            {
                double length = value.Length;
                return length > 0 ? value * (1d / length) : new Vector3();
            }
        }

        private struct Quaternion
        {
            public double X, Y, Z, W;

            public Quaternion(double x, double y, double z, double w)
            {
                X = x;
                Y = y;
                Z = z;
                W = w;
            }

            public static Quaternion Identity
            {
                get { return new Quaternion(0, 0, 0, 1); }
            }

            public static Quaternion operator *(Quaternion left, Quaternion right)
            {
                return new Quaternion(
                    left.W * right.X + left.X * right.W + left.Y * right.Z - left.Z * right.Y,
                    left.W * right.Y - left.X * right.Z + left.Y * right.W + left.Z * right.X,
                    left.W * right.Z + left.X * right.Y - left.Y * right.X + left.Z * right.W,
                    left.W * right.W - left.X * right.X - left.Y * right.Y - left.Z * right.Z);
            }

            public static Quaternion Normalize(Quaternion value)
            {
                double length = Math.Sqrt(
                    value.X * value.X + value.Y * value.Y +
                    value.Z * value.Z + value.W * value.W);
                return length > 0
                    ? new Quaternion(value.X / length, value.Y / length, value.Z / length, value.W / length)
                    : Identity;
            }

            public static Quaternion Inverse(Quaternion value)
            {
                return new Quaternion(-value.X, -value.Y, -value.Z, value.W);
            }

            public static Quaternion FromAngularVelocity(Vector3 angularVelocity, double dt)
            {
                double angle = angularVelocity.Length * dt;
                if (angle < 1e-12)
                    return Identity;

                Vector3 axis = angularVelocity * (1d / angularVelocity.Length);
                double halfAngle = angle / 2d;
                double sine = Math.Sin(halfAngle);
                return new Quaternion(
                    axis.X * sine, axis.Y * sine, axis.Z * sine, Math.Cos(halfAngle));
            }

            public static Quaternion FromRotationVector(Vector3 rotation)
            {
                return FromAngularVelocity(rotation, 1d);
            }

            public Vector3 Rotate(Vector3 value)
            {
                Quaternion rotated = this * new Quaternion(value.X, value.Y, value.Z, 0) * Inverse(this);
                return new Vector3(rotated.X, rotated.Y, rotated.Z);
            }

            public void ToEulerDegrees(out double x, out double y, out double z)
            {
                double sinX = 2d * (W * X + Y * Z);
                double cosX = 1d - 2d * (X * X + Y * Y);
                x = Math.Atan2(sinX, cosX) * (180d / Math.PI);

                double sinY = 2d * (W * Y - Z * X);
                sinY = Math.Max(-1d, Math.Min(1d, sinY));
                y = Math.Asin(sinY) * (180d / Math.PI);

                double sinZ = 2d * (W * Z + X * Y);
                double cosZ = 1d - 2d * (Y * Y + Z * Z);
                z = Math.Atan2(sinZ, cosZ) * (180d / Math.PI);
            }
        }
    }
}
