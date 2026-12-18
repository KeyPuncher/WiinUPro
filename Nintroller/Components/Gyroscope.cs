using System;
using System.Collections.Generic;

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
        public GyroPosture CurrentPosture { get; private set; }
        public GyroFlickDirection ActiveFlick { get; private set; }
        public GyroPosture ActiveFlickPosture { get; private set; }
        public GyroFlickDirection LastTriggeredFlick { get; private set; }
        public GyroPosture LastTriggeredFlickPosture { get; private set; }
        public int ActiveGestureIndex { get; private set; }
        public int LastTriggeredGestureIndex { get; private set; }
        public double LastGestureScore { get; private set; }
        public int GestureClutchMask { get; set; }
        public double WorldYawRightSpeed { get; private set; }
        public double WorldPitchUpSpeed { get; private set; }
        private bool hasReference;
        private bool hasManualReset;
        private bool orientationInitialized;
        private Quaternion orientation;
        private Quaternion referenceOrientation;
        private Vector3 referenceGravityWorld;

        public int centerX, centerY, centerZ;
        private double zeroBiasX, zeroBiasY, zeroBiasZ;
        private int syncedCenterX, syncedCenterY, syncedCenterZ;
        private bool hasZeroBias;
        private GyroCalibration calibration;
        public double SpeedAngleX, SpeedAngleY, SpeedAngleZ;

        public bool slowX, slowY, slowZ;
        public bool extensionConnected;
        private int restCalibrationRemaining;
        private int restCalibrationSampleCount;
        private int restCalibrationCollected;
        private int restCalibrationAttempts;
        private int restMinRawX, restMaxRawX;
        private int restMinRawY, restMaxRawY;
        private int restMinRawZ, restMaxRawZ;
        private Vector3 restPreviousGravity;
        private bool hasRestPreviousGravity;
        private long restSumX, restSumY, restSumZ;
        private double restGravityX, restGravityY, restGravityZ;
        private double restGravityMagnitude;
        private Vector3 previousMeasuredGravity;
        private bool hasPreviousMeasuredGravity;
        private int gravityStableSampleCount;
        private int prevRawX, prevRawY, prevRawZ;
        private bool hasPrevRaw;
        private double flickPulseRemaining;
        private double flickCooldownRemaining;
        private bool flickNeedsRearm;
        private struct GestureSample
        {
            public double Time;
            public double X;
            public double Y;
            public double PathLen;
            public double Speed;
        }
        private double gesturePulseRemaining;
        private double gestureCooldownRemaining;
        private double gestureClock;
        private double continuousPosX, continuousPosY, continuousPathLen;
        private List<GestureSample> continuousSamples;
        private bool prevClutchHeld;
        private int prevClutchMask;
        private bool clutchFired;
        private double clutchPosX, clutchPosY, clutchPathLen, clutchPeakSpeed, clutchPauseSec;
        private List<GyroGesturePoint> clutchPoints;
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
                if (values.flickThreshold <= 0)
                    values.flickThreshold = GyroCalibration.Default.flickThreshold;
                if (values.flickPulseMs <= 0)
                    values.flickPulseMs = GyroCalibration.Default.flickPulseMs;
                if (values.flickCooldownMs <= 0)
                    values.flickCooldownMs = GyroCalibration.Default.flickCooldownMs;
                if (values.gesturePulseMs <= 0)
                    values.gesturePulseMs = GyroCalibration.Default.gesturePulseMs;
                if (values.gestureCooldownMs <= 0)
                    values.gestureCooldownMs = GyroCalibration.Default.gestureCooldownMs;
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
        private const int REST_MAX_RAW_SPREAD = 60;
        private const double REST_MAX_GRAVITY_STEP = 0.08d;
        private const int MIN_FACTORY_CALIBRATION_SPAN = 1000;
        private const double ADAPTIVE_BIAS_MAX_SPEED = 6d;
        private const int ADAPTIVE_BIAS_MAX_RAW_STEP = 24;
        private const double ADAPTIVE_BIAS_MAX_OFFSET = 250d;
        private const double ADAPTIVE_BIAS_ALPHA = 0.06d;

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

            SyncZeroBiasWithCenter();
            double deadband = Math.Max(0, EffectiveCalibration.speedDeadzone);
            SpeedAngleX = ApplySpeedDeadband(PITCH_SIGN * NormalizeSpeed(rawX, zeroBiasX, slowX, 0), deadband);
            SpeedAngleY = ApplySpeedDeadband(NormalizeSpeed(rawY, zeroBiasY, slowY, 1), deadband);
            SpeedAngleZ = ApplySpeedDeadband(ROLL_SIGN * NormalizeSpeed(rawZ, zeroBiasZ, slowZ, 2), deadband);
            RefreshNormalizedSpeedValues();
        }

        private void SyncZeroBiasWithCenter()
        {
            if (!hasZeroBias)
            {
                zeroBiasX = centerX;
                zeroBiasY = centerY;
                zeroBiasZ = centerZ;
                syncedCenterX = centerX;
                syncedCenterY = centerY;
                syncedCenterZ = centerZ;
                hasZeroBias = true;
                return;
            }

            if (centerX != syncedCenterX)
            {
                zeroBiasX = centerX;
                syncedCenterX = centerX;
            }
            if (centerY != syncedCenterY)
            {
                zeroBiasY = centerY;
                syncedCenterY = centerY;
            }
            if (centerZ != syncedCenterZ)
            {
                zeroBiasZ = centerZ;
                syncedCenterZ = centerZ;
            }
        }

        private static double ApplySpeedDeadband(double speed, double deadband)
        {
            return (deadband > 0 && Math.Abs(speed) <= deadband) ? 0d : speed;
        }

        private double NormalizeSpeed(int raw, double center, bool slowMode, int axis)
        {
            if (hasFactoryCalibration && TryGetFactoryDegreesPerUnit(axis, slowMode, out double degPerUnit))
                return (raw - center) * degPerUnit;

            double speed = (raw - center) / UNIT_PER_DEGREE;

            if (!slowMode)
            {
                speed *= HIGH_SPEED_MULT;
            }

            return speed;
        }

        private static bool TryComputeFactoryDegreesPerUnit(ushort zero, ushort scale, byte degreesDiv6, out double degPerUnit)
        {
            degPerUnit = 0;
            if (degreesDiv6 <= 0 || zero == 0 || scale == 0 || zero >= 16383 || scale >= 16383)
                return false;

            int span = Math.Abs((int)scale - (int)zero);
            if (span < MIN_FACTORY_CALIBRATION_SPAN)
                return false;

            degPerUnit = (degreesDiv6 * 6d) / span;
            return true;
        }

        private bool TryGetFactoryDegreesPerUnit(int axis, bool slowMode, out double degPerUnit)
        {
            byte degreesDiv6 = slowMode ? slowDegreesDiv6 : fastDegreesDiv6;
            ushort zero = slowMode ? GetSlowZero(axis) : GetFastZero(axis);
            ushort scale = slowMode ? GetSlowScale(axis) : GetFastScale(axis);
            if (TryComputeFactoryDegreesPerUnit(zero, scale, degreesDiv6, out degPerUnit))
                return true;

            // If one axis in the EEPROM lacks a valid scale entry, average the valid sibling axes
            // in the same sensitivity mode so that axis does not fall back to an inflated scale.
            double sum = 0;
            int count = 0;
            for (int sibling = 0; sibling < 3; sibling++)
            {
                if (sibling == axis) continue;
                ushort sZero = slowMode ? GetSlowZero(sibling) : GetFastZero(sibling);
                ushort sScale = slowMode ? GetSlowScale(sibling) : GetFastScale(sibling);
                if (TryComputeFactoryDegreesPerUnit(sZero, sScale, degreesDiv6, out double siblingRate))
                {
                    sum += siblingRate;
                    count++;
                }
            }

            if (count > 0)
            {
                degPerUnit = sum / count;
                return true;
            }

            degPerUnit = 0;
            return false;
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

                UpdateStationaryZeroBias(angularSpeed);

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
            Quaternion rel = GetEffectiveRelativeOrientation();
            Vector3 worldOmega = rel.Rotate(new Vector3(SpeedAngleX, SpeedAngleY, SpeedAngleZ));
            Vector3 forward = rel.Rotate(new Vector3(0, 0, 1));
            Vector3 horizForward = new Vector3(forward.X, 0, forward.Z);
            if (horizForward.Length < 1e-4)
                horizForward = new Vector3(0, 0, 1);
            else
                horizForward = Vector3.Normalize(horizForward);
            Vector3 horizRight = Vector3.Normalize(Vector3.Cross(new Vector3(0, 1, 0), horizForward));

            double yawRightSpeed = worldOmega.Y;
            double pitchUpSpeed = -Vector3.Dot(worldOmega, horizRight);
            double rollTwistCwSpeed = -Vector3.Dot(worldOmega, forward);
            WorldYawRightSpeed = yawRightSpeed;
            WorldPitchUpSpeed = pitchUpSpeed;

            UpdateFlickDetector(dt, yawRightSpeed, pitchUpSpeed, rollTwistCwSpeed);
            UpdateGestureDetector(dt, yawRightSpeed, pitchUpSpeed);
        }

        private void UpdateFlickDetector(double dt, double yawRightSpeed, double pitchUpSpeed, double rollTwistCwSpeed)
        {
            if (flickPulseRemaining > 0)
            {
                flickPulseRemaining = Math.Max(0, flickPulseRemaining - dt);
                if (flickPulseRemaining <= 0)
                    ActiveFlick = GyroFlickDirection.None;
            }

            if (flickCooldownRemaining > 0)
                flickCooldownRemaining = Math.Max(0, flickCooldownRemaining - dt);

            GyroCalibration values = EffectiveCalibration;
            double threshold = Math.Max(20d, values.flickThreshold);
            double rearmThreshold = threshold * 0.4d;

            double speed2D = Math.Sqrt(yawRightSpeed * yawRightSpeed + pitchUpSpeed * pitchUpSpeed);
            double absRoll = Math.Abs(rollTwistCwSpeed);

            if (flickNeedsRearm)
            {
                if (speed2D < rearmThreshold && absRoll < rearmThreshold)
                    flickNeedsRearm = false;
                else
                    return;
            }

            if (flickCooldownRemaining > 0)
                return;

            GyroFlickDirection triggered = GyroFlickDirection.None;
            if (speed2D >= threshold && speed2D >= absRoll)
            {
                double angleDeg = Math.Atan2(yawRightSpeed, pitchUpSpeed) * (180d / Math.PI);
                triggered = ClassifyFlickDirection(angleDeg, values.flickEightWay);
            }
            else if (absRoll >= threshold)
            {
                triggered = rollTwistCwSpeed > 0 ? GyroFlickDirection.RollRight : GyroFlickDirection.RollLeft;
            }

            if (triggered != GyroFlickDirection.None)
            {
                ActiveFlick = triggered;
                ActiveFlickPosture = CurrentPosture;
                LastTriggeredFlick = triggered;
                LastTriggeredFlickPosture = CurrentPosture;
                flickPulseRemaining = Math.Max(0.02d, values.flickPulseMs / 1000d);
                flickCooldownRemaining = Math.Max(0.04d, values.flickCooldownMs / 1000d);
                flickNeedsRearm = true;
            }
        }

        private void EnsureGestureBuffers()
        {
            if (continuousSamples == null)
                continuousSamples = new List<GestureSample>(160);
            if (clutchPoints == null)
                clutchPoints = new List<GyroGesturePoint>(160);
        }

        private void UpdateGestureDetector(double dt, double yawRightSpeed, double pitchUpSpeed)
        {
            EnsureGestureBuffers();

            if (gesturePulseRemaining > 0)
            {
                gesturePulseRemaining = Math.Max(0, gesturePulseRemaining - dt);
                if (gesturePulseRemaining <= 0)
                    ActiveGestureIndex = 0;
            }

            if (gestureCooldownRemaining > 0)
                gestureCooldownRemaining = Math.Max(0, gestureCooldownRemaining - dt);

            GyroCalibration values = EffectiveCalibration;
            var templates = values.gestureTemplates;
            if (templates == null || templates.Count == 0)
            {
                prevClutchHeld = GestureClutchMask != 0;
                prevClutchMask = GestureClutchMask;
                return;
            }

            gestureClock += dt;
            double speed2D = Math.Sqrt(yawRightSpeed * yawRightSpeed + pitchUpSpeed * pitchUpSpeed);
            double moveFloor = Math.Max(values.speedDeadzone, 10.0);

            bool anyClutchHeld = GestureClutchMask != 0;
            if (!prevClutchHeld && anyClutchHeld)
            {
                clutchPoints.Clear();
                clutchPosX = 0;
                clutchPosY = 0;
                clutchPathLen = 0;
                clutchPeakSpeed = 0;
                clutchPauseSec = 0;
                clutchFired = false;
                clutchPoints.Add(new GyroGesturePoint(0, 0));
            }

            if (anyClutchHeld)
            {
                if (speed2D >= moveFloor)
                {
                    double dx = yawRightSpeed * dt;
                    double dy = pitchUpSpeed * dt;
                    double step = Math.Sqrt(dx * dx + dy * dy);
                    clutchPosX += dx;
                    clutchPosY += dy;
                    clutchPathLen += step;
                    if (speed2D > clutchPeakSpeed)
                        clutchPeakSpeed = speed2D;
                    clutchPoints.Add(new GyroGesturePoint(clutchPosX, clutchPosY));
                    clutchPauseSec = 0;
                    if (clutchFired && clutchPathLen >= 8.0)
                    {
                        // Start a fresh stroke once motion resumes after a previous clutch match.
                        clutchPoints.Clear();
                        clutchPosX = 0;
                        clutchPosY = 0;
                        clutchPathLen = 0;
                        clutchPeakSpeed = speed2D;
                        clutchFired = false;
                        clutchPoints.Add(new GyroGesturePoint(0, 0));
                    }
                }
                else if (!clutchFired && clutchPathLen >= GyroGestureTemplate.MinStrokePathDegrees)
                {
                    clutchPauseSec += dt;
                    if (clutchPauseSec >= 0.09 && gestureCooldownRemaining <= 0)
                    {
                        if (TryTriggerClutchMatch(templates, GestureClutchMask, values))
                        {
                            clutchFired = true;
                            clutchPoints.Clear();
                            clutchPosX = 0;
                            clutchPosY = 0;
                            clutchPathLen = 0;
                            clutchPeakSpeed = 0;
                        }
                    }
                }
            }
            else if (prevClutchHeld && !clutchFired &&
                     clutchPathLen >= GyroGestureTemplate.MinStrokePathDegrees &&
                     gestureCooldownRemaining <= 0)
            {
                TryTriggerClutchMatch(templates, prevClutchMask, values);
                clutchPoints.Clear();
            }

            prevClutchHeld = anyClutchHeld;
            prevClutchMask = GestureClutchMask;

            // Continuous sliding-window matching for templates flagged Continuous == true.
            bool hasContinuous = false;
            int slotLimit = Math.Min(GyroCalibration.GestureSlotCount, templates.Count);
            for (int i = 0; i < slotLimit; i++)
            {
                GyroGestureTemplate tpl = templates[i];
                if (tpl != null && tpl.Enabled && tpl.Continuous &&
                    tpl.Points != null && tpl.Points.Count == GyroGestureTemplate.ResamplePointCount)
                {
                    hasContinuous = true;
                    break;
                }
            }

            if (!hasContinuous)
            {
                continuousSamples.Clear();
                return;
            }

            if (speed2D >= moveFloor)
            {
                double dx = yawRightSpeed * dt;
                double dy = pitchUpSpeed * dt;
                continuousPosX += dx;
                continuousPosY += dy;
                continuousPathLen += Math.Sqrt(dx * dx + dy * dy);
                continuousSamples.Add(new GestureSample
                {
                    Time = gestureClock,
                    X = continuousPosX,
                    Y = continuousPosY,
                    PathLen = continuousPathLen,
                    Speed = speed2D
                });
            }

            double cutoff = gestureClock - 2.4;
            while (continuousSamples.Count > 0 && continuousSamples[0].Time < cutoff)
                continuousSamples.RemoveAt(0);

            if (gestureCooldownRemaining > 0 || continuousSamples.Count < 8)
                return;

            double[] durations = { 0.45, 0.75, 1.15, 1.65, 2.2 };
            int bestSlot = 0;
            double bestScore = 0;

            for (int w = 0; w < durations.Length; w++)
            {
                double startTime = gestureClock - durations[w];
                int startIdx = -1;
                for (int i = 0; i < continuousSamples.Count; i++)
                {
                    if (continuousSamples[i].Time >= startTime)
                    {
                        startIdx = i;
                        break;
                    }
                }

                if (startIdx < 0 || continuousSamples.Count - startIdx < 6)
                    continue;

                var rawWindow = new List<GyroGesturePoint>(continuousSamples.Count - startIdx);
                double windowPeakSpeed = 0;
                for (int i = startIdx; i < continuousSamples.Count; i++)
                {
                    rawWindow.Add(new GyroGesturePoint(continuousSamples[i].X, continuousSamples[i].Y));
                    if (continuousSamples[i].Speed > windowPeakSpeed)
                        windowPeakSpeed = continuousSamples[i].Speed;
                }

                double windowSpan = GyroGestureTemplate.ComputeAngularSpan(rawWindow);
                if (windowSpan < GyroGestureTemplate.MinStrokePathDegrees)
                    continue;

                List<GyroGesturePoint> norm = GyroGestureTemplate.NormalizeStroke(rawWindow);
                if (norm.Count != GyroGestureTemplate.ResamplePointCount)
                    continue;

                for (int i = 0; i < slotLimit; i++)
                {
                    GyroGestureTemplate tpl = templates[i];
                    if (tpl == null || !tpl.Enabled || !tpl.Continuous ||
                        tpl.Points == null || tpl.Points.Count != GyroGestureTemplate.ResamplePointCount)
                        continue;

                    if (tpl.MinPathDegrees > 0 && windowSpan < tpl.MinPathDegrees)
                        continue;
                    if (tpl.MinSpeedDegPerSec > 0 && windowPeakSpeed < tpl.MinSpeedDegPerSec)
                        continue;

                    double req = Math.Max(0.45, Math.Min(0.98, tpl.Threshold));
                    double score = GyroGestureTemplate.ScoreSimilarity(norm, tpl.Points);
                    if (score >= req && score > bestScore)
                    {
                        bestScore = score;
                        bestSlot = i + 1;
                    }
                }
            }

            if (bestSlot > 0)
            {
                TriggerGesture(bestSlot, bestScore, values);
                continuousSamples.Clear();
            }
        }

        private bool TryTriggerClutchMatch(List<GyroGestureTemplate> templates, int mask, GyroCalibration values)
        {
            List<GyroGesturePoint> norm = GyroGestureTemplate.NormalizeStroke(clutchPoints);
            if (norm.Count != GyroGestureTemplate.ResamplePointCount)
                return false;

            double clutchSpan = GyroGestureTemplate.ComputeAngularSpan(clutchPoints);
            int slotLimit = Math.Min(GyroCalibration.GestureSlotCount, templates.Count);
            int bestSlot = 0;
            double bestScore = 0;
            for (int i = 0; i < slotLimit; i++)
            {
                if ((mask & (1 << i)) == 0)
                    continue;

                GyroGestureTemplate tpl = templates[i];
                if (tpl == null || !tpl.Enabled || tpl.Points == null ||
                    tpl.Points.Count != GyroGestureTemplate.ResamplePointCount)
                    continue;

                if (tpl.MinPathDegrees > 0 && clutchSpan < tpl.MinPathDegrees)
                    continue;
                if (tpl.MinSpeedDegPerSec > 0 && clutchPeakSpeed < tpl.MinSpeedDegPerSec)
                    continue;

                double req = Math.Max(0.45, Math.Min(0.98, tpl.Threshold));
                double score = GyroGestureTemplate.ScoreSimilarity(norm, tpl.Points);
                if (score >= req && score > bestScore)
                {
                    bestScore = score;
                    bestSlot = i + 1;
                }
            }

            if (bestSlot > 0)
            {
                TriggerGesture(bestSlot, bestScore, values);
                return true;
            }
            return false;
        }

        private void TriggerGesture(int slotIndex, double score, GyroCalibration values)
        {
            ActiveGestureIndex = slotIndex;
            LastTriggeredGestureIndex = slotIndex;
            LastGestureScore = score;
            gesturePulseRemaining = Math.Max(0.02, values.gesturePulseMs / 1000.0);
            gestureCooldownRemaining = Math.Max(0.05, values.gestureCooldownMs / 1000.0);
        }

        private static GyroFlickDirection ClassifyFlickDirection(double angleDeg, bool eightWay)
        {
            if (eightWay)
            {
                if (angleDeg >= -22.5 && angleDeg < 22.5) return GyroFlickDirection.Up;
                if (angleDeg >= 22.5 && angleDeg < 67.5) return GyroFlickDirection.UpRight;
                if (angleDeg >= 67.5 && angleDeg < 112.5) return GyroFlickDirection.Right;
                if (angleDeg >= 112.5 && angleDeg < 157.5) return GyroFlickDirection.DownRight;
                if (angleDeg >= -67.5 && angleDeg < -22.5) return GyroFlickDirection.UpLeft;
                if (angleDeg >= -112.5 && angleDeg < -67.5) return GyroFlickDirection.Left;
                if (angleDeg >= -157.5 && angleDeg < -112.5) return GyroFlickDirection.DownLeft;
                return GyroFlickDirection.Down;
            }

            if (angleDeg >= -45.0 && angleDeg < 45.0) return GyroFlickDirection.Up;
            if (angleDeg >= 45.0 && angleDeg < 135.0) return GyroFlickDirection.Right;
            if (angleDeg >= -135.0 && angleDeg < -45.0) return GyroFlickDirection.Left;
            return GyroFlickDirection.Down;
        }

        private void UpdatePostureState()
        {
            double roll = CircularDelta(RollAngle, 0);
            const double hys = 5.0;

            switch (CurrentPosture)
            {
                case GyroPosture.Upright:
                    if (roll > 45.0 + hys) CurrentPosture = roll > 135.0 + hys ? GyroPosture.UpsideDown : GyroPosture.RightSide;
                    else if (roll < -(45.0 + hys)) CurrentPosture = roll < -(135.0 + hys) ? GyroPosture.UpsideDown : GyroPosture.LeftSide;
                    break;
                case GyroPosture.RightSide:
                    if (roll < 45.0 - hys) CurrentPosture = roll < -(45.0 + hys) ? GyroPosture.LeftSide : GyroPosture.Upright;
                    else if (roll > 135.0 + hys) CurrentPosture = GyroPosture.UpsideDown;
                    break;
                case GyroPosture.LeftSide:
                    if (roll > -(45.0 - hys)) CurrentPosture = roll > 45.0 + hys ? GyroPosture.RightSide : GyroPosture.Upright;
                    else if (roll < -(135.0 + hys)) CurrentPosture = GyroPosture.UpsideDown;
                    break;
                case GyroPosture.UpsideDown:
                    if (roll >= 0 && roll < 135.0 - hys) CurrentPosture = roll < 45.0 - hys ? GyroPosture.Upright : GyroPosture.RightSide;
                    else if (roll < 0 && roll > -(135.0 - hys)) CurrentPosture = roll > -(45.0 - hys) ? GyroPosture.Upright : GyroPosture.LeftSide;
                    break;
            }
        }

        private void UpdateStationaryZeroBias(double angularSpeed)
        {
            bool rawStable = hasPrevRaw &&
                Math.Abs(rawX - prevRawX) <= ADAPTIVE_BIAS_MAX_RAW_STEP &&
                Math.Abs(rawY - prevRawY) <= ADAPTIVE_BIAS_MAX_RAW_STEP &&
                Math.Abs(rawZ - prevRawZ) <= ADAPTIVE_BIAS_MAX_RAW_STEP;
            prevRawX = rawX;
            prevRawY = rawY;
            prevRawZ = rawZ;
            hasPrevRaw = true;

            if (!GravityStationary || !rawStable || !hasZeroBias || angularSpeed >= ADAPTIVE_BIAS_MAX_SPEED)
                return;

            if (Math.Abs(rawX - zeroBiasX) <= ADAPTIVE_BIAS_MAX_OFFSET &&
                Math.Abs(rawY - zeroBiasY) <= ADAPTIVE_BIAS_MAX_OFFSET &&
                Math.Abs(rawZ - zeroBiasZ) <= ADAPTIVE_BIAS_MAX_OFFSET)
            {
                zeroBiasX += (rawX - zeroBiasX) * ADAPTIVE_BIAS_ALPHA;
                zeroBiasY += (rawY - zeroBiasY) * ADAPTIVE_BIAS_ALPHA;
                zeroBiasZ += (rawZ - zeroBiasZ) * ADAPTIVE_BIAS_ALPHA;
            }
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
            GetPointerAngles(out double yawDeg, out double pitchDeg);

            if (GyroCalibration.HasValidPointerBounds(values))
            {
                PointerX = GyroCalibration.NormalizePointerCoordinate(
                    yawDeg, values.pointerMinX, values.pointerMaxX, values.pointerDeadzone);
                PointerY = GyroCalibration.NormalizePointerCoordinate(
                    pitchDeg, values.pointerMinY, values.pointerMaxY, values.pointerDeadzone);
                return;
            }

            PointerX = NormalizePointerAngle(
                yawDeg,
                values.angleRangeY, values.angleDeadzoneY);
            PointerY = NormalizePointerAngle(
                pitchDeg,
                values.angleRangeX, values.angleDeadzoneX);
        }

        public void GetPointerAngles(out double yawDeg, out double pitchDeg)
        {
            yawDeg = Math.Atan2(PointingX, PointingZ) * (180d / Math.PI);
            pitchDeg = Math.Atan2(PointingY, Math.Sqrt(PointingX * PointingX + PointingZ * PointingZ)) *
                (180d / Math.PI);
        }

        public void GetWorldPitchAndRoll(out double worldPitch, out double worldRoll)
        {
            EnsureOrientationInitialized();
            Quaternion yawOnly = ExtractYawOnlyReference(orientation);
            Quaternion tilt = Quaternion.Inverse(yawOnly) * orientation;
            tilt.ToEulerDegrees(out worldPitch, out _, out worldRoll);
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
            if (hasReference)
                UpdateOrientationOutputs();
            else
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
            ResetOrientationReference(EffectiveCalibration.resetMode);
        }

        public void ResetOrientationReference(GyroResetMode mode)
        {
            EnsureOrientationInitialized();
            referenceGravityWorld = new Vector3(0, 1, 0);
            ReferenceGravityX = referenceGravityWorld.X;
            ReferenceGravityY = referenceGravityWorld.Y;
            ReferenceGravityZ = referenceGravityWorld.Z;
            ApplyResetReference(mode);
            hasReference = true;
            if (GravityReferenceMagnitude <= 0)
                GravityReferenceMagnitude = 1d;
            UpdateOrientationOutputs();
        }

        public void ResetOrientationReference(Accelerometer acc)
        {
            ResetOrientationReference(acc, EffectiveCalibration.resetMode);
        }

        public void ResetOrientationReference(Accelerometer acc, GyroResetMode mode)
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
            }

            ApplyResetReference(mode);

            if (GravityReferenceMagnitude <= 0)
            {
                double mag = GetGravityMagnitude(acc);
                GravityReferenceMagnitude = (mag > 0.7d && mag < 1.3d) ? mag : 1d;
            }

            hasReference = true;
            UpdateOrientationOutputs();
        }

        private void ApplyResetReference(GyroResetMode mode)
        {
            hasManualReset = true;
            if (mode == GyroResetMode.AllAxes)
            {
                referenceOrientation = orientation;
                return;
            }

            Quaternion yawOnly = ExtractYawOnlyReference(orientation);
            Quaternion tilt = Quaternion.Inverse(yawOnly) * orientation;
            Vector3 tiltForward = tilt.Rotate(new Vector3(0, 0, 1));
            double pitchRad = Math.Atan2(
                tiltForward.Y,
                Math.Sqrt(tiltForward.X * tiltForward.X + tiltForward.Z * tiltForward.Z));
            referenceOrientation = Quaternion.Normalize(
                yawOnly * Quaternion.FromAngularVelocity(new Vector3(-1, 0, 0), pitchRad));
        }

        private Quaternion GetEffectiveRelativeOrientation()
        {
            if (!hasReference)
                return orientation;

            Quaternion effectiveRef = referenceOrientation;
            if (!hasManualReset)
            {
                GyroCalibration values = EffectiveCalibration;
                double pitchOffset = CircularDelta(values.angleCenterX, 0);
                double rollOffset = CircularDelta(values.angleCenterZ, 0);
                if (Math.Abs(pitchOffset) > 1e-4 || Math.Abs(rollOffset) > 1e-4)
                {
                    const double degToRad = Math.PI / 180d;
                    Quaternion pitchTrim = Quaternion.FromAngularVelocity(new Vector3(-1, 0, 0), pitchOffset * degToRad);
                    Quaternion rollTrim = Quaternion.FromAngularVelocity(new Vector3(0, 0, -1), rollOffset * degToRad);
                    effectiveRef = Quaternion.Normalize(effectiveRef * pitchTrim * rollTrim);
                }
            }

            return Quaternion.Inverse(effectiveRef) * orientation;
        }

        private void UpdateOrientationOutputs()
        {
            Quaternion relativeOrientation = GetEffectiveRelativeOrientation();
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
            UpdatePostureState();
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
            restCalibrationCollected = 0;
            restCalibrationAttempts = 0;
            restSumX = 0;
            restSumY = 0;
            restSumZ = 0;
            restGravityX = 0;
            restGravityY = 0;
            restGravityZ = 0;
            restGravityMagnitude = 0;
            hasRestPreviousGravity = false;
            hasZeroBias = false;
            hasPrevRaw = false;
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

            restCalibrationAttempts++;
            Vector3 measuredGravity = GetMeasuredGravity(acc);

            if (restCalibrationCollected == 0)
            {
                restMinRawX = restMaxRawX = rawX;
                restMinRawY = restMaxRawY = rawY;
                restMinRawZ = restMaxRawZ = rawZ;
                restPreviousGravity = measuredGravity;
                hasRestPreviousGravity = measuredGravity.Length > 0;
            }
            else
            {
                int nextMinX = Math.Min(restMinRawX, rawX);
                int nextMaxX = Math.Max(restMaxRawX, rawX);
                int nextMinY = Math.Min(restMinRawY, rawY);
                int nextMaxY = Math.Max(restMaxRawY, rawY);
                int nextMinZ = Math.Min(restMinRawZ, rawZ);
                int nextMaxZ = Math.Max(restMaxRawZ, rawZ);
                bool spreadExceeded =
                    (nextMaxX - nextMinX) > REST_MAX_RAW_SPREAD ||
                    (nextMaxY - nextMinY) > REST_MAX_RAW_SPREAD ||
                    (nextMaxZ - nextMinZ) > REST_MAX_RAW_SPREAD;
                bool gravityJumped = hasRestPreviousGravity && measuredGravity.Length > 0 &&
                    (measuredGravity - restPreviousGravity).Length > REST_MAX_GRAVITY_STEP;

                int maxAttempts = Math.Max(180, restCalibrationSampleCount * 6);
                if ((spreadExceeded || gravityJumped) && restCalibrationAttempts < maxAttempts)
                {
                    // Restart stillness window so hand bumps right after Initialize do not lock bad centers.
                    restCalibrationCollected = 1;
                    restCalibrationRemaining = Math.Max(0, restCalibrationSampleCount - 1);
                    restMinRawX = restMaxRawX = rawX;
                    restMinRawY = restMaxRawY = rawY;
                    restMinRawZ = restMaxRawZ = rawZ;
                    restSumX = rawX;
                    restSumY = rawY;
                    restSumZ = rawZ;
                    restGravityX = measuredGravity.X;
                    restGravityY = measuredGravity.Y;
                    restGravityZ = measuredGravity.Z;
                    restGravityMagnitude = GetGravityMagnitude(acc);
                    restPreviousGravity = measuredGravity;
                    hasRestPreviousGravity = measuredGravity.Length > 0;
                    if (restCalibrationRemaining > 0)
                        return false;
                    goto finalizeRest;
                }

                restMinRawX = nextMinX; restMaxRawX = nextMaxX;
                restMinRawY = nextMinY; restMaxRawY = nextMaxY;
                restMinRawZ = nextMinZ; restMaxRawZ = nextMaxZ;
                if (measuredGravity.Length > 0)
                {
                    restPreviousGravity = measuredGravity;
                    hasRestPreviousGravity = true;
                }
            }

            restSumX += rawX;
            restSumY += rawY;
            restSumZ += rawZ;
            restGravityX += measuredGravity.X;
            restGravityY += measuredGravity.Y;
            restGravityZ += measuredGravity.Z;
            restGravityMagnitude += GetGravityMagnitude(acc);
            restCalibrationCollected++;
            restCalibrationRemaining = Math.Max(0, restCalibrationSampleCount - restCalibrationCollected);

            if (restCalibrationRemaining > 0)
                return false;

        finalizeRest:
            int count = Math.Max(1, restCalibrationCollected);
            zeroBiasX = restSumX / (double)count;
            zeroBiasY = restSumY / (double)count;
            zeroBiasZ = restSumZ / (double)count;
            centerX = (int)Math.Round(zeroBiasX);
            centerY = (int)Math.Round(zeroBiasY);
            centerZ = (int)Math.Round(zeroBiasZ);
            syncedCenterX = centerX;
            syncedCenterY = centerY;
            syncedCenterZ = centerZ;
            hasZeroBias = true;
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
                restGravityX / count,
                restGravityY / count,
                restGravityZ / count));
            ClearOrientationReference();
            Vector3 worldUp = new Vector3(0, 1, 0);
            referenceGravityWorld = worldUp;
            ReferenceGravityX = worldUp.X;
            ReferenceGravityY = worldUp.Y;
            ReferenceGravityZ = worldUp.Z;

            double avgMagnitude = restGravityMagnitude / count;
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
            hasManualReset = false;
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
            CurrentPosture = GyroPosture.Upright;
            ActiveFlick = GyroFlickDirection.None;
            ActiveFlickPosture = GyroPosture.Upright;
            flickPulseRemaining = 0;
            flickCooldownRemaining = 0;
            flickNeedsRearm = false;
            ActiveGestureIndex = 0;
            gesturePulseRemaining = 0;
            gestureCooldownRemaining = 0;
            prevClutchHeld = false;
            prevClutchMask = 0;
            clutchFired = false;
            WorldYawRightSpeed = 0;
            WorldPitchUpSpeed = 0;
            if (continuousSamples != null) continuousSamples.Clear();
            if (clutchPoints != null) clutchPoints.Clear();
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
                Quaternion relative = GetEffectiveRelativeOrientation();
                relative.ToEulerDegrees(out double pitch, out double yaw, out double roll);
                return pitch;
            }
        }

        public double RelativeYaw
        {
            get
            {
                if (!hasReference) return 0;
                Quaternion relative = GetEffectiveRelativeOrientation();
                relative.ToEulerDegrees(out double pitch, out double yaw, out double roll);
                return yaw;
            }
        }

        public double RelativeRoll
        {
            get
            {
                if (!hasReference) return 0;
                Quaternion relative = GetEffectiveRelativeOrientation();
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
