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

        public float GetValue(string input)
        {
            if (!MotionPlusConnected && IsMotionPlusInput(input))
                return 0;

            double normSpeedX = MotionPlusConnected ? gyroscope.SpeedX : 0;
            double normSpeedY = MotionPlusConnected ? gyroscope.SpeedY : 0;
            double normSpeedZ = MotionPlusConnected ? gyroscope.SpeedZ : 0;
            double normAngleX = MotionPlusConnected ? gyroscope.Pitch : 0;
            double normAngleY = MotionPlusConnected ? gyroscope.Yaw : 0;
            double normAngleZ = MotionPlusConnected ? gyroscope.Roll : 0;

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
            }

            return wiimote.GetValue(input);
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
                gyroCalibration = other.gyroCalibration;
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
            gyroCalibration = calibration;
            gyroscope.SetCalibration(calibration);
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

            double normSpeedX = MotionPlusConnected ? gyroscope.SpeedX : 0;
            double normSpeedY = MotionPlusConnected ? gyroscope.SpeedY : 0;
            double normSpeedZ = MotionPlusConnected ? gyroscope.SpeedZ : 0;
            double normAngleX = MotionPlusConnected ? gyroscope.Pitch : 0;
            double normAngleY = MotionPlusConnected ? gyroscope.Yaw : 0;
            double normAngleZ = MotionPlusConnected ? gyroscope.Roll : 0;

            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.RAW_X, MotionPlusConnected ? gyroscope.rawX : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.RAW_Y, MotionPlusConnected ? gyroscope.rawY : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.RAW_Z, MotionPlusConnected ? gyroscope.rawZ : 0);

            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.UP, normAngleX > 0 ? (float)normAngleX : 0f);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.DOWN, normAngleX < 0 ? (float)-normAngleX : 0f);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.LEFT, normAngleY < 0 ? (float)-normAngleY : 0f);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.RIGHT, normAngleY > 0 ? (float)normAngleY : 0f);

            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.SPEED_X, (float)normSpeedX);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.SPEED_Y, (float)normSpeedY);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.SPEED_Z, (float)normSpeedZ);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.ANGLE_X, (float)normAngleX);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.ANGLE_Y, (float)normAngleY);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.ANGLE_Z, (float)normAngleZ);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.POINTING_X,
                MotionPlusConnected ? (float)gyroscope.PointingX : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.POINTING_Y,
                MotionPlusConnected ? (float)gyroscope.PointingY : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.POINTING_Z,
                MotionPlusConnected ? (float)gyroscope.PointingZ : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.POINTER_X,
                MotionPlusConnected ? (float)gyroscope.PointerX : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.POINTER_Y,
                MotionPlusConnected ? (float)gyroscope.PointerY : 0);

            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.SPEED_X_POS, normSpeedX > 0 ? (float)normSpeedX : 0f);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.SPEED_X_NEG, normSpeedX < 0 ? (float)-normSpeedX : 0f);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.SPEED_Y_POS, normSpeedY > 0 ? (float)normSpeedY : 0f);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.SPEED_Y_NEG, normSpeedY < 0 ? (float)-normSpeedY : 0f);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.SPEED_Z_POS, normSpeedZ > 0 ? (float)normSpeedZ : 0f);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.SPEED_Z_NEG, normSpeedZ < 0 ? (float)-normSpeedZ : 0f);

            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.ANGLE_X_POS, normAngleX > 0 ? (float)normAngleX : 0f);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.ANGLE_X_NEG, normAngleX < 0 ? (float)-normAngleX : 0f);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.ANGLE_Y_POS, normAngleY > 0 ? (float)normAngleY : 0f);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.ANGLE_Y_NEG, normAngleY < 0 ? (float)-normAngleY : 0f);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.ANGLE_Z_POS, normAngleZ > 0 ? (float)normAngleZ : 0f);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.ANGLE_Z_NEG, normAngleZ < 0 ? (float)-normAngleZ : 0f);
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
