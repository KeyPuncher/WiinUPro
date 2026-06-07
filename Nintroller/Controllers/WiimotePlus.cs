using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace NintrollerLib
{
    public struct WiimotePlus : INintrollerState, IWiimoteExtension
    {
        public Wiimote wiimote { get; set; }
        public Gyroscope gyroscope;

        private long _lastTicks;

        public WiimotePlus(byte[] rawData)
        {
            wiimote = new Wiimote(rawData);
            gyroscope = new Gyroscope();
            _lastTicks = DateTime.UtcNow.Ticks;
            
            // Set default zero points for gyro
            gyroscope.centerX = 8192;
            gyroscope.centerY = 8192;
            gyroscope.centerZ = 8192;

            Update(rawData);
        }

        public void Update(byte[] data)
        {
            wiimote.Update(data);

            InputReport reportType = (InputReport)data[0];
            int offset = Utils.GetExtensionOffset(reportType);

            if (offset > 0 && data.Length >= offset + 6)
            {
                gyroscope.Parse(data, offset);
                
                long currentTicks = DateTime.UtcNow.Ticks;
                if (_lastTicks > 0)
                {
                    double dt = (currentTicks - _lastTicks) / (double)TimeSpan.TicksPerSecond;
                    gyroscope.UpdateOrientation(dt, wiimote.accelerometer);
                }
                _lastTicks = currentTicks;
            }
        }

        public float GetValue(string input)
        {
            switch (input)
            {
                case INPUT_NAMES.MOTION_PLUS.RAW_X: return gyroscope.rawX;
                case INPUT_NAMES.MOTION_PLUS.RAW_Y: return gyroscope.rawY;
                case INPUT_NAMES.MOTION_PLUS.RAW_Z: return gyroscope.rawZ;
                case INPUT_NAMES.MOTION_PLUS.SPEED_X: return (float)gyroscope.XSpeed;
                case INPUT_NAMES.MOTION_PLUS.SPEED_Y: return (float)gyroscope.YSpeed;
                case INPUT_NAMES.MOTION_PLUS.SPEED_Z: return (float)gyroscope.ZSpeed;
                case INPUT_NAMES.MOTION_PLUS.ANGLE_X: return (float)NormalizeAngle(gyroscope.Pitch);
                case INPUT_NAMES.MOTION_PLUS.ANGLE_Y: return (float)NormalizeAngle(gyroscope.Yaw);
                case INPUT_NAMES.MOTION_PLUS.ANGLE_Z: return (float)NormalizeAngle(gyroscope.Roll);

                case INPUT_NAMES.MOTION_PLUS.GYROUP:    return gyroscope.XSpeed > 0 ? (float)gyroscope.XSpeed : 0;
                case INPUT_NAMES.MOTION_PLUS.GYRODOWN:  return gyroscope.XSpeed < 0 ? (float)-gyroscope.XSpeed : 0;
                case INPUT_NAMES.MOTION_PLUS.GYROLEFT:  return gyroscope.YSpeed < 0 ? (float)-gyroscope.YSpeed : 0;
                case INPUT_NAMES.MOTION_PLUS.GYRORIGHT: return gyroscope.YSpeed > 0 ? (float)gyroscope.YSpeed : 0;
                case INPUT_NAMES.MOTION_PLUS.GYROFORWARD:  return gyroscope.ZSpeed > 0 ? (float)gyroscope.ZSpeed : 0;
                case INPUT_NAMES.MOTION_PLUS.GYROBACKWARD: return gyroscope.ZSpeed < 0 ? (float)-gyroscope.ZSpeed : 0;
            }

            return wiimote.GetValue(input);
        }

        private double NormalizeAngle(double angle)
        {
            // TODO: make max angle configurable for calibration
            double a = angle;
            if (a > 180) a -= 360;
            return a / 180.0;
        }

        public void SetCalibration(Calibrations.CalibrationPreset preset)
        {
            wiimote.SetCalibration(preset);
            
            gyroscope.centerX = 8192;
            gyroscope.centerY = 8192;
            gyroscope.centerZ = 8192;
        }

        public void SetCalibration(INintrollerState from)
        {
            if (from.GetType() == typeof(WiimotePlus))
            {
                wiimote.SetCalibration(((WiimotePlus)from).wiimote);
                gyroscope.Calibrate(((WiimotePlus)from).gyroscope);
            }
            else if (from.GetType() == typeof(Wiimote))
            {
                wiimote.SetCalibration(from);
            }
        }

        public void SetCalibration(string calibrationString)
        {
            wiimote.SetCalibration(calibrationString);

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
                                case 4: gyroscope.deadX = value; break;
                                case 5: gyroscope.deadY = value; break;
                                case 6: gyroscope.deadZ = value; break;
                            }
                        }
                    }
                }
            }
        }

        public string GetCalibrationString()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(wiimote.GetCalibrationString().Replace("-wm", "-mp"));
            sb.Append(":gyr");
            sb.Append("|"); sb.Append(gyroscope.centerX);
            sb.Append("|"); sb.Append(gyroscope.centerY);
            sb.Append("|"); sb.Append(gyroscope.centerZ);
            sb.Append("|"); sb.Append(gyroscope.deadX);
            sb.Append("|"); sb.Append(gyroscope.deadY);
            sb.Append("|"); sb.Append(gyroscope.deadZ);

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

            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.RAW_X, gyroscope.rawX);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.RAW_Y, gyroscope.rawY);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.RAW_Z, gyroscope.rawZ);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.SPEED_X, (float)gyroscope.XSpeed);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.SPEED_Y, (float)gyroscope.YSpeed);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.SPEED_Z, (float)gyroscope.ZSpeed);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.ANGLE_X, (float)NormalizeAngle(gyroscope.Pitch));
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.ANGLE_Y, (float)NormalizeAngle(gyroscope.Yaw));
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.ANGLE_Z, (float)NormalizeAngle(gyroscope.Roll));

            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.GYROUP,    gyroscope.XSpeed > 0 ? (float)gyroscope.XSpeed : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.GYRODOWN,  gyroscope.XSpeed < 0 ? (float)-gyroscope.XSpeed : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.GYROLEFT,  gyroscope.YSpeed < 0 ? (float)-gyroscope.YSpeed : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.GYRORIGHT, gyroscope.YSpeed > 0 ? (float)gyroscope.YSpeed : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.GYROFORWARD,  gyroscope.ZSpeed > 0 ? (float)gyroscope.ZSpeed : 0);
            yield return new KeyValuePair<string, float>(INPUT_NAMES.MOTION_PLUS.GYROBACKWARD, gyroscope.ZSpeed < 0 ? (float)-gyroscope.ZSpeed : 0);
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
