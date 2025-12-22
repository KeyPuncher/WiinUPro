namespace NintrollerLib
{
    /// <summary>
    /// Class to represent Trigger input
    /// </summary>
    public struct Trigger : INintrollerParsable, INintrollerNormalizable
    {
        /// <summary>
        /// Raw input value
        /// </summary>
        public short rawValue;
        /// <summary>
        /// Normalized input value
        /// </summary>
        public float value;
        /// <summary>
        /// Fully pressed
        /// </summary>
        public bool full;

        /// <summary>
        /// Calibration
        /// </summary>
        public int min, max;

        /// <summary>
        /// Parses trigger data
        /// </summary>
        /// <param name="input"></param>
        /// <param name="offset"></param>
        public void Parse(byte[] input, int offset = 0)
        {
            Parse(input, offset, false);
        }

        // TODO: Check if we shoud be using rawValue here, & set full
        public void Parse(byte[] input, int offset, bool isLeft)
        {
            if (isLeft)
            {
                value = (byte)(((input[offset] & 0x60) >> 2) | (input[offset + 1] >> 5));
            }
            else
            {
                value = (byte)(input[offset] & 0x1F);
            }
        }

        /// <summary>
        /// Copy calibration members from another Trigger object
        /// </summary>
        /// <param name="calibration">Calibration data to copy</param>
        public void Calibrate(Trigger calibration)
        {
            min = calibration.min;
            max = calibration.max;
        }

        /// <summary>
        /// Normalize value
        /// </summary>
        public void Normalize()
        {
            if (rawValue < min)
            {
                value = 0f;
            }
            else
            {
                value = (float)(rawValue - min) / (float)(max == 0 ? 31 : max - min);
            }
        }
    }
}
