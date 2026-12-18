using System;

namespace NintrollerLib
{
    /// <summary>
    /// Class to hold Accerlerometer data.
    /// </summary>
    public struct Accelerometer : INintrollerParsable, INintrollerNormalizable
    {
        /// <summary>
        /// Raw Value
        /// </summary>
        public int rawX, rawY, rawZ;
        /// <summary>
        /// Normalized Value
        /// </summary>
        public float X, Y, Z;

        // calibration values
        /// <summary>Middle / Neutral position.</summary>
        public int centerX, centerY, centerZ;
        /// <summary>Minimum position (registers as -1 when normalized)</summary>
        public int minX, minY, minZ;
        /// <summary>Maximum position (registers as +1 when normalized)</summary>
        public int maxX, maxY, maxZ;
        /// <summary>Magnitude where positions should be ignored when within.</summary>
        public int deadX, deadY, deadZ;
        private int factoryCenterX, factoryCenterY, factoryCenterZ;
        private int factoryOneGX, factoryOneGY, factoryOneGZ;

        /// <summary>
        /// Parses 3 byte accelerometer raw data.
        /// </summary>
        /// <param name="input"></param>
        /// <param name="offset"></param>
        public void Parse(byte[] input, int offset = 0)
        {
            rawX = input[offset + 0];
            rawY = input[offset + 1];
            rawZ = input[offset + 2];
        }

        /// <summary>
        /// Copy calibration members from provided Accelerometer structure.
        /// </summary>
        /// <param name="calibration"></param>
        public void Calibrate(Accelerometer calibration)
        {
            centerX = calibration.centerX;
            centerY = calibration.centerY;
            centerZ = calibration.centerZ;

            minX = calibration.minX;
            minY = calibration.minY;
            minZ = calibration.minZ;

            maxX = calibration.maxX;
            maxY = calibration.maxY;
            maxZ = calibration.maxZ;

            deadX = calibration.deadX;
            deadY = calibration.deadY;
            deadZ = calibration.deadZ;

            CopyFactoryCalibration(calibration);
        }

        public void CopyFactoryCalibration(Accelerometer calibration)
        {
            if (calibration.factoryOneGX == 0 &&
                calibration.factoryOneGY == 0 &&
                calibration.factoryOneGZ == 0)
                return;

            factoryCenterX = calibration.factoryCenterX;
            factoryCenterY = calibration.factoryCenterY;
            factoryCenterZ = calibration.factoryCenterZ;
            factoryOneGX = calibration.factoryOneGX;
            factoryOneGY = calibration.factoryOneGY;
            factoryOneGZ = calibration.factoryOneGZ;
        }

        /// <summary>
        /// Calculates the normalized values.
        /// </summary>
        public void Normalize()
        {
            // Cubic deadzone
            if (Math.Abs(rawX) < deadX && Math.Abs(rawY) < deadY && Math.Abs(rawZ) < deadZ)
            {
                X = 0;
                Y = 0;
                Z = 0;
                return;
            }

            X = Nintroller.Normalize(rawX, minX, centerX, maxX, deadX);
            Y = Nintroller.Normalize(rawY, minY, centerY, maxY, deadY);
            Z = Nintroller.Normalize(rawZ, minZ, centerZ, maxZ, deadZ);
        }

        public double GravityX
        {
            get { return NormalizeGravityAxis(rawX, factoryCenterX, factoryOneGX); }
        }

        public double GravityY
        {
            get { return NormalizeGravityAxis(rawY, factoryCenterY, factoryOneGY); }
        }

        public double GravityZ
        {
            get { return NormalizeGravityAxis(rawZ, factoryCenterZ, factoryOneGZ); }
        }

        public void SetFactoryAccelerometerCalibration(int x0, int y0, int z0, int xg, int yg, int zg)
        {
            factoryCenterX = x0;
            factoryCenterY = y0;
            factoryCenterZ = z0;
            factoryOneGX = xg;
            factoryOneGY = yg;
            factoryOneGZ = zg;
        }

        public void SetFactoryAccelerometerCalibration(AccelerometerFactoryCalibration calibration)
        {
            SetFactoryAccelerometerCalibration(
                calibration.CenterX, calibration.CenterY, calibration.CenterZ,
                calibration.OneGX, calibration.OneGY, calibration.OneGZ);
        }

        private static double NormalizeGravityAxis(int raw, int center, int oneG)
        {
            if (oneG == 0)
            {
                center = 127;
                oneG = 159;
            }

            if (oneG == center)
                return 0;

            double range = oneG - center;
            if (range == 0)
                return 0;

            return (raw - center) / range;
        }

        /// <summary>
        /// Converts normalized values to displayable string.
        /// </summary>
        /// <returns>String values of X, Y, Z</returns>
        public override string ToString()
        {
            return string.Format("X:{0} Y:{1} Z{2}", X, Y, Z);
        }
    }
}
