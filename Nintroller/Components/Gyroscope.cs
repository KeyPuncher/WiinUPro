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
        public double MeasuredGravityX, MeasuredGravityY, MeasuredGravityZ;
        public double PredictedGravityX, PredictedGravityY, PredictedGravityZ;
        public double ReferenceGravityX, ReferenceGravityY, ReferenceGravityZ;
        public double GravityCorrectionX, GravityCorrectionY, GravityCorrectionZ;
        public bool GravityCorrectionActive;
        public bool GravityCorrectionEligible;
        public double GravityMagnitude;
        public double GravityReferenceMagnitude;
        public double GravityErrorAngle;
        public double GravityCorrectionGain;
        public int GravityStableSampleCount;
        public bool GravityStationary;
        public bool GravityCorrectionErrorValid;
        private bool hasReference;
        private bool orientationInitialized;
        private Quaternion orientation;
        private Quaternion referenceOrientation;
        private Vector3 referenceGravityWorld;

        public int centerX, centerY, centerZ;
        private GyroCalibration calibration;
        public double SpeedAngleX, SpeedAngleY, SpeedAngleZ;

        public bool slowX, slowY, slowZ;
        public bool extensionConnected;
        private int restCalibrationRemaining;
        private int restCalibrationSampleCount;
        private long restSumX, restSumY, restSumZ;
        private double restGravityX, restGravityY, restGravityZ;
        private double restGravityMagnitude;
        private Vector3 previousMeasuredGravity;
        private bool hasPreviousMeasuredGravity;
        private int gravityStableSampleCount;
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
                if (!(calibration.speedMaxX > 0 &&
                       calibration.speedMaxY > 0 &&
                       calibration.speedMaxZ > 0))
                    return GyroCalibration.Default;

                GyroCalibration values = calibration;
                if (values.gravityCorrectionStrength < 0.05 ||
                    values.gravityCorrectionStrength > 1)
                    values.gravityCorrectionStrength = GyroCalibration.Default.gravityCorrectionStrength;
                return values;
            }
        }

        private const double MIN_SAMPLE_INTERVAL = 0.0001;
        private const double MAX_SAMPLE_INTERVAL = 0.25;
        private const double MAX_GRAVITY_CORRECTION_SPEED = 15d;
        private const double GRAVITY_MAGNITUDE_TOLERANCE = 0.12d;
        private const double GRAVITY_CORRECTION_TIME_CONSTANT = 0.35d;
        private const double MAX_GRAVITY_VECTOR_DELTA = 0.08d;
        private const int REQUIRED_GRAVITY_STABLE_SAMPLES = 12;
        private const double MAX_MOVING_GRAVITY_CORRECTION_ERROR = 45d * Math.PI / 180d;
        private const double MAX_MOVING_GRAVITY_CORRECTION_SPEED = 120d;
        private const double MOVING_GRAVITY_CORRECTION_SCALE = 0.15d;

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

            EnsureOrientationInitialized();
            Vector3 angularVelocity = new Vector3(
                SpeedAngleX * (Math.PI / 180d),
                SpeedAngleY * (Math.PI / 180d),
                SpeedAngleZ * (Math.PI / 180d));
            orientation = Quaternion.Normalize(
                orientation * Quaternion.FromAngularVelocity(angularVelocity, dt));

            Vector3 worldUp = new Vector3(0, 1, 0);
            referenceGravityWorld = worldUp;
            ReferenceGravityX = worldUp.X;
            ReferenceGravityY = worldUp.Y;
            ReferenceGravityZ = worldUp.Z;

            Vector3 measuredGravity = GetMeasuredGravity(acc);
            MeasuredGravityX = measuredGravity.X;
            MeasuredGravityY = measuredGravity.Y;
            MeasuredGravityZ = measuredGravity.Z;
            GravityCorrectionActive = false;
            GravityCorrectionEligible = false;
            GravityCorrectionGain = 0;
            GravityStationary = false;
            GravityCorrectionErrorValid = false;
            GravityStableSampleCount = gravityStableSampleCount;
            GravityMagnitude = GetGravityMagnitude(acc);
            GravityCorrectionX = 0;
            GravityCorrectionY = 0;
            GravityCorrectionZ = 0;

            if (!hasReference)
            {
                if (measuredGravity.Length > 0)
                {
                    orientation = Quaternion.FromToRotation(measuredGravity, worldUp);
                    if (GravityReferenceMagnitude <= 0)
                        GravityReferenceMagnitude = 1d;
                }
                referenceOrientation = Quaternion.Identity;
                hasReference = true;
            }

            if (measuredGravity.Length > 0)
            {
                if (GravityReferenceMagnitude <= 0)
                    GravityReferenceMagnitude = 1d;

                Vector3 predictedGravity = Quaternion.Inverse(orientation).Rotate(worldUp);
                PredictedGravityX = predictedGravity.X;
                PredictedGravityY = predictedGravity.Y;
                PredictedGravityZ = predictedGravity.Z;
                double dot = Math.Max(-1d, Math.Min(1d, Vector3.Dot(predictedGravity, measuredGravity)));
                GravityErrorAngle = Math.Acos(dot);
                double angularSpeed = Math.Sqrt(
                    SpeedAngleX * SpeedAngleX +
                    SpeedAngleY * SpeedAngleY +
                    SpeedAngleZ * SpeedAngleZ);
                bool magnitudeValid = GravityReferenceMagnitude > 0 &&
                    Math.Abs(GravityMagnitude - GravityReferenceMagnitude) <=
                    Math.Max(0.08d, GravityReferenceMagnitude * GRAVITY_MAGNITUDE_TOLERANCE);
                double gravityVectorDelta = hasPreviousMeasuredGravity
                    ? (measuredGravity - previousMeasuredGravity).Length
                    : 0;
                bool sampleStable = gravityVectorDelta <= MAX_GRAVITY_VECTOR_DELTA &&
                    magnitudeValid &&
                    angularSpeed < MAX_GRAVITY_CORRECTION_SPEED;
                gravityStableSampleCount = sampleStable
                    ? Math.Min(REQUIRED_GRAVITY_STABLE_SAMPLES, gravityStableSampleCount + 1)
                    : 0;
                GravityStableSampleCount = gravityStableSampleCount;
                GravityStationary = gravityStableSampleCount >= REQUIRED_GRAVITY_STABLE_SAMPLES;
                GravityCorrectionErrorValid = GravityStationary ||
                    GravityErrorAngle <= MAX_MOVING_GRAVITY_CORRECTION_ERROR;
                bool movingCorrectionEligible = magnitudeValid &&
                    GravityErrorAngle <= MAX_MOVING_GRAVITY_CORRECTION_ERROR &&
                    angularSpeed <= MAX_MOVING_GRAVITY_CORRECTION_SPEED;
                GravityCorrectionEligible = GravityStationary || movingCorrectionEligible;
                previousMeasuredGravity = measuredGravity;
                hasPreviousMeasuredGravity = true;
                if (GravityCorrectionEligible && GravityErrorAngle > 1e-6)
                {
                    Vector3 correctionAxis = Vector3.Cross(measuredGravity, predictedGravity);
                    if (correctionAxis.Length < 1e-6)
                    {
                        correctionAxis = Vector3.Cross(predictedGravity, new Vector3(1, 0, 0));
                        if (correctionAxis.Length < 1e-6)
                            correctionAxis = Vector3.Cross(predictedGravity, new Vector3(0, 0, 1));
                    }

                    Vector3 correction = Vector3.Normalize(correctionAxis) * GravityErrorAngle;
                    GravityCorrectionX = correction.X;
                    GravityCorrectionY = correction.Y;
                    GravityCorrectionZ = correction.Z;
                    GravityCorrectionActive = true;
                    GyroCalibration values = EffectiveCalibration;
                    GravityCorrectionGain = Math.Max(0.05d, Math.Min(1d, values.gravityCorrectionStrength)) *
                        (1d - Math.Exp(-dt / GRAVITY_CORRECTION_TIME_CONSTANT)) *
                        (GravityStationary ? 1d : MOVING_GRAVITY_CORRECTION_SCALE);
                    orientation = Quaternion.Normalize(
                        orientation * Quaternion.FromRotationVector(correction * GravityCorrectionGain));
                }
            }

            UpdateOrientationOutputs();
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
            EnsureOrientationInitialized();
            referenceOrientation = ExtractYawOnlyReference(orientation);
            referenceGravityWorld = new Vector3(0, 1, 0);
            ReferenceGravityX = referenceGravityWorld.X;
            ReferenceGravityY = referenceGravityWorld.Y;
            ReferenceGravityZ = referenceGravityWorld.Z;
            hasReference = true;
            if (GravityReferenceMagnitude <= 0)
                GravityReferenceMagnitude = 1d;
            UpdateOrientationOutputs();
        }

        public void ResetOrientationReference(Accelerometer acc)
        {
            EnsureOrientationInitialized();
            Vector3 measuredGravity = GetMeasuredGravity(acc);
            Vector3 worldUp = new Vector3(0, 1, 0);
            referenceGravityWorld = worldUp;
            ReferenceGravityX = worldUp.X;
            ReferenceGravityY = worldUp.Y;
            ReferenceGravityZ = worldUp.Z;

            if (!hasReference && measuredGravity.Length > 0)
            {
                orientation = Quaternion.FromToRotation(measuredGravity, worldUp);
                referenceOrientation = Quaternion.Identity;
            }
            else
            {
                referenceOrientation = ExtractYawOnlyReference(orientation);
            }

            if (GravityReferenceMagnitude <= 0)
            {
                double mag = GetGravityMagnitude(acc);
                GravityReferenceMagnitude = (mag > 0.7d && mag < 1.3d) ? mag : 1d;
            }

            hasReference = true;
            UpdateOrientationOutputs();
        }

        private void UpdateOrientationOutputs()
        {
            Quaternion relativeOrientation = hasReference
                ? Quaternion.Inverse(referenceOrientation) * orientation
                : orientation;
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
            RefreshNormalizedAngleValues();
            RefreshNormalizedPointerValues();
        }

        private static Quaternion ExtractYawOnlyReference(Quaternion q)
        {
            Vector3 forward = q.Rotate(new Vector3(0, 0, 1));
            double horizLenSq = forward.X * forward.X + forward.Z * forward.Z;
            double yawRad;
            if (horizLenSq > 1e-6)
            {
                yawRad = Math.Atan2(forward.X, forward.Z);
            }
            else
            {
                Vector3 right = q.Rotate(new Vector3(1, 0, 0));
                yawRad = Math.Atan2(-right.Z, right.X);
            }

            return Quaternion.FromAngularVelocity(new Vector3(0, 1, 0), yawRad);
        }

        public void BeginRestCalibration(int sampleCount)
        {
            restCalibrationSampleCount = Math.Max(1, sampleCount);
            restCalibrationRemaining = restCalibrationSampleCount;
            restSumX = 0;
            restSumY = 0;
            restSumZ = 0;
            restGravityX = 0;
            restGravityY = 0;
            restGravityZ = 0;
            restGravityMagnitude = 0;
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

        public bool AccumulateRestCalibration(Accelerometer acc)
        {
            if (restCalibrationRemaining <= 0)
                return false;

            restSumX += rawX;
            restSumY += rawY;
            restSumZ += rawZ;
            Vector3 measuredGravity = GetMeasuredGravity(acc);
            restGravityX += measuredGravity.X;
            restGravityY += measuredGravity.Y;
            restGravityZ += measuredGravity.Z;
            restGravityMagnitude += GetGravityMagnitude(acc);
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
            Vector3 neutralGravity = Vector3.Normalize(new Vector3(
                restGravityX / restCalibrationSampleCount,
                restGravityY / restCalibrationSampleCount,
                restGravityZ / restCalibrationSampleCount));
            ClearOrientationReference();
            Vector3 worldUp = new Vector3(0, 1, 0);
            referenceGravityWorld = worldUp;
            ReferenceGravityX = worldUp.X;
            ReferenceGravityY = worldUp.Y;
            ReferenceGravityZ = worldUp.Z;

            double avgMagnitude = restGravityMagnitude / restCalibrationSampleCount;
            GravityReferenceMagnitude = (avgMagnitude > 0.7d && avgMagnitude < 1.3d) ? avgMagnitude : 1d;

            orientation = neutralGravity.Length > 0
                ? Quaternion.FromToRotation(neutralGravity, worldUp)
                : Quaternion.Identity;
            orientationInitialized = true;
            referenceOrientation = Quaternion.Identity;
            hasReference = true;
            UpdateOrientationOutputs();
            RefreshNormalizedValues();
            return true;
        }

        public void ClearOrientationReference()
        {
            hasReference = false;
            MeasuredGravityX = 0;
            MeasuredGravityY = 0;
            MeasuredGravityZ = 0;
            PredictedGravityX = 0;
            PredictedGravityY = 0;
            PredictedGravityZ = 0;
            ReferenceGravityX = 0;
            ReferenceGravityY = 0;
            ReferenceGravityZ = 0;
            GravityCorrectionX = 0;
            GravityCorrectionY = 0;
            GravityCorrectionZ = 0;
            GravityCorrectionActive = false;
            GravityCorrectionEligible = false;
            GravityMagnitude = 0;
            GravityReferenceMagnitude = 0;
            GravityErrorAngle = 0;
            GravityCorrectionGain = 0;
            GravityStableSampleCount = 0;
            GravityStationary = false;
            GravityCorrectionErrorValid = false;
            gravityStableSampleCount = 0;
            hasPreviousMeasuredGravity = false;
            previousMeasuredGravity = new Vector3();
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

        private static Vector3 GetMeasuredGravity(Accelerometer acc)
        {
            return Vector3.Normalize(new Vector3(
                -acc.GravityX, acc.GravityZ, -acc.GravityY));
        }

        private void EnsureOrientationInitialized()
        {
            if (!orientationInitialized)
            {
                orientation = Quaternion.Identity;
                orientationInitialized = true;
            }
        }

        private static double GetGravityMagnitude(Accelerometer acc)
        {
            return Math.Sqrt(
                acc.GravityX * acc.GravityX +
                acc.GravityY * acc.GravityY +
                acc.GravityZ * acc.GravityZ);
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

            public static Vector3 operator -(Vector3 left, Vector3 right)
            {
                return new Vector3(left.X - right.X, left.Y - right.Y, left.Z - right.Z);
            }

            public static Vector3 Cross(Vector3 left, Vector3 right)
            {
                return new Vector3(
                    left.Y * right.Z - left.Z * right.Y,
                    left.Z * right.X - left.X * right.Z,
                    left.X * right.Y - left.Y * right.X);
            }

            public static double Dot(Vector3 left, Vector3 right)
            {
                return left.X * right.X + left.Y * right.Y + left.Z * right.Z;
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

            public static Quaternion FromToRotation(Vector3 from, Vector3 to)
            {
                Vector3 f = Vector3.Normalize(from);
                Vector3 t = Vector3.Normalize(to);
                if (f.Length == 0 || t.Length == 0)
                    return Identity;

                double dot = Math.Max(-1d, Math.Min(1d, Vector3.Dot(f, t)));
                if (dot > 0.999999d)
                    return Identity;

                if (dot < -0.999999d)
                {
                    Vector3 ortho = Vector3.Cross(new Vector3(1, 0, 0), f);
                    if (ortho.Length < 1e-6)
                        ortho = Vector3.Cross(new Vector3(0, 0, 1), f);
                    ortho = Vector3.Normalize(ortho);
                    return new Quaternion(ortho.X, ortho.Y, ortho.Z, 0);
                }

                Vector3 axis = Vector3.Cross(f, t);
                double s = Math.Sqrt((1d + dot) * 2d);
                double invS = 1d / s;
                return Normalize(new Quaternion(
                    axis.X * invS, axis.Y * invS, axis.Z * invS, s * 0.5d));
            }

            public Vector3 Rotate(Vector3 value)
            {
                Quaternion rotated = this * new Quaternion(value.X, value.Y, value.Z, 0) * Inverse(this);
                return new Vector3(rotated.X, rotated.Y, rotated.Z);
            }

            public void ToEulerDegrees(out double pitch, out double yaw, out double roll)
            {
                double sinPitch = Math.Max(-1d, Math.Min(1d, 2d * (Y * Z - W * X)));
                double pitchRad = Math.Asin(sinPitch);
                double yawRad;
                double rollRad;

                if (Math.Abs(sinPitch) > 0.9999d)
                {
                    yawRad = Math.Atan2(-2d * (X * Z - W * Y), 1d - 2d * (Y * Y + Z * Z));
                    rollRad = 0d;
                }
                else
                {
                    yawRad = Math.Atan2(2d * (X * Z + W * Y), 1d - 2d * (X * X + Y * Y));
                    rollRad = -Math.Atan2(2d * (X * Y + W * Z), 1d - 2d * (X * X + Z * Z));
                }

                const double radToDeg = 180d / Math.PI;
                pitch = pitchRad * radToDeg;
                yaw = yawRad * radToDeg;
                roll = rollRad * radToDeg;
            }
        }
    }
}
