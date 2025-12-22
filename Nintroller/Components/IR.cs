namespace NintrollerLib
{
    /// <summary>
    /// Individual IR sensor point.
    /// </summary>
    public struct IRPoint
    {
        /// <summary></summary>
        public int rawX, rawY, size;
        //public float x, y;
        /// <summary>
        /// If this point is visible or not
        /// </summary>
        public bool visible;
    }

    /// <summary>
    /// Collection of IR sensor data.
    /// IR resolution is 1024x768
    /// </summary>
    public struct IR : INintrollerParsable, INintrollerNormalizable
    {
        /// <summary>
        /// Individual IR Point
        /// </summary>
        public IRPoint point1, point2, point3, point4;
        /// <summary>
        /// Calculated rotation angle
        /// </summary>
        //public float rotation;
        /// <summary>
        /// Distance between points 1 and 2
        /// </summary>
        //spublic float distance;
        /// <summary>
        /// Normalized pointer position
        /// </summary>
        public float X, Y;
        /// <summary>
        /// Normalized pointer position without deadzone consideration.
        /// </summary>
        public float X_NoDeadzone, Y_NoDeadzone;
        /// <summary>
        /// Area in which normalization returns 0
        /// </summary>
        public INintrollerBounds deadArea;
        /// <summary>
        /// Area in which everything outside of it is "out of bounds" resulting in max value.
        /// </summary>
        public int leftBounds, rightBounds, topBounds, bottomBounds;
        /// <summary>
        /// How the values should be set when no points are visible.
        /// </summary>
        public IRCamOffscreenBehavior offscreenBehavior;
        /// <summary>
        /// How many points need to be visible to produce output.
        /// </summary>
        public IRCamMinimumVisiblePoints minimumVisiblePoints;

        public void Parse(byte[] input, int offset = 0)
        {
            Parse(input, offset, offset == 3);
        }

        /// <summary>
        /// Parse IR sensor data
        /// </summary>
        /// <param name="input"></param>
        /// <param name="offset"></param>
        /// <param name="basic"></param>
        public void Parse(byte[] input, int offset, bool basic)
        {
            point1.rawX = input[offset] | ((input[offset + 2] & 0b_0011_0000) << 4);
            point1.rawY = input[offset + 1] | ((input[offset + 2] & 0b_1100_0000) << 2);

            if (basic)
            {
                // Basic Mode
                point2.rawX = input[offset + 3] | ((input[offset + 2] & 0b_0000_0011) << 8);
                point2.rawY = input[offset + 4] | ((input[offset + 2] & 0b_0000_1100) << 6);
                point3.rawX = input[offset + 5] | ((input[offset + 7] & 0b_0011_0000) << 4);
                point3.rawY = input[offset + 6] | ((input[offset + 7] & 0b_1100_0000) << 2);
                point4.rawX = input[offset + 8] | ((input[offset + 7] & 0b_0000_0011) << 8);
                point4.rawY = input[offset + 9] | ((input[offset + 7] & 0b_0000_1100) << 6);

                point1.size = 0x00;
                point2.size = 0x00;
                point3.size = 0x00;
                point4.size = 0x00;

                point1.visible = !(input[offset] == 0xFF && input[offset + 1] == 0xFF);
                point2.visible = !(input[offset + 3] == 0xFF && input[offset + 4] == 0xFF);
                point3.visible = !(input[offset + 5] == 0xFF && input[offset + 6] == 0xFF);
                point4.visible = !(input[offset + 8] == 0xFF && input[offset + 9] == 0xFF);
            }
            else
            {
                // Extended Mode
                point2.rawX = input[offset + 3] | ((input[offset + 5] & 0b_0011_0000) << 4);
                point2.rawY = input[offset + 4] | ((input[offset + 5] & 0b_1100_0000) << 2);
                point3.rawX = input[offset + 6] | ((input[offset + 8] & 0b_0011_0000) << 4);
                point3.rawY = input[offset + 7] | ((input[offset + 8] & 0b_1100_0000) << 2);
                point4.rawX = input[offset + 9] | ((input[offset + 11] & 0b_0011_0000) << 4);
                point4.rawY = input[offset + 10] | ((input[offset + 11] & 0b_1100_0000) << 2);

                point1.size = input[offset + 2] & 0x0F;
                point2.size = input[offset + 5] & 0x0F;
                point3.size = input[offset + 8] & 0x0F;
                point4.size = input[offset + 11] & 0x0F;

                point1.visible = !(input[offset] == 0xFF && input[offset + 1] == 0xFF);
                point2.visible = !(input[offset + 3] == 0xFF && input[offset + 4] == 0xFF);
                point3.visible = !(input[offset + 6] == 0xFF && input[offset + 7] == 0xFF);
                point4.visible = !(input[offset + 9] == 0xFF && input[offset + 10] == 0xFF);
            }
        }

        /// <summary>
        /// Calculates (X,Y) point, rotation, and distance
        /// </summary>
        public void Normalize()
        {
            int visiblePoints = point1.visible ? 1 : 0;
            if (point2.visible) visiblePoints += 1;
            // TODO: work with more points

            var viz = minimumVisiblePoints;
            if (viz == IRCamMinimumVisiblePoints.Default)
            {
                viz = IRCamMinimumVisiblePoints.Two;
            }

            if (viz == IRCamMinimumVisiblePoints.One && visiblePoints < 1)
            {
                SetFallback();
                return;
            }

            if (viz == IRCamMinimumVisiblePoints.Two && visiblePoints < 2)
            {
                SetFallback();
                return;
            }

            IRPoint midPoint = new IRPoint();

            if (point1.visible && point2.visible)
            {
                midPoint.rawX = point1.rawX + (point2.rawX - point1.rawX) / 2;
                midPoint.rawY = point1.rawY + (point2.rawY - point1.rawY) / 2;
                midPoint.visible = true;
            }
            else if (point1.visible)
            {
                midPoint = point1;
            }
            else if (point2.visible)
            {
                midPoint = point2;
            }

            if (midPoint.visible)
            {
                if (midPoint.rawX < leftBounds)
                {
                    X_NoDeadzone = 1f;
                }
                else if (midPoint.rawX > rightBounds)
                {
                    X_NoDeadzone = -1f;
                }
                else
                {
                    float size = rightBounds - leftBounds;
                    if (size != 0)
                        X_NoDeadzone = 1f - ((midPoint.rawX - leftBounds) / size * 2f);
                }

                if (midPoint.rawY < topBounds)
                {
                    Y_NoDeadzone = 1f;
                }
                else if (midPoint.rawY > bottomBounds)
                {
                    Y_NoDeadzone = -1f;
                }
                else
                {
                    float size = bottomBounds - topBounds;
                    if (size != 0)
                        Y_NoDeadzone = 1f - ((midPoint.rawY - topBounds) / size * 2f);
                }

                if (deadArea != null && deadArea.InBounds(midPoint.rawX, midPoint.rawY))
                {
                    X = 0;
                    Y = 0;
                }
                else //if (deadArea is SquareBoundry square)
                {
                    X = X_NoDeadzone;
                    Y = Y_NoDeadzone;
                }
            }
            else
            {
                SetFallback();
            }
        }

        private void SetFallback()
        {
            if (offscreenBehavior == IRCamOffscreenBehavior.ReturnToCenter)
            {
                X = 0;
                Y = 0;
                X_NoDeadzone = 0;
                Y_NoDeadzone = 0;
            }
        }

        /// <summary>
        /// Creates a readable string of the IR normalized oint.
        /// </summary>
        /// <returns>String representing IR Point</returns>
        public override string ToString()
        {
            return string.Format("X:{0} Y:{1}", X, Y);
        }
    }
}
