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

        // The current calculated angle for each axis.
        public double XAngle, YAngle, ZAngle;

        private Joystick joyConversion;

        private int yawZero, rollZero, pitchZero;

        const double UNIT_PER_DEGREE = 8192 / 595d;
        const double HIGH_SPEED_MULT = 2000 / 400d;

        public void Parse(byte[] input, int offset = 0)
        {
            InputReport type = (InputReport)input[0];

            // TODO: In order to calculate the angle we need an offset form Zero values and sensitivity levels.
            yawZero = rollZero = pitchZero = 0x1F7F;

            int yawDownSpeed = input[offset] | ((input[offset + 3] & 0b11111100) << 6);
            int rollLeftSpeed = input[offset + 1] | ((input[offset + 4] & 0b11111100) << 6);
            int pitchLeftSpeed = input[offset + 2] | ((input[offset + 5] & 0b11111100) << 6);

            bool yawSlowMode = (input[offset + 3] & 0b10) != 0;
            bool rollSlowMode = (input[offset + 4] & 0b10) != 0;
            bool pitchSlowMode = (input[offset + 3] & 0b01) != 0;

            bool extensionConnnected = (input[offset + 4] & 0b01) != 0;

            YSpeed = (yawDownSpeed - yawZero) / UNIT_PER_DEGREE;
            XSpeed = (rollLeftSpeed - rollZero) / UNIT_PER_DEGREE;
            ZSpeed = (pitchLeftSpeed - pitchZero) / UNIT_PER_DEGREE;

            if (yawSlowMode) YSpeed *= HIGH_SPEED_MULT;
            if (rollSlowMode) XSpeed *= HIGH_SPEED_MULT;
            if (pitchSlowMode) ZSpeed *= HIGH_SPEED_MULT;
        }
    }
}
