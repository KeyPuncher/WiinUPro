using System;

namespace NintrollerLib
{
    /// <summary>
    /// Class representing joystick data
    /// </summary>
    public struct Joystick : INintrollerNormalizable
    {
        /// <summary>
        /// Raw value
        /// </summary>
        public int rawX, rawY;
        /// <summary>
        /// Normalized value
        /// </summary>
        public float X, Y;

        // calibration values
        /// <summary>Middle / Neutral position.</summary>
        public int centerX, centerY;
        /// <summary>Minimum position (registers as -1 when normalized)</summary>
        public int minX, minY;
        /// <summary>Maximum position (registers as +1 when normalized)</summary>
        public int maxX, maxY;
        /// <summary>Magnitude where positions should be ignored when within.</summary>
        public int deadX, deadY;
        /// <summary>Asymetrical positions should be ignored when within.</summary>
        public int deadXp, deadXn, deadYp, deadYn;
        /// <summary>Minimum normalized output amount</summary>
        public float antiDeadzone;

        /// <summary>
        /// Copy calibration values from another Joystick object
        /// </summary>
        /// <param name="calibration">Joystick data to copy from</param>
        public void Calibrate(Joystick calibration)
        {
            centerX = calibration.centerX;
            centerY = calibration.centerY;

            minX = calibration.minX;
            minY = calibration.minY;

            maxX = calibration.maxX;
            maxY = calibration.maxY;

            if (calibration.deadXp == 0 && calibration.deadXn == 0)
            {
                deadX = calibration.deadX;
                deadXp = deadX;
                deadXn = -deadXp;
            }
            else
            {
                deadXp = calibration.deadXp;
                deadXn = calibration.deadXn;
                deadX = deadXp;
            }

            if (calibration.deadYp == 0 && calibration.deadYn == 0)
            {
                deadY = calibration.deadY;
                deadYp = deadY;
                deadYn = -deadY;
            }
            else
            {
                deadYp = calibration.deadYp;
                deadYn = calibration.deadYn;
                deadY = deadYp;
            }

            antiDeadzone = calibration.antiDeadzone;
        }

        /// <summary>
        /// Normalizes raw values to calculate X and Y
        /// </summary>
        public void Normalize()
        {
            // This is a square deadzone
            if ((rawX - centerX < deadXp && rawX - centerX > deadXn) && (rawY - centerY < deadYp && rawY - centerY > deadYn))
            {
                X = 0;
                Y = 0;
                return;
            }

            X = Nintroller.Normalize(rawX, minX, centerX, maxX, deadXp, deadXn);
            Y = Nintroller.Normalize(rawY, minY, centerY, maxY, deadYp, deadYn);

            if (antiDeadzone != 0)
            {
                if (X != 0)
                    X = X * (1f - antiDeadzone) + antiDeadzone * Math.Sign(X);

                if (Y != 0)
                    Y = Y * (1f - antiDeadzone) + antiDeadzone * Math.Sign(Y);
            }
        }

        /// <summary>
        /// Creates a readable string value representing X and Y
        /// </summary>
        /// <returns>String of X and Y Axes</returns>
        public override string ToString()
        {
            return string.Format("X:{0} Y:{1}", X, Y);
        }
    }
}
