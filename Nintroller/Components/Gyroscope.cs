using System;

namespace NintrollerLib
{
    /// <summary>
    /// Class to hold Gyroscopic data.
    /// </summary>
    public struct Gyroscope : INintrollerParsable
    {
        public int rawX, rawY, rawZ;

        // Degrees per second on each axis
        public double XSpeed, YSpeed, ZSpeed;

        // Absolute orientation in degrees (0-360)
        public double Pitch, Yaw, Roll;

        public int centerX, centerY, centerZ;

        public bool slowX, slowY, slowZ;
        public bool extensionConnected;

        // Complementary filter weight: higher trusts gyro more, lower trusts accelerometer more
        private const double FILTER_WEIGHT = 0.98;
        private const double MIN_SAMPLE_INTERVAL = 0.0001;
        private const double MAX_SAMPLE_INTERVAL = 0.25;

        const double UNIT_PER_DEGREE = 8192 / 595d;
        const double HIGH_SPEED_MULT = 2000 / 440d;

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

            XSpeed = NormalizeSpeed(rawX, centerX, slowX);
            YSpeed = NormalizeSpeed(rawY, centerY, slowY);
            ZSpeed = NormalizeSpeed(rawZ, centerZ, slowZ);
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
                XSpeed = 0;
                YSpeed = 0;
                ZSpeed = 0;
                return;
            }

            // Integrate angular velocity into absolute angle
            Pitch += XSpeed * dt;
            Yaw   += YSpeed * dt;
            Roll  += ZSpeed * dt;

            // Complementary filter: blend gyro with accelerometer for pitch/roll (yaw can't be gravity-corrected)
            if (acc.X != 0 || acc.Y != 0 || acc.Z != 0)
            {
                // Derive pitch/roll from accelerometer gravity vector
                double accPitch = Math.Atan2(acc.Y, acc.Z) * (180.0 / Math.PI);
                double accRoll = Math.Atan2(-acc.X, Math.Sqrt(acc.Y * acc.Y + acc.Z * acc.Z)) * (180.0 / Math.PI);

                Pitch = FILTER_WEIGHT * Pitch + (1 - FILTER_WEIGHT) * accPitch;
                Roll = FILTER_WEIGHT * Roll + (1 - FILTER_WEIGHT) * accRoll;
            }

            // Wrap to 0-360
            Pitch = WrapAngle(Pitch);
            Yaw   = WrapAngle(Yaw);
            Roll  = WrapAngle(Roll);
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
        }
    }
}
