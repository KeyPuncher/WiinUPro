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
        private double referencePitch, referenceYaw, referenceRoll;
        private bool hasReference;
        private double referenceAccPitch, referenceAccRoll;
        private bool hasAccelerometerReference;

        public int centerX, centerY, centerZ;
        private GyroCalibration calibration;
        public double SpeedAngleX, SpeedAngleY, SpeedAngleZ;

        public bool slowX, slowY, slowZ;
        public bool extensionConnected;
        private int restCalibrationRemaining;
        private int restCalibrationSampleCount;
        private long restSumX, restSumY, restSumZ;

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

            SpeedAngleX = PITCH_SIGN * NormalizeSpeed(rawX, centerX, slowX);
            SpeedAngleY = NormalizeSpeed(rawY, centerY, slowY);
            SpeedAngleZ = ROLL_SIGN * NormalizeSpeed(rawZ, centerZ, slowZ);
            RefreshNormalizedSpeedValues();
        }

        private double NormalizeSpeed(int raw, int center, bool slowMode)
        {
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

            // Integrate angular velocity into absolute angle
            PitchAngle += SpeedAngleX * dt;
            YawAngle   += SpeedAngleY * dt;
            RollAngle  += SpeedAngleZ * dt;

            if (!hasReference)
            {
                referencePitch = PitchAngle;
                referenceYaw = YawAngle;
                referenceRoll = RollAngle;
                hasReference = true;
            }

            if (acc.X != 0 || acc.Y != 0 || acc.Z != 0)
            {
                double accPitch = PITCH_SIGN * Math.Atan2(acc.Y, acc.Z) * (180.0 / Math.PI);
                if (!hasAccelerometerReference)
                {
                    referenceAccPitch = accPitch;
                    hasAccelerometerReference = true;
                }

                double accelerationMagnitude = Math.Sqrt(acc.X * acc.X + acc.Y * acc.Y + acc.Z * acc.Z);
                double angularSpeed = Math.Abs(SpeedAngleX) + Math.Abs(SpeedAngleY) + Math.Abs(SpeedAngleZ);
                if (Math.Abs(accelerationMagnitude - 1d) < 0.15d && angularSpeed < 35d)
                {
                    double relativeAccPitch = CircularDelta(accPitch, referenceAccPitch);
                    PitchAngle += (1 - FILTER_WEIGHT) * CircularDelta(relativeAccPitch, PitchAngle);
                }
            }

            // Wrap to 0-360
            PitchAngle = WrapAngle(PitchAngle);
            YawAngle   = WrapAngle(YawAngle);
            RollAngle  = WrapAngle(RollAngle);
            RefreshNormalizedAngleValues();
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

        public void ResetOrientationReference()
        {
            referencePitch = PitchAngle;
            referenceYaw = YawAngle;
            referenceRoll = RollAngle;
            hasReference = true;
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
            ClearOrientationReference();
            RefreshNormalizedValues();
            return true;
        }

        public void ClearOrientationReference()
        {
            hasReference = false;
            hasAccelerometerReference = false;
            RefreshNormalizedAngleValues();
        }

        public double RelativePitch
        {
            get { return hasReference ? CircularDelta(PitchAngle, referencePitch) : 0; }
        }

        public double RelativeYaw
        {
            get { return hasReference ? CircularDelta(YawAngle, referenceYaw) : 0; }
        }

        public double RelativeRoll
        {
            get { return hasReference ? CircularDelta(RollAngle, referenceRoll) : 0; }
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
    }
}
