namespace NintrollerLib
{
    /// <summary>
    /// Standard buttons included on a Wii Remote
    /// </summary>
    public struct CoreButtons : INintrollerParsable
    {
        /// <summary></summary>
        public bool A, B;
        /// <summary></summary>
        public bool One, Two;
        /// <summary></summary>
        public bool Up, Down, Left, Right;
        /// <summary></summary>
        public bool Plus, Minus, Home;

        /// <summary>
        /// Start is the same as Plus
        /// </summary>
        public bool Start
        {
            get { return Plus; }
            set { Plus = value; }
        }

        /// <summary>
        /// Select is the same as Minus
        /// </summary>
        public bool Select
        {
            get { return Minus; }
            set { Minus = value; }
        }

        /// <summary>
        /// Parses core buttons based on 2 bytes from the input data.
        /// </summary>
        /// <param name="input">Byte array of controller data.</param>
        /// <param name="offset">Starting index of Core Button bytes.</param>
        public void Parse(byte[] input, int offset = 0)
        {
            InputReport type = (InputReport)input[0];

            if (type != InputReport.ExtOnly)
            {
                A = (input[offset + 1] & 0x08) != 0;
                B = (input[offset + 1] & 0x04) != 0;
                One = (input[offset + 1] & 0x02) != 0;
                Two = (input[offset + 1] & 0x01) != 0;
                Home = (input[offset + 1] & 0x80) != 0;
                Minus = (input[offset + 1] & 0x10) != 0;
                Plus = (input[offset + 0] & 0x10) != 0;
                Up = (input[offset + 0] & 0x08) != 0;
                Down = (input[offset + 0] & 0x04) != 0;
                Right = (input[offset + 0] & 0x02) != 0;
                Left = (input[offset + 0] & 0x01) != 0;
            }
        }
    }
}
