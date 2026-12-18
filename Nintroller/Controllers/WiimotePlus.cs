using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace NintrollerLib
{
    public struct WiimotePlus : INintrollerState, IWiimoteExtension
    {
        public Wiimote wiimote { get; set; }
        public Gyroscope gyroscope;
        public GyroCalibration gyroCalibration;
        public bool MotionPlusConnected { get; private set; }
        public bool MotionPlusInitializationRequired { get; private set; }
        public bool PassthroughEnabled { get; private set; }

        private long _lastTicks;

        public WiimotePlus(Wiimote wm)
        {
            this = new WiimotePlus();
            _lastTicks = Stopwatch.GetTimestamp();
            wiimote = wm;
            gyroCalibration = GyroCalibration.Default;
            gyroscope.SetCalibration(gyroCalibration);
            MotionPlusConnected = false;
            MotionPlusInitializationRequired = false;
            PassthroughEnabled = false;
        }

        public WiimotePlus(byte[] rawData)
        {
            wiimote = new Wiimote(rawData);
            gyroscope = new Gyroscope();
            gyroCalibration = GyroCalibration.Default;
            gyroscope.SetCalibration(gyroCalibration);
            _lastTicks = Stopwatch.GetTimestamp();
            MotionPlusConnected = false;
            MotionPlusInitializationRequired = false;
            PassthroughEnabled = false;
            
            // Set default zero points for gyro
            gyroscope.centerX = 8192;
            gyroscope.centerY = 8192;
            gyroscope.centerZ = 8192;

            Update(rawData);
        }

        public void Update(byte[] data)
        {
            wiimote = new Wiimote(data, wiimote);

            if (MotionPlusInitializationRequired)
            {
                MotionPlusConnected = false;
                gyroscope.ClearOrientationReference();
                gyroscope.SpeedAngleX = 0;
                gyroscope.SpeedAngleY = 0;
                gyroscope.SpeedAngleZ = 0;
                gyroscope.RefreshNormalizedValues();
                return;
            }

            InputReport reportType = (InputReport)data[0];
            if (reportType != InputReport.BtnsAccExt && reportType != InputReport.BtnsAccIRExt)
            {
                MotionPlusConnected = false;
                gyroscope.ClearOrientationReference();
                gyroscope.SpeedAngleX = 0;
                gyroscope.SpeedAngleY = 0;
                gyroscope.SpeedAngleZ = 0;
                gyroscope.RefreshNormalizedValues();
                return;
            }

            int offset = Utils.GetExtensionOffset(reportType);

            if (offset > 0 && data.Length >= offset + 6)
            {
                bool invalidMotionPlusData = data[offset] == 0xFF &&
                    data[offset + 1] == 0xFF &&
                    data[offset + 2] == 0xFF &&
                    data[offset + 3] == 0xFF &&
                    data[offset + 4] == 0xFF &&
                    data[offset + 5] == 0xFF;

                if (invalidMotionPlusData)
                {
                    MotionPlusConnected = false;
                    gyroscope.ClearOrientationReference();
                    gyroscope.SpeedAngleX = 0;
                    gyroscope.SpeedAngleY = 0;
                    gyroscope.SpeedAngleZ = 0;
                    gyroscope.RefreshNormalizedValues();
                    return;
                }

                if (PassthroughEnabled && (data[offset + 5] & 0x02) == 0)
                {
                    MotionPlusConnected = false;
                    gyroscope.ClearOrientationReference();
                    gyroscope.SpeedAngleX = 0;
                    gyroscope.SpeedAngleY = 0;
                    gyroscope.SpeedAngleZ = 0;
                    gyroscope.RefreshNormalizedValues();
                    return;
                }

                gyroscope.Parse(data, offset);
                MotionPlusConnected = true;

                gyroscope.AccumulateRestCalibration(wiimote.accelerometer);
                if (gyroscope.RestCalibrationPending)
                {
                    gyroscope.SpeedAngleX = 0;
                    gyroscope.SpeedAngleY = 0;
                    gyroscope.SpeedAngleZ = 0;
                    gyroscope.RefreshNormalizedValues();
                    _lastTicks = Stopwatch.GetTimestamp();
                    return;
                }

                if (!gyroscope.HasOrientationReference)
                {
                    gyroscope.ResetOrientationReference(wiimote.accelerometer);
                    _lastTicks = Stopwatch.GetTimestamp();
                    return;
                }
                
                long currentTicks = Stopwatch.GetTimestamp();
                if (_lastTicks > 0)
                {
                    double dt = (currentTicks - _lastTicks) / (double)Stopwatch.Frequency;
                    gyroscope.UpdateOrientation(dt, wiimote.accelerometer);
                }
                _lastTicks = currentTicks;
            }
            else
            {
                MotionPlusConnected = false;
                gyroscope.ClearOrientationReference();
                gyroscope.SpeedAngleX = 0;
                gyroscope.SpeedAngleY = 0;
                gyroscope.SpeedAngleZ = 0;
                gyroscope.RefreshNormalizedValues();
            }
        }

        private static readonly string[] MotionPlusInputKeys = new string[]
        {
            INPUT_NAMES.MOTION_PLUS.RAW_X,
            INPUT_NAMES.MOTION_PLUS.RAW_Y,
            INPUT_NAMES.MOTION_PLUS.RAW_Z,
            INPUT_NAMES.MOTION_PLUS.UP,
            INPUT_NAMES.MOTION_PLUS.DOWN,
            INPUT_NAMES.MOTION_PLUS.LEFT,
            INPUT_NAMES.MOTION_PLUS.RIGHT,
            INPUT_NAMES.MOTION_PLUS.SPEED_X,
            INPUT_NAMES.MOTION_PLUS.SPEED_Y,
            INPUT_NAMES.MOTION_PLUS.SPEED_Z,
            INPUT_NAMES.MOTION_PLUS.ANGLE_X,
            INPUT_NAMES.MOTION_PLUS.ANGLE_Y,
            INPUT_NAMES.MOTION_PLUS.ANGLE_Z,
            INPUT_NAMES.MOTION_PLUS.POINTING_X,
            INPUT_NAMES.MOTION_PLUS.POINTING_Y,
            INPUT_NAMES.MOTION_PLUS.POINTING_Z,
            INPUT_NAMES.MOTION_PLUS.POINTER_X,
            INPUT_NAMES.MOTION_PLUS.POINTER_Y,
            INPUT_NAMES.MOTION_PLUS.SPEED_X_POS,
            INPUT_NAMES.MOTION_PLUS.SPEED_X_NEG,
            INPUT_NAMES.MOTION_PLUS.SPEED_Y_POS,
            INPUT_NAMES.MOTION_PLUS.SPEED_Y_NEG,
            INPUT_NAMES.MOTION_PLUS.SPEED_Z_POS,
            INPUT_NAMES.MOTION_PLUS.SPEED_Z_NEG,
            INPUT_NAMES.MOTION_PLUS.ANGLE_X_POS,
            INPUT_NAMES.MOTION_PLUS.ANGLE_X_NEG,
            INPUT_NAMES.MOTION_PLUS.ANGLE_Y_POS,
            INPUT_NAMES.MOTION_PLUS.ANGLE_Y_NEG,
            INPUT_NAMES.MOTION_PLUS.ANGLE_Z_POS,
            INPUT_NAMES.MOTION_PLUS.ANGLE_Z_NEG,
            INPUT_NAMES.MOTION_PLUS.POSTURE_UPRIGHT,
            INPUT_NAMES.MOTION_PLUS.POSTURE_LEFT_SIDE,
            INPUT_NAMES.MOTION_PLUS.POSTURE_RIGHT_SIDE,
            INPUT_NAMES.MOTION_PLUS.POSTURE_UPSIDE_DOWN,
            INPUT_NAMES.MOTION_PLUS.FLICK_UP,
            INPUT_NAMES.MOTION_PLUS.FLICK_DOWN,
            INPUT_NAMES.MOTION_PLUS.FLICK_LEFT,
            INPUT_NAMES.MOTION_PLUS.FLICK_RIGHT,
            INPUT_NAMES.MOTION_PLUS.FLICK_UP_LEFT,
            INPUT_NAMES.MOTION_PLUS.FLICK_UP_RIGHT,
            INPUT_NAMES.MOTION_PLUS.FLICK_DOWN_LEFT,
            INPUT_NAMES.MOTION_PLUS.FLICK_DOWN_RIGHT,
            INPUT_NAMES.MOTION_PLUS.FLICK_ROLL_LEFT,
            INPUT_NAMES.MOTION_PLUS.FLICK_ROLL_RIGHT,
            INPUT_NAMES.MOTION_PLUS.UPRIGHT_FLICK_UP,
            INPUT_NAMES.MOTION_PLUS.UPRIGHT_FLICK_DOWN,
            INPUT_NAMES.MOTION_PLUS.UPRIGHT_FLICK_LEFT,
            INPUT_NAMES.MOTION_PLUS.UPRIGHT_FLICK_RIGHT,
            INPUT_NAMES.MOTION_PLUS.LEFT_SIDE_FLICK_UP,
            INPUT_NAMES.MOTION_PLUS.LEFT_SIDE_FLICK_DOWN,
            INPUT_NAMES.MOTION_PLUS.LEFT_SIDE_FLICK_LEFT,
            INPUT_NAMES.MOTION_PLUS.LEFT_SIDE_FLICK_RIGHT,
            INPUT_NAMES.MOTION_PLUS.RIGHT_SIDE_FLICK_UP,
            INPUT_NAMES.MOTION_PLUS.RIGHT_SIDE_FLICK_DOWN,
            INPUT_NAMES.MOTION_PLUS.RIGHT_SIDE_FLICK_LEFT,
            INPUT_NAMES.MOTION_PLUS.RIGHT_SIDE_FLICK_RIGHT,
            INPUT_NAMES.MOTION_PLUS.UPSIDE_DOWN_FLICK_UP,
            INPUT_NAMES.MOTION_PLUS.UPSIDE_DOWN_FLICK_DOWN,
            INPUT_NAMES.MOTION_PLUS.UPSIDE_DOWN_FLICK_LEFT,
            INPUT_NAMES.MOTION_PLUS.UPSIDE_DOWN_FLICK_RIGHT,
            INPUT_NAMES.MOTION_PLUS.GESTURE_1,
            INPUT_NAMES.MOTION_PLUS.GESTURE_2,
            INPUT_NAMES.MOTION_PLUS.GESTURE_3,
            INPUT_NAMES.MOTION_PLUS.GESTURE_4,
            INPUT_NAMES.MOTION_PLUS.GESTURE_5,
            INPUT_NAMES.MOTION_PLUS.GESTURE_6,
            INPUT_NAMES.MOTION_PLUS.GESTURE_7,
            INPUT_NAMES.MOTION_PLUS.GESTURE_8,
        };

        public float GetValue(string input)
        {
            if (IsMotionPlusInput(input))
                return MotionPlusConnected ? GetMotionPlusValue(input) : 0f;

            return wiimote.GetValue(input);
        }

        private float GetMotionPlusValue(string input)
        {
            double normSpeedX = gyroscope.SpeedX;
            double normSpeedY = gyroscope.SpeedY;
            double normSpeedZ = gyroscope.SpeedZ;
            double normAngleX = gyroscope.Pitch;
            double normAngleY = gyroscope.Yaw;
            double normAngleZ = gyroscope.Roll;

            switch (input)
            {
                case INPUT_NAMES.MOTION_PLUS.UP: return normAngleX > 0 ? (float)normAngleX : 0f;
                case INPUT_NAMES.MOTION_PLUS.DOWN: return normAngleX < 0 ? (float)-normAngleX : 0f;
                case INPUT_NAMES.MOTION_PLUS.LEFT: return normAngleY < 0 ? (float)-normAngleY : 0f;
                case INPUT_NAMES.MOTION_PLUS.RIGHT: return normAngleY > 0 ? (float)normAngleY : 0f;

                case INPUT_NAMES.MOTION_PLUS.RAW_X: return gyroscope.rawX;
                case INPUT_NAMES.MOTION_PLUS.RAW_Y: return gyroscope.rawY;
                case INPUT_NAMES.MOTION_PLUS.RAW_Z: return gyroscope.rawZ;

                case INPUT_NAMES.MOTION_PLUS.SPEED_X: return (float)normSpeedX;
                case INPUT_NAMES.MOTION_PLUS.SPEED_Y: return (float)normSpeedY;
                case INPUT_NAMES.MOTION_PLUS.SPEED_Z: return (float)normSpeedZ;

                case INPUT_NAMES.MOTION_PLUS.ANGLE_X: return (float)normAngleX;
                case INPUT_NAMES.MOTION_PLUS.ANGLE_Y: return (float)normAngleY;
                case INPUT_NAMES.MOTION_PLUS.ANGLE_Z: return (float)normAngleZ;
                case INPUT_NAMES.MOTION_PLUS.POINTING_X: return (float)gyroscope.PointingX;
                case INPUT_NAMES.MOTION_PLUS.POINTING_Y: return (float)gyroscope.PointingY;
                case INPUT_NAMES.MOTION_PLUS.POINTING_Z: return (float)gyroscope.PointingZ;
                case INPUT_NAMES.MOTION_PLUS.POINTER_X: return (float)gyroscope.PointerX;
                case INPUT_NAMES.MOTION_PLUS.POINTER_Y: return (float)gyroscope.PointerY;

                case INPUT_NAMES.MOTION_PLUS.SPEED_X_POS: return normSpeedX > 0 ? (float)normSpeedX : 0f;
                case INPUT_NAMES.MOTION_PLUS.SPEED_X_NEG: return normSpeedX < 0 ? (float)-normSpeedX : 0f;
                case INPUT_NAMES.MOTION_PLUS.SPEED_Y_POS: return normSpeedY > 0 ? (float)normSpeedY : 0f;
                case INPUT_NAMES.MOTION_PLUS.SPEED_Y_NEG: return normSpeedY < 0 ? (float)-normSpeedY : 0f;
                case INPUT_NAMES.MOTION_PLUS.SPEED_Z_POS: return normSpeedZ > 0 ? (float)normSpeedZ : 0f;
                case INPUT_NAMES.MOTION_PLUS.SPEED_Z_NEG: return normSpeedZ < 0 ? (float)-normSpeedZ : 0f;

                case INPUT_NAMES.MOTION_PLUS.ANGLE_X_POS: return normAngleX > 0 ? (float)normAngleX : 0f;
                case INPUT_NAMES.MOTION_PLUS.ANGLE_X_NEG: return normAngleX < 0 ? (float)-normAngleX : 0f;
                case INPUT_NAMES.MOTION_PLUS.ANGLE_Y_POS: return normAngleY > 0 ? (float)normAngleY : 0f;
                case INPUT_NAMES.MOTION_PLUS.ANGLE_Y_NEG: return normAngleY < 0 ? (float)-normAngleY : 0f;
                case INPUT_NAMES.MOTION_PLUS.ANGLE_Z_POS: return normAngleZ > 0 ? (float)normAngleZ : 0f;
                case INPUT_NAMES.MOTION_PLUS.ANGLE_Z_NEG: return normAngleZ < 0 ? (float)-normAngleZ : 0f;

                case INPUT_NAMES.MOTION_PLUS.POSTURE_UPRIGHT: return gyroscope.CurrentPosture == GyroPosture.Upright ? 1f : 0f;
                case INPUT_NAMES.MOTION_PLUS.POSTURE_LEFT_SIDE: return gyroscope.CurrentPosture == GyroPosture.LeftSide ? 1f : 0f;
                case INPUT_NAMES.MOTION_PLUS.POSTURE_RIGHT_SIDE: return gyroscope.CurrentPosture == GyroPosture.RightSide ? 1f : 0f;
                case INPUT_NAMES.MOTION_PLUS.POSTURE_UPSIDE_DOWN: return gyroscope.CurrentPosture == GyroPosture.UpsideDown ? 1f : 0f;

                case INPUT_NAMES.MOTION_PLUS.FLICK_UP: return gyroscope.ActiveFlick == GyroFlickDirection.Up ? 1f : 0f;
                case INPUT_NAMES.MOTION_PLUS.FLICK_DOWN: return gyroscope.ActiveFlick == GyroFlickDirection.Down ? 1f : 0f;
                case INPUT_NAMES.MOTION_PLUS.FLICK_LEFT: return gyroscope.ActiveFlick == GyroFlickDirection.Left ? 1f : 0f;
                case INPUT_NAMES.MOTION_PLUS.FLICK_RIGHT: return gyroscope.ActiveFlick == GyroFlickDirection.Right ? 1f : 0f;
                case INPUT_NAMES.MOTION_PLUS.FLICK_UP_LEFT: return gyroscope.ActiveFlick == GyroFlickDirection.UpLeft ? 1f : 0f;
                case INPUT_NAMES.MOTION_PLUS.FLICK_UP_RIGHT: return gyroscope.ActiveFlick == GyroFlickDirection.UpRight ? 1f : 0f;
                case INPUT_NAMES.MOTION_PLUS.FLICK_DOWN_LEFT: return gyroscope.ActiveFlick == GyroFlickDirection.DownLeft ? 1f : 0f;
                case INPUT_NAMES.MOTION_PLUS.FLICK_DOWN_RIGHT: return gyroscope.ActiveFlick == GyroFlickDirection.DownRight ? 1f : 0f;
                case INPUT_NAMES.MOTION_PLUS.FLICK_ROLL_LEFT: return gyroscope.ActiveFlick == GyroFlickDirection.RollLeft ? 1f : 0f;
                case INPUT_NAMES.MOTION_PLUS.FLICK_ROLL_RIGHT: return gyroscope.ActiveFlick == GyroFlickDirection.RollRight ? 1f : 0f;

                case INPUT_NAMES.MOTION_PLUS.UPRIGHT_FLICK_UP: return PostureFlick(GyroPosture.Upright, GyroFlickDirection.Up);
                case INPUT_NAMES.MOTION_PLUS.UPRIGHT_FLICK_DOWN: return PostureFlick(GyroPosture.Upright, GyroFlickDirection.Down);
                case INPUT_NAMES.MOTION_PLUS.UPRIGHT_FLICK_LEFT: return PostureFlick(GyroPosture.Upright, GyroFlickDirection.Left);
                case INPUT_NAMES.MOTION_PLUS.UPRIGHT_FLICK_RIGHT: return PostureFlick(GyroPosture.Upright, GyroFlickDirection.Right);

                case INPUT_NAMES.MOTION_PLUS.LEFT_SIDE_FLICK_UP: return PostureFlick(GyroPosture.LeftSide, GyroFlickDirection.Up);
                case INPUT_NAMES.MOTION_PLUS.LEFT_SIDE_FLICK_DOWN: return PostureFlick(GyroPosture.LeftSide, GyroFlickDirection.Down);
                case INPUT_NAMES.MOTION_PLUS.LEFT_SIDE_FLICK_LEFT: return PostureFlick(GyroPosture.LeftSide, GyroFlickDirection.Left);
                case INPUT_NAMES.MOTION_PLUS.LEFT_SIDE_FLICK_RIGHT: return PostureFlick(GyroPosture.LeftSide, GyroFlickDirection.Right);

                case INPUT_NAMES.MOTION_PLUS.RIGHT_SIDE_FLICK_UP: return PostureFlick(GyroPosture.RightSide, GyroFlickDirection.Up);
                case INPUT_NAMES.MOTION_PLUS.RIGHT_SIDE_FLICK_DOWN: return PostureFlick(GyroPosture.RightSide, GyroFlickDirection.Down);
                case INPUT_NAMES.MOTION_PLUS.RIGHT_SIDE_FLICK_LEFT: return PostureFlick(GyroPosture.RightSide, GyroFlickDirection.Left);
                case INPUT_NAMES.MOTION_PLUS.RIGHT_SIDE_FLICK_RIGHT: return PostureFlick(GyroPosture.RightSide, GyroFlickDirection.Right);

                case INPUT_NAMES.MOTION_PLUS.UPSIDE_DOWN_FLICK_UP: return PostureFlick(GyroPosture.UpsideDown, GyroFlickDirection.Up);
                case INPUT_NAMES.MOTION_PLUS.UPSIDE_DOWN_FLICK_DOWN: return PostureFlick(GyroPosture.UpsideDown, GyroFlickDirection.Down);
                case INPUT_NAMES.MOTION_PLUS.UPSIDE_DOWN_FLICK_LEFT: return PostureFlick(GyroPosture.UpsideDown, GyroFlickDirection.Left);
                case INPUT_NAMES.MOTION_PLUS.UPSIDE_DOWN_FLICK_RIGHT: return PostureFlick(GyroPosture.UpsideDown, GyroFlickDirection.Right);

                case INPUT_NAMES.MOTION_PLUS.GESTURE_1: return gyroscope.ActiveGestureIndex == 1 ? 1f : 0f;
                case INPUT_NAMES.MOTION_PLUS.GESTURE_2: return gyroscope.ActiveGestureIndex == 2 ? 1f : 0f;
                case INPUT_NAMES.MOTION_PLUS.GESTURE_3: return gyroscope.ActiveGestureIndex == 3 ? 1f : 0f;
                case INPUT_NAMES.MOTION_PLUS.GESTURE_4: return gyroscope.ActiveGestureIndex == 4 ? 1f : 0f;
                case INPUT_NAMES.MOTION_PLUS.GESTURE_5: return gyroscope.ActiveGestureIndex == 5 ? 1f : 0f;
                case INPUT_NAMES.MOTION_PLUS.GESTURE_6: return gyroscope.ActiveGestureIndex == 6 ? 1f : 0f;
                case INPUT_NAMES.MOTION_PLUS.GESTURE_7: return gyroscope.ActiveGestureIndex == 7 ? 1f : 0f;
                case INPUT_NAMES.MOTION_PLUS.GESTURE_8: return gyroscope.ActiveGestureIndex == 8 ? 1f : 0f;
            }

            return 0f;
        }

        private float PostureFlick(GyroPosture posture, GyroFlickDirection direction)
        {
            return (gyroscope.ActiveFlickPosture == posture && gyroscope.ActiveFlick == direction) ? 1f : 0f;
        }

        private bool IsMotionPlusInput(string input)
        {
            return input != null && input.StartsWith("mp", StringComparison.Ordinal);
        }

        public void SetCalibration(Calibrations.CalibrationPreset preset)
        {
            Wiimote wm = wiimote;
            wm.SetCalibration(preset);
            wiimote = wm;
            gyroscope.SetCalibration(gyroCalibration);
            
            gyroscope.centerX = 8192;
            gyroscope.centerY = 8192;
            gyroscope.centerZ = 8192;
            MotionPlusConnected = false;
        }

        public void SetPassthroughMode(bool enabled)
        {
            PassthroughEnabled = enabled;
        }

        public void SetFactoryAccelerometerCalibration(int x0, int y0, int z0, int xg, int yg, int zg)
        {
            Wiimote wm = wiimote;
            wm.SetFactoryAccelerometerCalibration(x0, y0, z0, xg, yg, zg);
            wiimote = wm;
        }

        public void SetFactoryAccelerometerCalibration(AccelerometerFactoryCalibration calibration)
        {
            Wiimote wm = wiimote;
            wm.SetFactoryAccelerometerCalibration(calibration);
            wiimote = wm;
        }

        public void SetMotionPlusInitializationRequired(bool required)
        {
            MotionPlusInitializationRequired = required;
        }

        public void ResetOrientationReference()
        {
            gyroscope.ResetOrientationReference(wiimote.accelerometer, gyroCalibration.resetMode);
        }

        public void ResetOrientationReference(GyroResetMode mode)
        {
            gyroscope.ResetOrientationReference(wiimote.accelerometer, mode);
        }

        public void BeginRestCalibration(int sampleCount)
        {
            gyroscope.BeginRestCalibration(sampleCount);
        }

        public void SetCalibration(INintrollerState from)
        {
            if (from.GetType() == typeof(WiimotePlus))
            {
                WiimotePlus other = (WiimotePlus)from;
                Wiimote wm = wiimote;
                wm.SetCalibration(other.wiimote);
                wiimote = wm;
                gyroscope.Calibrate(other.gyroscope);
                gyroCalibration = other.gyroCalibration.Clone();
                gyroscope.SetCalibration(gyroCalibration);
                MotionPlusConnected = other.MotionPlusConnected;
                MotionPlusInitializationRequired = other.MotionPlusInitializationRequired;
                PassthroughEnabled = other.PassthroughEnabled;
            }
            else if (from.GetType() == typeof(Wiimote))
            {
                Wiimote wm = wiimote;
                wm.SetCalibration(from);
                wiimote = wm;
            }
        }

        public void SetCalibration(string calibrationString)
        {
            Wiimote wm = wiimote;
            wm.SetCalibration(calibrationString);
            wiimote = wm;

            if (string.IsNullOrEmpty(calibrationString)) return;

            string[] components = calibrationString.Split(new char[] { ':' });

            foreach (string component in components)
            {
                if (component.StartsWith("gyr"))
                {
                    string[] gyrConfig = component.Split(new char[] { '|' });

                    for (int g = 1; g < gyrConfig.Length; g++)
                    {
                        if (int.TryParse(gyrConfig[g], out int value))
                        {
                            switch (g)
                            {
                                case 1: gyroscope.centerX = value; break;
                                case 2: gyroscope.centerY = value; break;
                                case 3: gyroscope.centerZ = value; break;
                            }

                        }
                    }
                }
            }
        }

        public void SetCalibration(GyroCalibration calibration)
        {
            gyroCalibration = calibration.Clone();
            gyroscope.SetCalibration(gyroCalibration);
        }

        public void SetGestureClutchMask(int mask)
        {
            gyroscope.GestureClutchMask = mask;
        }

        public string GetCalibrationString()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(wiimote.GetCalibrationString().Replace("-wm", "-mp"));
            sb.Append(":gyr");
            sb.Append("|"); sb.Append(gyroscope.centerX);
            sb.Append("|"); sb.Append(gyroscope.centerY);
            sb.Append("|"); sb.Append(gyroscope.centerZ);

            return sb.ToString();
        }

        public bool CalibrationEmpty
        {
            get { return wiimote.CalibrationEmpty && gyroscope.centerX == 0; }
        }

        public IEnumerator<KeyValuePair<string, float>> GetEnumerator()
        {
            foreach (var input in wiimote)
            {
                yield return input;
            }

            for (int i = 0; i < MotionPlusInputKeys.Length; i++)
            {
                string key = MotionPlusInputKeys[i];
                yield return new KeyValuePair<string, float>(key, MotionPlusConnected ? GetMotionPlusValue(key) : 0f);
            }
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
